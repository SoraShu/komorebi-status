using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using KomorebiStatus.Shell;
using KomorebiStatus.UI;
using Forms = System.Windows.Forms;

namespace KomorebiStatus;

internal sealed partial class StatusApplication
{
    private readonly Dictionary<nint, TaskbarHost> _hosts = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly DispatcherTimer _redraw = new() { Interval = TimeSpan.FromMilliseconds(28) };
    private List<TaskbarInfo> _bars = [];
    private StatusModel _model = null!;
    private Flyout _flyout = null!;
    private Forms.NotifyIcon _tray = null!;
    private Palette _palette = null!;
    private bool _warned;
    private System.Drawing.Icon _icon = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Forms.WindowsFormsSynchronizationContext.AutoInstall = false;
        _model = new StatusModel(Preferences.Load(), e.Args.Contains("--demo"));
        _palette = new Palette(_model.Preferences.IsDark());
        _flyout = new Flyout(_model, Shutdown);
        using var icon = GetResourceStream(new Uri("/KomorebiStatus;component/Status.ico", UriKind.Relative)).Stream;
        _icon = new System.Drawing.Icon(icon, 32, 32);
        _tray = new Forms.NotifyIcon { Icon = _icon, Text = "Komorebi Status", Visible = true };
        _tray.MouseClick += (_, args) =>
            OpenFromTray(args.Button == Forms.MouseButtons.Right ? Tab.Settings : Tab.Workspaces);
        _model.Error += Warn;
        _model.Changed += () => _redraw.Start();
        _redraw.Tick += (_, _) =>
        {
            _redraw.Stop();
            if (_stop.IsCancellationRequested) return;
            Refresh(true);
            _flyout.Refresh(_palette);
        };
        _model.Listen(e.Args.Contains("--start"), e.Args.Contains("--whkd"));
        _ = Task.Run(() => ScanAsync(_stop.Token));
    }

    private void OpenFromTray(Tab tab)
    {
        Native.GetCursorPos(out var point);
        nint monitor = Native.MonitorFromPoint(point, 2);
        var bar = _bars.FirstOrDefault(b => b.Monitor == monitor && (_model.State == null || _model.Screen(b) != null));
        _flyout.Show(tab, bar, null, _palette);
    }

    private void Warn(string reason) => _tray.ShowBalloonTip(3000, "Komorebi Status", reason, Forms.ToolTipIcon.Info);

    private async Task ScanAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                var snapshot = TaskbarProbe.Scan();
                await Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested) return;
                    _bars = snapshot;
                    _flyout.CheckTaskbar(_bars);
                    Refresh(false);
                }, DispatcherPriority.Background, token);
                await Task.Delay(1800, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private void Refresh(bool redraw)
    {
        bool dark = _model.Preferences.IsDark();
        if (dark != _palette.Dark)
        {
            _palette = new Palette(dark);
            redraw = true;
        }
        var keep = new HashSet<nint>();
        foreach (var bar in _bars)
        {
            if (_model.State != null ? _model.Screen(bar) == null : !bar.Primary) continue;
            if (Placement.Pick(bar.Length, bar.Occupied, bar.Scale, _model.Preferences.Position, 100,
                (int)Math.Ceiling(32 * bar.Scale)) == null) continue;
            try
            {
                if (!_hosts.TryGetValue(bar.Handle, out var host) || !host.Valid)
                {
                    host?.Dispose();
                    _hosts[bar.Handle] = host = new TaskbarHost(bar, _model, (current, tab, trigger) =>
                        _flyout.Show(tab, current, trigger, _palette));
                }
                if (host.Update(bar, _palette, redraw)) keep.Add(bar.Handle);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or COMException)
            {
                // A new taskbar handle can appear between discovery and attachment.
            }
        }
        foreach (var handle in _hosts.Keys.Except(keep).ToArray())
        {
            _hosts[handle].Dispose();
            _hosts.Remove(handle);
        }
        if (_hosts.Count > 0) _warned = false;
        else if (_bars.Count != 0 && !_warned)
        {
            _warned = true;
            Warn("暂时没有可用的任务栏空位。点击托盘图标仍可操作，出现空位时会自动恢复。");
        }
        string status = _model.IsPreview ? "预览模式" : _model.State == null ? "等待连接" :
            _model.State.Paused ? "已暂停" : $"工作区 {_model.State.Focused.Current.Name}";
        string title = $"Komorebi Status · {status}";
        title = title[..Math.Min(title.Length, 63)];
        if (_tray.Text != title) _tray.Text = title;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _stop.Cancel();
        _redraw.Stop();
        _flyout?.Close();
        foreach (var host in _hosts.Values) host.Dispose();
        _tray?.Dispose();
        _icon?.Dispose();
        _model?.Dispose();
        _stop.Dispose();
        base.OnExit(e);
    }
}
