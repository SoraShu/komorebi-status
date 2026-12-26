using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using KomorebiStatus.Shell;

namespace KomorebiStatus.UI;

internal static class TaskbarTip
{
    // The shadow has a further 3 DIP inset inside the tooltip window.
    internal const int Gap = 4;

    public static ToolTip Create(Button button, string text, Palette colors, TaskbarInfo bar)
    {
        var tip = new ToolTip
        {
            Content = text, Style = Visuals.TaskbarTipStyle,
            Background = colors.Surface, Foreground = colors.Text, BorderBrush = colors.Rule,
            PlacementTarget = button, Placement = PlacementMode.Custom,
            IsHitTestVisible = false, Focusable = false, UseLayoutRounding = true
        };
        tip.CustomPopupPlacementCallback = (size, target, _) =>
        {
            if (PresentationSource.FromVisual(button) == null) return [];
            // WPF supplies physical screen pixels, even under mixed DPI.
            var point = button.PointToScreen(new Point());
            double buttonStart = bar.Vertical ? point.X : point.Y;
            double targetThickness = bar.Vertical ? target.Width : target.Height;
            double barStart = bar.CrossStart() ?? buttonStart - (bar.Thickness - targetThickness) / 2;
            var offset = Offset(bar, barStart, buttonStart, target, size);
            return [new CustomPopupPlacement(offset, bar.Vertical ? PopupPrimaryAxis.Vertical : PopupPrimaryAxis.Horizontal)];
        };
        button.Unloaded += (_, _) => { if (tip.IsOpen) tip.IsOpen = false; };
        return tip;
    }

    internal static Point Offset(TaskbarInfo bar, double barStart, double buttonStart, Size target, Size tip)
    {
        double gap = Math.Ceiling(Gap * bar.Scale);
        double across = barStart - buttonStart + (bar.OpensForward
            ? bar.Thickness + gap : -gap - (bar.Vertical ? tip.Width : tip.Height));
        // WPF clamps the centered position along the monitor edge.
        return bar.Vertical ? new Point(across, (target.Height - tip.Height) / 2)
            : new Point((target.Width - tip.Width) / 2, across);
    }
}
