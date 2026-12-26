using System.Windows;
using System.Windows.Threading;
using KomorebiStatus.UI;

namespace KomorebiStatus;

internal sealed partial class StatusApplication : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var instance = new Mutex(true, @"Local\KomorebiStatus.SingleInstance", out bool first);
        using var show = Signal("Show");
        using var exit = Signal("Exit");
        using var start = Signal("Start");
        using var both = Signal("StartWithWhkd");

        if (args.Contains("--exit"))
        {
            if (!first) exit.Set();
            return 0;
        }
        if (!first)
        {
            var activate = args.Contains("--start") ? (args.Contains("--whkd") ? both : start) : show;
            activate.Set();
            return 0;
        }

        var app = new StatusApplication { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var handlers = new[]
        {
            Register(show, () => app.OpenFromTray(Tab.Settings)),
            Register(exit, app.Shutdown),
            Register(start, () => _ = app._model.StartAsync(false)),
            Register(both, () => _ = app._model.StartAsync(true))
        };
        try { return app.Run(); }
        finally
        {
            foreach (var handler in handlers) handler.Unregister(null);
            instance.ReleaseMutex();
        }

        static EventWaitHandle Signal(string name) => new(false, EventResetMode.AutoReset,
            @"Local\KomorebiStatus." + name);
        RegisteredWaitHandle Register(WaitHandle handle, Action onSignal) =>
            ThreadPool.RegisterWaitForSingleObject(handle, (_, _) =>
                app.Dispatcher.InvokeAsync(onSignal, DispatcherPriority.Background), null, -1, false);
    }
}
