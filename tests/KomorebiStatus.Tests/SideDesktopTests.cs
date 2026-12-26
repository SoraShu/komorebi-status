using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;
using KomorebiStatus.UI;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    // Temporary non-activating parent windows let us exercise the real Win32
    // host, screen coordinates and UIA probe without changing Explorer settings.
    private static async Task VerifySidesAsync()
    {
        var monitor = Native.MonitorFromPoint(new(), 2);
        var screen = Native.ReadMonitor(monitor)!.Value.Screen;
        var previous = Native.GetForegroundWindow();
        using var source = new HwndSource(new HwndSourceParameters("Side strip test")
        {
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP
            ExtendedWindowStyle = Native.ExNoActivate | Native.ExToolWindow,
            Width = 48, Height = screen.Height, UsesPerPixelTransparency = true
        }) { SizeToContent = SizeToContent.Manual };
        var surface = new Grid { Background = Brushes.Transparent };
        surface.Children.Add(new Button { Height = 48, VerticalAlignment = VerticalAlignment.Top, Opacity = .01 });
        surface.Children.Add(new Button { Height = 96, VerticalAlignment = VerticalAlignment.Bottom, Opacity = .01 });
        source.RootVisual = surface;
        int dpi = (int)Native.GetDpiForWindow(source.Handle);
        foreach (var edge in new[] { TaskbarEdge.Left, TaskbarEdge.Right })
        {
            int width = 48 * dpi / 96;
            bool left = edge == TaskbarEdge.Left;
            int x = left ? screen.Left : screen.Right - width;
            Check(Native.SetWindowPos(source.Handle, 1, x, screen.Top, width, screen.Height,
                Native.SwpNoActivate | Native.SwpShow), "show test parent at " + edge);
            await Task.Delay(180);
            var handle = source.Handle;
            var bar = await Task.Run(() => TaskbarProbe.Probe(handle))
                ?? throw new Exception("Probe did not recognize the " + edge + " test window");
            Console.WriteLine($"{bar.Edge}: {bar.Width}x{bar.Height}, controls = {string.Join(", ", bar.Occupied)}");
            Check(bar.Edge == edge && bar.Width == width && bar.Height == screen.Height, "native side window detected");
            Check(bar.Occupied.Any(r => r.Start == 0 && r.End >= width - 1) &&
                bar.Occupied.Any(r => r.End == bar.Length && r.Length >= 2 * width - 1), "UIA finds top and bottom buttons");
            surface.Visibility = Visibility.Collapsed;
            await Task.Delay(80);
            var missing = await Task.Run(() => TaskbarProbe.Probe(handle))
                ?? throw new Exception("Losing UIA controls also lost the taskbar");
            Check(missing.SameGeometry(bar) && missing.Occupied.Length == 0,
                "hidden UIA controls leave the parent geometry available");
            surface.Visibility = Visibility.Visible;
            await Task.Delay(80);
            var restored = await Task.Run(() => TaskbarProbe.Probe(handle));
            Check(restored != null && restored.SameGeometry(bar) &&
                restored.Occupied.ToHashSet().SetEquals(bar.Occupied), "UIA recovers the original controls");
            await VerifyTaskbarRefreshAsync(bar, missing);
            var prefs = new Preferences(Position:left ? Anchor.Left : Anchor.Right, Theme:left ? Theme.Light : Theme.Dark);
            await VerifyVerticalStripAsync(bar, prefs, left ? "left" : "right");
            await VerifyVerticalStripAsync(bar, prefs with { Compact = true }, left ? "left-compact" : "right-compact");
        }
        await VerifyRedockingAsync(source);
        Check(previous == Native.GetForegroundWindow(), "side tests do not take focus");
    }

    private static async Task VerifyRedockingAsync(HwndSource source)
    {
        var handle = source.Handle;
        var bar = (await Task.Run(() => TaskbarProbe.Probe(handle)))!;
        var screen = bar.Info.Screen;
        var colors = new Palette(false);
        using var model = new StatusModel(new(), preview:true);
        using var host = new TaskbarHost(bar, model, (_, _, _) => { });
        Check(host.Update(bar, colors, true), "initial right attachment");
        var child = host.Handle;
        int Pixels(int size) => (int)Math.Ceiling(size * bar.Scale);
        foreach (var (edge, thickness) in new[] {
            (TaskbarEdge.Top, 48), (TaskbarEdge.Left, 128), (TaskbarEdge.Right, 32), (TaskbarEdge.Left, 32),
            (TaskbarEdge.Bottom, 48) })
        {
            bool side = edge is TaskbarEdge.Left or TaskbarEdge.Right;
            int width = side ? Pixels(thickness) : screen.Width;
            int height = side ? screen.Height : Pixels(thickness);
            int x = edge == TaskbarEdge.Right ? screen.Right - width : screen.Left;
            int y = edge == TaskbarEdge.Bottom ? screen.Bottom - height : screen.Top;
            Check(Native.SetWindowPos(handle, 1, x, y, width, height, Native.SwpNoActivate | Native.SwpShow),
                "change test dock to " + edge);
            bar = bar with { Edge = edge, Width = width, Height = height, Occupied = [new(0, Pixels(48))] };
            Check(host.Update(bar, colors, false) && host.Handle == child, "reuse child after moving to " + edge);
            await Task.Delay(110);
            Check(Native.GetWindowRect(child, out var r) && r.Left >= x && r.Right <= x + width &&
                r.Top >= y && r.Bottom <= y + height && (r.Height > r.Width) == side, edge + " host changes orientation");
            var root = (StackPanel)((Border)host.Root).Child;
            Check((root.Orientation == Orientation.Vertical) == side, edge + " contents reoriented");
            if (side)
            {
                bool title = Descendants<TextBlock>(host.Root).Any(t => t.Text == "README.md — Code");
                Check(title == (thickness > 100), edge + " shows titles only on wide bars");
                if (title) Render(host.Root, "wide-side");
                await VerifyTipsAsync(host, "moved-" + edge + thickness, "布局 ");
            }
        }
        var vertical = bar with { Edge = TaskbarEdge.Left, Width = Pixels(48), Height = screen.Height };
        var sample = model.State!.Focused;
        var spaces = sample.Workspaces.ToArray();
        spaces[0] = spaces[0] with { Name = "非常长的工作区名称", Active = 18,
            Stack = Enumerable.Repeat(sample.Current.Stack[0], 20).ToArray() };
        sample = sample with { Workspaces = spaces };
        foreach (var prefs in new[] { new Preferences(), new Preferences(Compact:true), new Preferences(ShowTitle:false) })
        {
            using var demo = new StatusModel(prefs, preview:true);
            var strip = new Strip(demo, colors, vertical, (_, _) => { });
            foreach (int across in new[] { 20, 30, 46, 126 })
            foreach (int available in new[] { 32, 52, 78, 90, 143, 144, 150, 192, 232, 279, 324, 436, 520, 1200 })
            {
                var view = strip.Create(sample, available, across);
                view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var plan = StripPlan.Fit(sample, prefs, true, available, true);
                if (view.DesiredSize.Height != plan.Length || view.DesiredSize.Width > across)
                    throw new Exception($"Bad vertical fit {view.DesiredSize} in {across}x{available}, plan {plan.Length}");
                view.Arrange(new Rect(view.DesiredSize));
                var labels = Descendants<TextBlock>(view).Select(t => t.Text).ToList();
                if (plan.LauncherLength == 0 && across == 30 && !labels.Contains("1"))
                    throw new Exception("Long workspace name did not fall back to its number");
                if (plan.LauncherLength == 0 && !Descendants<Button>(view).Any(b =>
                    AutomationProperties.GetName(b).StartsWith("聚焦堆叠窗口 19 ")))
                    throw new Exception("Current stack icon hidden in a tight gap");
                if ((prefs.Compact || !prefs.ShowTitle) && labels.Contains(sample.Current.Current!.Label))
                    throw new Exception("Hidden stack title shown");
            }
        }
        Check(true, "168 narrow, wide and constrained WPF side layouts with long names and a large stack");
        foreach (double scale in new[] { 1.25, 1.5, 1.75, 2.0 })
        foreach (bool compact in new[] { true, false })
        {
            using var preview = new StatusModel(new(Compact:compact), preview:true);
            var strip = new Strip(preview, colors, vertical with { Scale = scale }, (_, _) => { });
            double overflow = 0;
            foreach (int available in new[] { 32, 144, 150, 240, 282, 322, 490, 920 })
            {
                var root = new Border { UseLayoutRounding = true, SnapsToDevicePixels = true };
                VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
                root.Child = strip.Create(sample, available, 32);
                var plan = StripPlan.Fit(sample, preview.Preferences, true, available, true);
                var size = new Size(32, Math.Ceiling(plan.Length * scale) / scale);
                root.Measure(size);
                root.Arrange(new Rect(size));
                var last = Descendants<Button>(root).Last();
                double end = last.TranslatePoint(new Point(0, last.ActualHeight), root).Y;
                overflow = Math.Max(overflow, (end - size.Height) * scale);
            }
            Check(overflow <= 0.01, $"last vertical button fits at {scale:P0} compact={compact}, overflow={overflow:0.##}px");
        }
    }

    private static async Task VerifyVerticalStripAsync(TaskbarInfo bar, Preferences prefs, string name)
    {
        using var model = new StatusModel(prefs, preview:true);
        var colors = new Palette(prefs.IsDark());
        var flyout = new Flyout(model, () => { });
        using var host = new TaskbarHost(bar, model, (b, tab, trigger) => flyout.Show(tab, b, trigger, colors));
        model.Changed += () => host.Update(bar, colors, true);
        Check(host.Update(bar, colors, true), name + " embedded");
        await Task.Delay(150);
        Check(host.Valid && Native.IsWindowVisible(host.Handle), name + " visible child");
        if (!Native.GetWindowRect(host.Handle, out var rect)) throw new Exception("Missing child bounds");
        var start = new Native.Point { X = bar.X, Y = bar.Y };
        Check(Native.ClientToScreen(bar.Handle, ref start) && rect.Left >= start.X && rect.Right <= start.X + bar.Width &&
            rect.Top >= start.Y && rect.Bottom <= start.Y + bar.Height &&
            bar.Occupied.All(r => rect.Top >= start.Y + r.End || rect.Bottom <= start.Y + r.Start),
            name + " child avoids native controls");
        var buttons = Descendants<Button>(host.Root).ToArray();
        Check(buttons.Length == (prefs.Compact ? 12 : 13), name + " workspace, layout, stack and preview actions");
        var bounds = buttons.Select(button => button.PointToScreen(new Point())).ToArray();
        Check(bounds.Zip(bounds.Skip(1), (a, b) => b.Y > a.Y && Math.Abs(a.X - b.X) < 1.5).All(b => b),
            name + " buttons form a vertical column");
        Check(buttons.All(b => b.ActualWidth <= host.Root.ActualWidth &&
            b.PointToScreen(new Point(0, b.ActualHeight)).Y <= rect.Bottom + 1), name + " buttons fit inside host");
        bool wide = !prefs.Compact && prefs.ShowTitle && host.Root.ActualWidth >= 92;
        var texts = Descendants<TextBlock>(host.Root).Select(t => t.Text).ToList();
        Check(texts.Contains("README.md — Code") == wide && !texts.Any(t => t.Contains('/')),
            name + " titles follow width and compact preference");
        Render(host.Root, name);
        Button Find(string prefix) => Descendants<Button>(host.Root).Single(b => AutomationProperties.GetName(b).StartsWith(prefix));
        void Press(string prefix) => Find(prefix).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Wheel(string prefix)
        {
            var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120)
                { RoutedEvent = Mouse.PreviewMouseWheelEvent };
            Find(prefix).RaiseEvent(wheel);
            Check(wheel.Handled, "wheel on " + prefix);
        }
        try
        {
            await VerifyTipsAsync(host, name, "工作区 I ", "布局 ", "聚焦堆叠窗口 2 ");
            foreach (var (prefix, tab) in new[] { ("工作区 I ", Tab.Workspaces), ("布局 ", Tab.Layouts),
                         ("聚焦堆叠窗口 2 ", Tab.Stack), ("更多选项", Tab.Settings) })
            {
                if (prefs.Compact && tab == Tab.Settings) continue;
                var target = Find(prefix);
                var center = target.PointToScreen(new Point(0, target.ActualHeight / 2)).Y;
                Press(prefix);
                await Task.Delay(130);
                Check(flyout.IsOpen && flyout.Current == tab, name + " opens " + tab);
                var first = flyout.Root.PointToScreen(new Point());
                var end = flyout.Root.PointToScreen(new Point(flyout.Root.ActualWidth, flyout.Root.ActualHeight));
                var screen = bar.Info.Screen;
                double expected = Math.Clamp(center - (end.Y - first.Y) / 2, screen.Top, screen.Bottom - (end.Y - first.Y));
                double gap = bar.Edge == TaskbarEdge.Left ? first.X - start.X - bar.Width : start.X - end.X;
                Console.WriteLine($"{name} {tab}: anchor={center} popup={first}..{end} expected top={expected} gap={gap}");
                Check(Math.Abs(gap) <= 1.5 && Math.Abs(first.Y - expected) <= 1.5 && first.X >= screen.Left &&
                    end.X <= screen.Right, name + " panel beside the strip and vertically centered or clamped");
                if (tab == Tab.Layouts || tab == Tab.Stack)
                    Render(flyout.Root, name + (tab == Tab.Stack ? "-stack" : "-layouts"));
                if (tab == Tab.Settings)
                {
                    var names = Descendants<Button>(flyout.Root).Select(AutomationProperties.GetName).ToArray();
                    Check(names.Contains("位置 靠上") && names.Contains("位置 靠下"), name + " vertical position choices");
                    flyout.CheckTaskbar([bar with { Edge = TaskbarEdge.Bottom }]);
                    Check(!flyout.IsOpen, name + " stale popup closes on dock change");
                }
                flyout.Close();
            }
            if (prefs.Compact)
            {
                var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
                    { RoutedEvent = UIElement.MouseRightButtonUpEvent };
                ((Border)host.Root).Child.RaiseEvent(click);
                await Task.Delay(120);
                Check(click.Handled && flyout.IsOpen && flyout.Current == Tab.Settings &&
                    Descendants<Button>(flyout.Root).Any(b => AutomationProperties.GetName(b) == "位置 靠上"),
                    name + " right click reaches vertical settings");
                flyout.Close();
            }
            Press("聚焦堆叠窗口 1 ");
            await Task.Delay(65);
            Check(model.State!.Focused.Current.Active == 0, name + " direct stack selection");
            Wheel("聚焦堆叠窗口 1 ");
            await Task.Delay(65);
            Check(model.State.Focused.Current.Active == 1, name + " stack wheel");
            Wheel("布局 ");
            await Task.Delay(65);
            Check(model.State.Focused.Current.Layout == "Columns", name + " layout wheel");
            Wheel("工作区 I ");
            await Task.Delay(65);
            Check(model.State.Focused.Active == 1 && Find("聚焦堆叠窗口 1 ") != null, name + " workspace wheel and single icon");
            Press("工作区 III ");
            await Task.Delay(65);
            Check(model.State.Focused.Active == 2 && Find("空工作区") != null, name + " empty workspace");
            model.TogglePreview();
            await Task.Delay(65);
            Check(Find("启动 komorebi").ActualHeight == 32 && host.Root.ActualHeight <= 33, name + " offline launcher");
        }
        finally { flyout.Close(); }
    }
}
