using System.Text.Json;

namespace KomorebiStatus.Komorebi;

internal record ClientWindow(long Hwnd, string Title, string App)
{
    public string Label => Title.Length > 0 ? Title : App.Length > 0 ? App : "未命名窗口";
}

internal record Workspace(
    string Name, string Layout, bool Tiled, bool FloatingLayer, bool Monocle,
    bool Locked, int WindowCount, ClientWindow[] Stack, int Active, bool IsFloating = false,
    bool Maximized = false)
{
    public ClientWindow? Current => Stack.ElementAtOrDefault(Active);
    public bool CanStack => !IsFloating && !Maximized && Current != null;
    public string Mode => Monocle ? "Monocle" : !Tiled ? "Floating" : Layout;
    public bool Matches(Workspace other) =>
        this with { Stack = other.Stack } == other && Stack.SequenceEqual(other.Stack);
}

internal record MonitorState(int Index, long Id, int Left, int Top, int Width, int Height,
    Workspace[] Workspaces, int Active)
{
    public Workspace Current => Workspaces[Active];
    public bool Matches(MonitorState other) =>
        this with { Workspaces = other.Workspaces } == other &&
        Workspaces.Length == other.Workspaces.Length &&
        Workspaces.Zip(other.Workspaces).All(pair => pair.First.Matches(pair.Second));
}

internal record Desktop(MonitorState[] Monitors, int Active, bool Paused, bool MouseFollowsFocus)
{
    public MonitorState Focused => Monitors[Active];

    public MonitorState? OnScreen(long handle, int left, int top) =>
        Monitors.FirstOrDefault(m => handle != 0 && m.Id == handle) ??
        Monitors.FirstOrDefault(m => m.Width > 0 && m.Left == left && m.Top == top);

    public bool Matches(Desktop other) =>
        this with { Monitors = other.Monitors } == other &&
        Monitors.Length == other.Monitors.Length &&
        Monitors.Zip(other.Monitors).All(pair => pair.First.Matches(pair.Second));
}

internal static class StateReader
{
    // Both "State" queries and notifications use the same nested rings.
    public static Desktop Read(string json, long foreground = 0)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var state = root.Get("state").IsObject() ? root.Get("state") : root;
        var ring = state.Get("monitors");
        var monitors = ring.Items().Select((monitor, index) =>
        {
            var bounds = monitor.Get("size");
            var workspaces = monitor.Get("workspaces");
            var items = workspaces.Items().Select((w, i) => ReadWorkspace(w, i, foreground)).ToArray();
            if (items.Length == 0)
                throw new InvalidDataException("显示器没有工作区");
            return new MonitorState(index, monitor.Get("id").Number(),
                (int)bounds.Get("left").Number(), (int)bounds.Get("top").Number(),
                (int)bounds.Get("right").Number(), (int)bounds.Get("bottom").Number(),
                items, workspaces.Focus(items.Length));
        }).ToArray();
        if (monitors.Length == 0)
            throw new InvalidDataException("等待 komorebi 提供显示器信息");
        return new Desktop(monitors, ring.Focus(monitors.Length), state.Get("is_paused").Flag(),
            state.Get("mouse_follows_focus").Flag());
    }

    private static Workspace ReadWorkspace(JsonElement ws, int index, long foreground)
    {
        var layout = ws.Get("layout");
        var layoutName = layout.Get("Default").Text() ?? layout.Text() ??
            (layout.Get("Custom").ValueKind != JsonValueKind.Undefined ? "Custom" : "BSP");

        var containers = ws.Get("containers");
        var tiles = containers.Items();
        var monocle = ws.Get("monocle_container");
        var maximized = ws.Get("maximized_window");
        var floats = ws.Get("floating_windows");
        var floating = floats.Items();
        var floatingLayer = ws.Get("layer").Text() == "Floating";
        var count = tiles.Sum(t => t.Get("windows").Count()) + monocle.Get("windows").Count()
                    + floating.Length + (maximized.IsObject() ? 1 : 0);

        var container = monocle.IsObject() ? monocle : tiles.ElementAtOrDefault(containers.Focus(tiles.Length));
        var windows = container.Get("windows");
        var focusedFloat = floating.FirstOrDefault(w => foreground != 0 && w.Get("hwnd").Number() == foreground);
        if (!focusedFloat.IsObject() && (floatingLayer || !container.IsObject()) && !maximized.IsObject())
            focusedFloat = floating.ElementAtOrDefault(floats.Focus(floating.Length));

        var single = focusedFloat.IsObject() ? focusedFloat : maximized;
        var stack = single.IsObject() ? [ReadWindow(single)] : windows.Items().Select(ReadWindow).ToArray();
        return new Workspace(ws.Get("name").Text() ?? (index + 1).ToString(), layoutName,
            ws.Get("tile").ValueKind != JsonValueKind.False, floatingLayer, monocle.IsObject(),
            !single.IsObject() && container.Get("locked").Flag(), count, stack,
            single.IsObject() ? 0 : windows.Focus(stack.Length), focusedFloat.IsObject(),
            maximized.IsObject() && !focusedFloat.IsObject());
    }

    private static ClientWindow ReadWindow(JsonElement window)
    {
        var title = window.Get("title").Text();
        var app = window.Get("exe").Text() ?? "";
        if (app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            app = app[..^4];
        return new ClientWindow(window.Get("hwnd").Number(),
            title == "could not get window title" ? "" : title ?? "",
            app == "could not get window exe" ? "" : app);
    }

    private static bool IsObject(this JsonElement el) => el.ValueKind == JsonValueKind.Object;
    private static JsonElement Get(this JsonElement el, string key) =>
        el.IsObject() && el.TryGetProperty(key, out var value) ? value : default;
    private static string? Text(this JsonElement el) =>
        el.ValueKind == JsonValueKind.String && el.GetString()?.Trim() is { Length: > 0 } text ? text : null;
    private static long Number(this JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out var n) ? n : 0;
    private static bool Flag(this JsonElement el) => el.ValueKind == JsonValueKind.True;
    private static int Focus(this JsonElement ring, int count) =>
        (int)Math.Clamp(ring.Get("focused").Number(), 0, Math.Max(0, count - 1));
    private static JsonElement Array(this JsonElement ring) =>
        ring.ValueKind == JsonValueKind.Array ? ring : ring.Get("elements");
    private static int Count(this JsonElement ring) =>
        ring.Array() is { ValueKind: JsonValueKind.Array } array ? array.GetArrayLength() : 0;
    private static JsonElement[] Items(this JsonElement ring) =>
        ring.Array() is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray().ToArray() : [];
}
