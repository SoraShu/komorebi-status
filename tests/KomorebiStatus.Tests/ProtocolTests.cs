using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using KomorebiStatus.Komorebi;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private const string Fixture = """
    {
      "monitors":{"focused":1,"elements":[
        {"id":321,"size":{"left":-1920,"top":0,"right":1920,"bottom":1080},
          "workspaces":{"focused":0,"elements":[{"name":"左侧","layout":{"Default":"Columns"}}]}},
        {"id":654,"size":{"left":0,"top":0,"right":2560,"bottom":1440},
         "workspaces":{"focused":0,"elements":[
          {"name":"I","layout":{"Default":"BSP"},"tile":true,"layer":"Tiling",
           "containers":{"focused":1,"elements":[
              {"windows":{"focused":0,"elements":[{"hwnd":11}]}},
              {"locked":true,"windows":{"focused":1,"elements":[
                {"hwnd":12,"title":"文档 A","exe":"editor.exe"},{"hwnd":13,"exe":"terminal.exe"}
              ]}}
           ]},"floating_windows":{"focused":0,"elements":[{"hwnd":14,"title":"浮窗"}]}},
          {"name":null,"layout":{"Custom":{}},"monocle_container":{"windows":{"focused":5,"elements":[{"hwnd":15}]}}},
          {"name":"空","layout":{"Default":"Grid"},"tile":false,"containers":{"elements":[]}}
        ]}}
      ]},"is_paused":false,"mouse_follows_focus":true,"monitor_usr_idx_map":{"0":1,"1":0}
    }
    """;

    private static void StateTests()
    {
        var state = StateReader.Read(Fixture);
        Check(state.Focused.Index == 1 && state.Focused.Active == 0, "focused monitor and workspace");
        Check(state.OnScreen(0, -1920, 0)?.Index == 0 && state.OnScreen(654, 1, 2)?.Index == 1, "monitor coordinates and handles");
        var ws = state.Focused.Current;
        Check(ws.Current is { Hwnd:13, Label:"terminal" } && ws.Locked, "focused stack and title fallback");
        Check(ws.Stack.Length == 2 && ws.WindowCount == 4 && ws.Tiled, "all windows counted");
        Check(state.Focused.Workspaces[1] is { Name:"2", Mode:"Monocle", Layout:"Custom", Current.Hwnd:15 }, "monocle and stale selection");
        Check(state.Focused.Workspaces[2] is { Mode:"Floating", WindowCount:0, Current:null }, "empty workspace");
        Check(StateReader.Read(Fixture, 14).Focused.Current is { IsFloating:true, Current.Hwnd:14, Locked:false }, "focused floating window");
        Check(StateReader.Read(Fixture.Replace("Tiling", "Floating")).Focused.Current.IsFloating, "floating layer");
        Check(StateReader.Read(Fixture.Replace("\"tile\":true", "\"maximized_window\":{\"hwnd\":82}")).Focused.Current
              is { Maximized:true, Current.Hwnd:82 }, "maximized window");
        Check(state.Matches(StateReader.Read("{\"event\":{}, \"state\":" + Fixture + "}")), "notification envelope");
        Check(!state.Matches(StateReader.Read(Fixture.Replace("terminal.exe", "更新.exe"))), "detect title change");
        try { StateReader.Read("{}"); throw new Exception("accepted empty state"); }
        catch (InvalidDataException) { Check(true, "missing state"); }
    }

    private static void CommandTests()
    {
        var state = StateReader.Read(Fixture);
        string Single(Command command) => Commands.Build(state, state.Focused, command).Single().Encode();
        Check(Single(new(Operation.Workspace, 2)) == """{"type":"FocusMonitorWorkspaceNumber","content":[1,2]}""", "workspace uses internal monitor index");
        Check(Single(new(Operation.Layout, Key:"VerticalStack")) == """{"type":"WorkspaceLayout","content":[1,0,"VerticalStack"]}""", "targeted layout");
        Check(Single(new(Operation.Stack, 0)) == """{"type":"FocusStackWindow","content":0}""", "zero-based stack index");
        Check(Single(new(Operation.Pause)) == """{"type":"TogglePause"}""", "pause has no content");
        Check(Commands.Build(state, state.Focused, new(Operation.Stack, 99)).Count == 0, "invalid stack ignored");
        Check(Commands.Build(state with { Paused = true }, state.Focused, new(Operation.Layout, Key:"Grid")).Count == 0, "pause guard");
        Check(Commands.Build(state, state.Monitors[0], new(Operation.Layer)).Select(m => m.Type)
            .SequenceEqual(["FocusMonitorNumber","ToggleWorkspaceLayer"]), "focus other monitor before action");
        Check(Layout.Next("Scrolling", 1) == "BSP" && Layout.Next("BSP", -1) == "Scrolling", "cycling wraps");
        Check(Layout.All.Length == 9 && Layout.All.All(layout =>
            Commands.Build(state, state.Focused, new(Operation.Layout, Key:layout.Key)).Count == 1), "nine layouts");
    }

    private static async Task ConnectionTests()
    {
        Directory.CreateDirectory(".local");
        var path = Path.GetFullPath($".local/test-{Environment.ProcessId}.sock");
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        var client = new Connection(new Transport(path), () => 0);
        var events = new ConcurrentQueue<Desktop?>();
        client.Changed += events.Enqueue;
        var run = Task.Run(() => client.RunAsync(stop.Token));
        async Task WaitUntil(Func<bool> test)
        {
            while (!test())
            {
                if (run.IsCompleted) { await run; throw new Exception("connection stopped early"); }
                await Task.Delay(25, stop.Token);
            }
        }
        try
        {
            await WaitUntil(() => events.Contains(null));
            Check(true, "offline daemon");
            events.Clear();
            for (var round = 0; round < 2; round++)
            {
                using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                listener.Bind(new UnixDomainSocketEndPoint(path));
                listener.Listen(8);
                async Task<(NetworkStream, string[])> RequestAsync()
                {
                    var stream = new NetworkStream(await listener.AcceptAsync(stop.Token), ownsSocket:true);
                    using var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen:true);
                    var input = await reader.ReadToEndAsync(stop.Token);
                    return (stream, input.Split('\n', StringSplitOptions.RemoveEmptyEntries));
                }

                var (query, initial) = await RequestAsync();
                Check(initial.Single() == """{"type":"State"}""", $"initial query {round + 1}");
                await query.WriteAsync(Encoding.UTF8.GetBytes(Fixture), stop.Token);
                query.Dispose();
                var (registration, subscribe) = await RequestAsync();
                using var doc = JsonDocument.Parse(subscribe.Single());
                Check(doc.RootElement.GetProperty("type").GetString() == "AddSubscriberPipe", "subscription");
                var name = doc.RootElement.GetProperty("content").GetString()!;
                using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
                await pipe.ConnectAsync(stop.Token);
                var compact = JsonSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(Fixture));
                byte[] Line(string data) => Encoding.UTF8.GetBytes("{\"state\":" + data + "}\n");
                await pipe.WriteAsync(Line(compact.Replace("文档 A", "A").Replace("terminal.exe", new string('x', 100_000))), stop.Token);
                registration.Dispose();
                await WaitUntil(() => client.Subscribed);
                await pipe.WriteAsync(Line(compact.Replace("BSP", "Scrolling")), stop.Token);
                await WaitUntil(() => events.Any(s => s?.Focused.Current.Layout == "Scrolling"));
                Check(true, "large push and live update");
                var action = client.ExecuteAsync([new("FocusStackWindow", 0)], true, stop.Token);
                var (change, commands) = await RequestAsync();
                Check(commands.SequenceEqual(["""{"type":"MouseFollowsFocus","content":false}""",
                    """{"type":"FocusStackWindow","content":0}""", """{"type":"MouseFollowsFocus","content":true}""",
                    """{"type":"State"}"""]), "action batch");
                await change.WriteAsync(Encoding.UTF8.GetBytes(compact), stop.Token);
                change.Dispose();
                await action;
                events.Clear();
                listener.Dispose();
                pipe.Dispose();
                if (File.Exists(path)) File.Delete(path);
                await WaitUntil(() => events.Contains(null));
                Check(!client.Subscribed, "pipe disconnect");
                events.Clear();
            }
        }
        finally
        {
            stop.Cancel();
            await run.WaitAsync(TimeSpan.FromSeconds(2));
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
