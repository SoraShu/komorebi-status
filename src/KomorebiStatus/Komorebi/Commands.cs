using System.Text.Json;
using System.Text.Json.Serialization;

namespace KomorebiStatus.Komorebi;

internal enum Operation
{
    Workspace, Layout, Stack, Pause, Tiling, Monocle, Layer, Lock, StackAll, Unstack,
    UnstackAll, SendToWorkspace, NewWorkspace
}

internal record Command(Operation Op, int Index = 0, string? Key = null);

internal record Message(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("content"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Content = null)
{
    public string Encode() => JsonSerializer.Serialize(this);
}

internal static class Commands
{
    public static List<Message> Build(Desktop desktop, MonitorState monitor, Command command)
    {
        var messages = new List<Message>();
        if (command.Op == Operation.Pause)
            return [new("TogglePause")];
        if (desktop.Paused)
            return messages; // komorebi ignores workspace operations while paused.

        int screen = monitor.Index;
        int workspace = monitor.Active;
        var ws = monitor.Current;
        void FocusScreen()
        {
            if (screen != desktop.Active)
                messages.Add(new("FocusMonitorNumber", screen));
        }
        switch (command.Op)
        {
            case Operation.Workspace when (uint)command.Index < monitor.Workspaces.Length:
                messages.Add(new("FocusMonitorWorkspaceNumber", new[] { screen, command.Index }));
                break;
            case Operation.SendToWorkspace when (uint)command.Index < monitor.Workspaces.Length
                    && command.Index != workspace && ws.CanStack:
                FocusScreen();
                messages.Add(new("SendContainerToWorkspaceNumber", command.Index));
                break;
            case Operation.Layout when Layout.All.Any(l => l.Key == command.Key):
                if (ws.Monocle || !ws.Tiled)
                {
                    FocusScreen();
                    if (ws.Monocle) messages.Add(new("ToggleMonocle"));
                    if (!ws.Tiled) messages.Add(new("ToggleTiling"));
                }
                messages.Add(new("WorkspaceLayout", new object[] { screen, workspace, command.Key! }));
                break;
            case Operation.Stack when ws.CanStack && (uint)command.Index < ws.Stack.Length:
                // FocusStackWindow selects the monitor under the pointer in komorebi.
                messages.Add(new("FocusStackWindow", command.Index));
                break;
            default:
                var action = command.Op switch
                {
                    Operation.NewWorkspace => "NewWorkspace",
                    Operation.Tiling => "ToggleTiling",
                    Operation.Monocle when ws.CanStack => "ToggleMonocle",
                    Operation.Layer => "ToggleWorkspaceLayer",
                    Operation.Lock when ws.CanStack && !ws.Monocle => "ToggleLock",
                    Operation.StackAll when ws.CanStack && !ws.Monocle => "StackAll",
                    Operation.Unstack when ws.Stack.Length > 1 && !ws.Monocle => "UnstackWindow",
                    Operation.UnstackAll when ws.Stack.Length > 1 && !ws.Monocle => "UnstackAll",
                    _ => null
                };
                if (action != null)
                {
                    FocusScreen();
                    messages.Add(new(action));
                }
                break;
        }
        return messages;
    }
}
