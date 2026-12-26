using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using KomorebiStatus.Shell;

namespace KomorebiStatus.UI;

internal sealed class Flyout(StatusModel model, Action exit)
{
    private Popup? _popup;
    private TaskbarInfo? _bar;
    private Tab _tab;
    private Palette _palette = new(false);
    private double _maxHeight;
    private readonly Border _wrapper = new();
    public bool IsOpen => _popup?.IsOpen == true;
    public FrameworkElement Root => _wrapper;
    public Tab Current => _tab;

    public void Show(Tab tab, TaskbarInfo? bar, FrameworkElement? target, Palette palette)
    {
        Close();
        _tab = tab;
        _bar = bar;
        _palette = palette;
        _maxHeight = bar != null ? bar.Info.Work.Height / bar.Scale - 8 : SystemParameters.WorkArea.Height - 8;
        var popup = new Popup
        {
            AllowsTransparency = true, StaysOpen = false, Focusable = false, Child = _wrapper,
            Placement = PlacementMode.Custom
        };
        Anchor(popup, target, bar);
        popup.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        };
        popup.Closed += (_, _) =>
        {
            popup.Child = null;
            if (_popup == popup) _popup = null;
        };
        _popup = popup;
        Render();
        popup.IsOpen = true;
    }

    private static void Anchor(Popup popup, FrameworkElement? trigger, TaskbarInfo? bar)
    {
        bool side = bar?.Vertical == true;
        bool forward = bar?.OpensForward == true;
        int? sideEdge = side ? bar!.CrossStart() + (forward ? bar.Thickness : 0) : null;
        if (trigger != null && PresentationSource.FromVisual(trigger)?.RootVisual is FrameworkElement root)
        {
            // Capture the specific button's center before the strip can re-render. The
            // permanent HWND root stays attached when buttons are replaced on updates.
            var center = trigger.TranslatePoint(new Point(trigger.ActualWidth / 2, trigger.ActualHeight / 2), root);
            if (trigger is not Button && Native.GetCursorPos(out var cursor))
                center = root.PointFromScreen(new Point(cursor.X, cursor.Y));

            popup.PlacementTarget = root;
            if (side)
            {
                double x = sideEdge.HasValue ? root.PointFromScreen(new Point(sideEdge.Value, 0)).X
                    : forward ? root.ActualWidth : 0;
                popup.PlacementRectangle = new Rect(x, center.Y, 0, 0);
            }
            else popup.PlacementRectangle = new Rect(center.X, 0, 0, root.ActualHeight);
        }
        else if (Native.GetCursorPos(out var cursor))
        {
            // A tray click has no WPF target. Its anchor is in physical screen coordinates.
            popup.PlacementRectangle = new Rect(sideEdge ?? cursor.X, cursor.Y, 0, 0);
        }
        else
        {
            popup.Placement = PlacementMode.MousePoint;
            return;
        }

        // WPF passes both sizes in screen pixels. It nudges this centered position
        // to the monitor edge as needed, without restricting it to the strip width.
        popup.CustomPopupPlacementCallback = (panel, anchor, _) =>
        [
            side ? new(new Point(forward ? 0 : -panel.Width, -panel.Height / 2), PopupPrimaryAxis.Vertical)
                : new(new Point(-panel.Width / 2, forward ? anchor.Height : -panel.Height), PopupPrimaryAxis.Horizontal)
        ];
    }

    private void Render()
    {
        var content = new PanelContent(model, _palette, tab =>
        {
            _tab = tab;
            Render();
        }, Close, exit, _bar?.Vertical == true);
        _wrapper.Child = content.Render(_tab, model.Screen(_bar), _maxHeight);
    }

    public void CheckTaskbar(IReadOnlyList<TaskbarInfo> bars)
    {
        if (!IsOpen || _bar == null) return;
        var current = bars.FirstOrDefault(b => b.Handle == _bar.Handle);
        if (current == null || current.Edge != _bar.Edge || current.Monitor != _bar.Monitor ||
            current.Thickness != _bar.Thickness || current.Scale != _bar.Scale) Close();
    }

    public void Refresh(Palette palette)
    {
        if (!IsOpen) return;
        if (_bar != null && !Native.IsWindow(_bar.Handle)) { Close(); return; }
        _palette = palette;
        Render();
    }

    public void Close()
    {
        if (_popup == null) return;
        var old = _popup;
        _popup = null;
        old.IsOpen = false;
        old.Child = null;
        _wrapper.Child = null;
    }
}
