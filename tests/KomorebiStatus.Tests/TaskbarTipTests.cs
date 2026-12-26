using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using KomorebiStatus.Shell;
using KomorebiStatus.UI;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private static void TaskbarTipTests()
    {
        foreach (var (screenTop, bottom, scale) in new[]
        {
            (0, true, 1d), (-1440, true, 1.25), (-320, false, 1.5), (900, false, 2d)
        })
        {
            var screen = new Native.Rect { Left = -2560, Right = 0, Top = screenTop, Bottom = screenTop + 1440 };
            var bar = new TaskbarInfo(0, 0, new() { Screen = screen }, 0, 0, screen.Width, (int)(48 * scale), scale, [],
                bottom ? TaskbarEdge.Bottom : TaskbarEdge.Top);
            int barTop = bottom ? screen.Bottom - bar.Height : screen.Top;
            double triggerTop = barTop + 8 * scale;
            foreach (var (width, height) in new[] { (26, 38), (23, 164), (190, 56) })
            {
                var trigger = new Size(width * scale, 32 * scale);
                var tip = new Size((height == 164 ? 378 : 128) * scale, height * scale);
                var offset = TaskbarTip.Offset(bar, barTop, triggerTop, trigger, tip);
                var tipTop = triggerTop + offset.Y;
                double gap = bottom ? barTop - tipTop - tip.Height : tipTop - barTop - bar.Height;
                Check(gap == Math.Ceiling(4 * scale) && offset.X + tip.Width / 2 == trigger.Width / 2,
                    $"tooltip centered outside {(bottom ? "bottom" : "top")} taskbar at {scale:P0}, button {width}");
            }
        }
    }

    private static async Task VerifyTipRefreshAsync(TaskbarHost host, StatusModel preview, TaskbarInfo bar, Palette colors)
    {
        var stack = preview.State!.Focused.Current.Stack;
        var original = stack[1];
        var old = (ToolTip)Descendants<Button>(host.Root).Single(b =>
            AutomationProperties.GetName(b).StartsWith("聚焦堆叠窗口 2 ")).ToolTip;
        old.IsOpen = true;
        await Task.Delay(160);
        try
        {
            stack[1] = original with { Title = string.Concat(Enumerable.Repeat("很长的窗口标题 — example.txt ", 40)) };
            Check(host.Update(bar, new Palette(true), true), "redraw with long title in dark mode");
            await Task.Delay(200);
            Check(!old.IsOpen, "unloaded button closes its tooltip");
            await VerifyTipsAsync(host, "long", "聚焦堆叠窗口 2 ");
        }
        finally
        {
            old.IsOpen = false;
            stack[1] = original;
            host.Update(bar, colors, true);
        }
        await Task.Delay(80);
    }

    private static async Task VerifyTipsAsync(TaskbarHost host, string category, params string[] prefixes)
    {
        var bar = host.Bar;
        var origin = new Native.Point { X = bar.X, Y = bar.Y };
        Check(Native.ClientToScreen(bar.Handle, ref origin), category + " taskbar origin");
        var screen = bar.Info.Screen;
        bool vertical = bar.Vertical;
        var buttons = Descendants<Button>(host.Root).ToArray();
        Check(buttons.Length > 0 && buttons.All(b => ToolTipService.GetIsEnabled(b) &&
            ToolTipService.GetToolTip(b) is ToolTip t && t.PlacementTarget == b && t.Placement == PlacementMode.Custom &&
            (string)t.Content == AutomationProperties.GetHelpText(b)), category + " all buttons have anchored accessible tooltips");
        foreach (string prefix in prefixes)
        {
            var button = buttons.Single(b => AutomationProperties.GetName(b).StartsWith(prefix));
            var tip = (ToolTip)button.ToolTip;
            var foreground = Native.GetForegroundWindow();
            try
            {
                tip.IsOpen = true;
                await Task.Delay(170);
                var source = PresentationSource.FromVisual(tip) as HwndSource;
                if (source == null || !Native.IsWindowVisible(source.Handle) || !Native.GetWindowRect(source.Handle, out var rect))
                    throw new Exception("No visible tooltip window for " + prefix);
                var center = button.PointToScreen(new Point(button.ActualWidth / 2, button.ActualHeight / 2));
                double expected = vertical
                    ? Math.Clamp(center.Y - rect.Height / 2d, screen.Top, screen.Bottom - rect.Height)
                    : Math.Clamp(center.X - rect.Width / 2d, screen.Left, screen.Right - rect.Width);
                int gap = bar.Edge switch
                {
                    TaskbarEdge.Left => rect.Left - (origin.X + bar.Width),
                    TaskbarEdge.Right => origin.X - rect.Right,
                    TaskbarEdge.Top => rect.Top - (origin.Y + bar.Height),
                    _ => origin.Y - rect.Bottom
                };
                string name = category + " " + prefix;
                Console.WriteLine($"{name} tooltip: x={rect.Left}..{rect.Right}, y={rect.Top}..{rect.Bottom}, gap={gap}");
                Check(rect.Height > 0 && rect.Width > 0 && gap > 0 && Math.Abs(gap - Math.Ceiling(TaskbarTip.Gap * bar.Scale)) <= 1,
                    name + " tooltip clears the entire taskbar");
                Check(Math.Abs((vertical ? rect.Top : rect.Left) - expected) <= 1.5 &&
                    rect.Left >= screen.Left && rect.Right <= screen.Right && rect.Top >= screen.Top && rect.Bottom <= screen.Bottom,
                    name + " tooltip centered or clamped to screen");
                Check(Native.GetForegroundWindow() == foreground && !tip.IsHitTestVisible, name + " tooltip leaves focus and input alone");
                if (category == "long")
                    Check(tip.ActualWidth <= 380 && tip.ActualHeight is > 56 and <= 166, "long tooltip wraps within its size limit");
                if (prefix == "布局 " || prefix == "聚焦堆叠窗口 2 ")
                    Render(tip, category + (prefix == "布局 " ? "-layout-tip" : "-icon-tip"));
            }
            finally { tip.IsOpen = false; }
        }
    }
}
