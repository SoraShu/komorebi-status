using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using KomorebiStatus.Komorebi;
using KomorebiStatus.UI;

namespace KomorebiStatus.Shell;

/// <summary>Owns one transparent child HWND inside an Explorer taskbar. Recreate it
/// when Explorer replaces the parent, instead of reparenting a stale composition target.</summary>
internal sealed class TaskbarHost : IDisposable
{
    private readonly HwndSource _source;
    private readonly Border _root = new() { UseLayoutRounding = true, SnapsToDevicePixels = true };
    private readonly StatusModel _model;
    private readonly Action<TaskbarInfo, Tab, FrameworkElement> _open;
    private int _x, _y, _width, _height;
    private bool _placed, _refreshPending;
    public nint Handle => _source.IsDisposed ? 0 : _source.Handle;
    public FrameworkElement Root => _root;
    public TaskbarInfo Bar { get; private set; }

    public TaskbarHost(TaskbarInfo bar, StatusModel model, Action<TaskbarInfo, Tab, FrameworkElement> open)
    {
        Bar = bar;
        _model = model;
        _open = open;
        var parameters = new HwndSourceParameters("Komorebi Status")
        {
            ParentWindow = bar.Handle, WindowStyle = Native.Child | Native.ClipSiblings,
            ExtendedWindowStyle = Native.ExNoActivate | Native.ExToolWindow,
            Width = 1, Height = 1, UsesPerPixelTransparency = true,
            HwndSourceHook = Messages
        };
        _source = new HwndSource(parameters) { SizeToContent = SizeToContent.Manual };
        if (_source.CompositionTarget != null) _source.CompositionTarget.BackgroundColor = Colors.Transparent;
        _source.RootVisual = _root;
    }

    public bool Valid => Handle != 0 && Native.IsWindow(Handle) &&
        Native.GetAncestor(Handle, 1) == Bar.Handle;

    // Preserve both the HWND and its last measured footprint during a missing
    // reading. Replay any state/theme changes once we can safely lay out again.
    public void DeferRefresh() => _refreshPending = true;

    public bool Update(TaskbarInfo bar, Palette palette, bool refresh)
    {
        if (!Valid) return false;
        bool resized = !bar.SameGeometry(Bar);
        Bar = bar;
        var screen = _model.Screen(bar);
        if (_model.State != null && screen == null) return false;
        if (screen == null && !bar.Primary) return false;
        int Length(int budget) => screen == null ? StripPlan.OfflineLength(budget, bar.Vertical)
            : StripPlan.Fit(screen, _model.Preferences, _model.IsPreview, budget, bar.Vertical).Length;
        int Pixels(int logical) => (int)Math.Ceiling(logical * bar.Scale);
        var gap = Placement.Pick(bar.Length, bar.Occupied, bar.Scale, _model.Preferences.Position,
            Pixels(Length(50_000)), Pixels(32));
        if (gap == null) return false;
        int available = (int)Math.Floor(gap.Value.Length / bar.Scale);
        int limit = bar.Vertical && !_model.Preferences.Compact ? 160 : 36;
        int thickness = Math.Min(limit, (int)Math.Floor(bar.Thickness / bar.Scale) - 2);
        bool alignEnd = _model.Preferences.Position == Anchor.Right;
        var (x, y, width, height) = bar.ChildBounds(gap.Value, alignEnd, Pixels(Length(available)), Pixels(thickness));
        if (!_placed || refresh || _refreshPending || resized || width != _width || height != _height)
        {
            var strip = new Strip(_model, palette, bar, (tab, trigger) => _open(Bar, tab, trigger));
            _root.Child = strip.Create(screen, available, thickness);
            _refreshPending = false;
        }

        if (!_placed || (x, y, width, height) != (_x, _y, _width, _height) ||
            !Native.IsWindowVisible(Handle) || Native.GetWindow(bar.Handle, 5) != Handle)
        {
            if (!Native.SetWindowPos(Handle, 0, x, y, width, height, Native.SwpNoActivate | Native.SwpShow))
                throw new Win32Exception();
            (_x, _y, _width, _height) = (x, y, width, height);
            _placed = true;
        }
        return true;
    }

    private static nint Messages(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != Native.MouseActivate) return 0;
        handled = true;
        return Native.NoActivate;
    }

    public void Dispose()
    {
        if (!_source.IsDisposed) _source.Dispose();
    }
}
