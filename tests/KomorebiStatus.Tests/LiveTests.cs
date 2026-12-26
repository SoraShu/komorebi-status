using System.Threading.Channels;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    // Only the explicit --live-pause check issues TogglePause. Restore the initial
    // state even if the assertions fail, and leave an already paused session alone.
    private static async Task CheckLivePauseAsync()
    {
        var wire = new Transport(Transport.DefaultPath);
        var client = new Connection(wire, () => Native.GetForegroundWindow());
        List<string> warnings = [];
        client.Warning += warnings.Add;
        async Task<Desktop> Read() => StateReader.Read(await wire.QueryAsync(CancellationToken.None));
        var before = await Read();
        if (before.Paused) throw new InvalidOperationException("Already paused, skipping live toggle.");
        try
        {
            foreach (var desired in new[] { true, false })
            {
                var state = await Read();
                if (state.Paused == desired) throw new InvalidOperationException("Pause state changed externally");
                await client.ExecuteAsync(Commands.Build(state, state.Focused, new(Operation.Pause)), false, CancellationToken.None);
                var after = await Read();
                Check(after.Paused == desired, desired ? "live pause applied" : "live resume applied");
                Check(warnings.Count == 0, desired ? "no warning on live pause" : "no warning on live resume");
                Check(after.Active == before.Active && after.Focused.Active == before.Focused.Active &&
                    after.Focused.Current.Layout == before.Focused.Current.Layout, "workspace and layout preserved");
            }
        }
        finally
        {
            if ((await Read()).Paused)
                await wire.ExchangeAsync([new("TogglePause")], CancellationToken.None);
        }
        Check(!(await Read()).Paused, "window management running");
    }

    // Requesting "State" also generates a
    // notification, so we can verify the actual push path without changing focus.
    private static async Task CheckLiveAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var messages = Channel.CreateUnbounded<Desktop?>();
        var wire = new Transport(Transport.DefaultPath);
        var connection = new Connection(wire, () => Native.GetForegroundWindow());
        connection.Changed += state => messages.Writer.TryWrite(state);
        var run = Task.Run(() => connection.RunAsync(timeout.Token));
        try
        {
            var initial = await messages.Reader.ReadAsync(timeout.Token) ?? throw new Exception("komorebi is offline");
            Check(initial.Monitors.Length > 0, "daemon state readable");
            if (initial.Paused) throw new Exception("Resume komorebi first");
            var push = await messages.Reader.ReadAsync(timeout.Token);
            Check(push != null && connection.Subscribed, "live notification subscription");
            var direct = StateReader.Read(await wire.QueryAsync(timeout.Token), Native.GetForegroundWindow());
            var update = await messages.Reader.ReadAsync(timeout.Token);
            Check(connection.Subscribed && update != null, "live notification delivered");
            Check(update!.Monitors.Length == direct.Monitors.Length, "monitor count agrees");
            Check(update.Focused.Workspaces.Length == direct.Focused.Workspaces.Length, "workspace count agrees");
            var bars = await Task.Run(TaskbarProbe.Scan);
            Check(bars.Any(b => direct.OnScreen(b.Monitor, b.Info.Screen.Left, b.Info.Screen.Top) != null),
                "Explorer and komorebi monitor mapping");
        }
        finally
        {
            timeout.Cancel();
            await run.WaitAsync(TimeSpan.FromSeconds(2));
        }
        Check(!connection.Subscribed, "clean subscriber shutdown");
    }
}
