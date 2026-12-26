using System.ComponentModel;
using System.Windows.Threading;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;

namespace KomorebiStatus;

internal sealed class StatusModel : IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Connection _connection = new(new Transport(Transport.DefaultPath), () => Native.GetForegroundWindow());
    private readonly CancellationTokenSource _stop = new();
    private Task? _listener;
    private Desktop? _live;
    private Desktop? _preview;

    public Preferences Preferences { get; private set; }
    public Desktop? State => _preview ?? _live;
    public bool IsPreview => _preview != null;
    public bool Starting { get; private set; }
    public event Action? Changed;
    public event Action<string>? Error;

    public StatusModel(Preferences preferences, bool preview = false)
    {
        Preferences = preferences;
        _preview = preview ? Preview.Create() : null;
    }

    public void Listen(bool start = false, bool hotkeys = false)
    {
        // A requested startup is one-shot. Stopping komorebi later must not restart it.
        bool launch = start && !IsPreview;
        _connection.Changed += state => _dispatcher.InvokeAsync(() =>
        {
            if (launch)
            {
                launch = false;
                if (state == null || hotkeys) _ = StartAsync(hotkeys, state != null);
            }
            if (state == null ? _live == null : _live != null && state.Matches(_live)) return;
            _live = state;
            if (state != null) Starting = false;
            if (!IsPreview) Changed?.Invoke();
        });
        _connection.Warning += message => _dispatcher.InvokeAsync(() => Error?.Invoke(message));
        _listener = Task.Run(() => _connection.RunAsync(_stop.Token));
    }

    public void TogglePreview()
    {
        _preview = IsPreview ? null : Preview.Create();
        Changed?.Invoke();
    }

    public MonitorState? Screen(TaskbarInfo? bar)
    {
        var state = State;
        if (state == null) return null;
        if (bar == null || IsPreview) return state.Focused;
        return state.OnScreen(bar.Monitor, bar.Info.Screen.Left, bar.Info.Screen.Top)
            ?? (bar.Primary && state.Monitors.Length == 1 ? state.Focused : null);
    }

    public void Configure(Preferences preferences)
    {
        Preferences = preferences;
        Changed?.Invoke();
        try { Preferences.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error?.Invoke("无法保存设置，本次运行仍会保留更改。");
        }
    }

    public void Dispatch(MonitorState monitor, Command command)
    {
        if (State is not { } state || state.Monitors.ElementAtOrDefault(monitor.Index) is not { } latest) return;
        // A popup can outlive its workspace or stack while a hotkey is in flight.
        if (latest.Id != monitor.Id || latest.Active != monitor.Active ||
            (command.Op == Operation.Stack && !latest.Current.Stack.Select(w => w.Hwnd)
                .SequenceEqual(monitor.Current.Stack.Select(w => w.Hwnd)))) return;
        if (_preview != null)
        {
            _preview = Preview.Apply(_preview, command);
            Changed?.Invoke();
            return;
        }
        var actions = Commands.Build(state, latest, command);
        bool keepPointer = state.MouseFollowsFocus && command.Op is Operation.Workspace or Operation.Stack or Operation.Layer;
        _ = _connection.ExecuteAsync(actions, keepPointer, _stop.Token);
    }

    public async Task StartAsync(bool hotkeys, bool connected = false)
    {
        if (Starting || IsPreview) return;
        Starting = true;
        Changed?.Invoke();
        try
        {
            Launcher.StartMissing(connected || _live != null, hotkeys);
            for (int i = 0; i < 24 && _live == null; i++)
                await Task.Delay(400, _stop.Token);
            if (_live == null) Error?.Invoke("尚未连接。请在终端执行 komorebic check 检查安装和配置。");
        }
        catch (Exception ex) when (ex is FileNotFoundException or Win32Exception or UnauthorizedAccessException)
        {
            Error?.Invoke("无法启动 komorebic 或 whkd，请检查安装目录或 PATH。");
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        finally
        {
            Starting = false;
            if (!_stop.IsCancellationRequested) Changed?.Invoke();
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener?.Wait(900);
        _stop.Dispose();
    }
}
