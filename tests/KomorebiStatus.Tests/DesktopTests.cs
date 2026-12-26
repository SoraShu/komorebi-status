using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;
using KomorebiStatus.UI;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(Native.Point point);

    private static void DesktopTest(bool sides)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Exception? failure = null;
        app.Startup += async (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(".local");
                if (sides) await VerifySidesAsync();
                else await VerifyOnDesktop();
            }
            catch (Exception ex) { failure = ex; }
            finally { app.Shutdown(); }
        };
        app.Run();
        if (failure != null) throw new Exception("Desktop check failed", failure);
    }

    private static async Task VerifyOnDesktop()
    {
        var bars = await Task.Run(TaskbarProbe.Scan);
        var bar = bars.First(b => b.Primary);
        await VerifyTaskbarRefreshAsync(bar);
        if (bar.Vertical)
        {
            await VerifyVerticalStripAsync(bar, new(), "native-side");
            return;
        }
        using var model = new StatusModel(new(), preview:true);
        var colors = new Palette(model.Preferences.IsDark());
        var previous = Native.GetForegroundWindow();
        var flyout = new Flyout(model, () => { });
        using var host = new TaskbarHost(bar, model, (current, tab, trigger) => flyout.Show(tab, current, trigger, colors));
        Check(host.Update(bar, colors, true), "embedded");
        model.Changed += () => host.Update(bar, colors, true);
        await Task.Delay(450);
        Check(host.Valid, "actual Explorer parent");
        Check(Native.GetWindowRect(host.Handle, out var rect), "child bounds");
        Console.WriteLine($"Child: {host.Handle}  x={rect.Left} y={rect.Top} w={rect.Width} h={rect.Height}  WPF: {host.Root.ActualWidth}x{host.Root.ActualHeight}");
        Capture("taskbar-preview", rect.Left, rect.Top - 6, rect.Width + 6, rect.Height + 12);
        Check(Native.GetForegroundWindow() == previous, "no focus theft on show");
        var scan = (await Task.Run(TaskbarProbe.Scan)).First(b => b.Primary);
        Check(host.Update(scan, colors, false), "second UIA scan after attach");
        Native.GetWindowRect(host.Handle, out var second);
        Check(rect.Left == second.Left && rect.Width == second.Width, "stable after rescan");
        var buttons = Descendants<Button>(host.Root).ToArray();
        Check(buttons.Length == 14, "workspace, layout, stack, three shortcuts, preview and menu");
        await VerifyTipsAsync(host, "normal", "工作区 I ", "布局 ", "聚焦堆叠窗口 2 ", "堆叠 ", "更多选项");
        var shortcut = buttons.Single(b => AutomationProperties.GetName(b).StartsWith("聚焦堆叠窗口 1"));
        shortcut.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(model.State?.Focused.Current.Active == 0, "direct stack icon switch");
        await Task.Delay(55);
        void WheelAt(string prefix, int delta)
        {
            var target = Descendants<Button>(host.Root).Single(b => AutomationProperties.GetName(b).StartsWith(prefix));
            var wheel = new System.Windows.Input.MouseWheelEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, delta)
            { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseWheelEvent };
            target.RaiseEvent(wheel);
            Check(wheel.Handled, "wheel on " + prefix);
        }
        WheelAt("堆叠 ", -120);
        Check(model.State?.Focused.Current.Active == 1, "cycle stack");
        await Task.Delay(50);
        WheelAt("布局 ", -120);
        Check(model.State?.Focused.Current.Layout == "Columns", "cycle layout");
        await Task.Delay(50);
        WheelAt("布局 ", 120);
        await Task.Delay(50);
        WheelAt("工作区 I ", 120);
        Check(model.State?.Focused.Active == 6, "cycle workspaces backwards across first item");
        await Task.Delay(50);
        WheelAt("工作区 VII ", -120);
        Check(model.State?.Focused.Active == 0, "cycle workspaces forwards across last item");
        await Task.Delay(60);
        buttons = Descendants<Button>(host.Root).ToArray();
        var button = buttons[2];
        var p = button.PointToScreen(new Point(button.ActualWidth/2,button.ActualHeight/2));
        Check(WindowFromPoint(new() { X = (int)p.X, Y = (int)p.Y }) == host.Handle, "widget receives input");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(model.State?.Focused.Active == 1, "switch preview workspace");
        await Task.Delay(80);
        Button Press(string name)
        {
            var item = Descendants<Button>(host.Root).Single(b => AutomationProperties.GetName(b).StartsWith(name));
            item.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return item;
        }
        var anchor = Press("布局 ");
        try
        {
            async Task VerifyPanel(Tab tab, string image)
            {
                await Task.Delay(160);
                Check(flyout.IsOpen && flyout.Current == tab, image + " open");
                CheckAnchor(flyout, anchor, bar, rect, image);
                Check(previous == Native.GetForegroundWindow(), "flyout does not take focus");
                Render(flyout.Root, image);
            }
            void Click(string name)
            {
                var target = Descendants<Button>(flyout.Root).Single(b => AutomationProperties.GetName(b).StartsWith(name));
                target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            await VerifyPanel(Tab.Layouts, "layouts");
            Click("切换布局 网格");
            Check(!flyout.IsOpen && model.State?.Focused.Current.Layout == "Grid", "select grid layout");
            model.Dispatch(model.State!.Focused, new(Operation.Workspace, 0));
            await Task.Delay(70);
            anchor = Press("堆叠 ");
            await VerifyPanel(Tab.Stack, "stack");
            Click("选择堆叠窗口 3");
            Check(!flyout.IsOpen && model.State!.Focused.Current.Active == 2, "select stack entry");
            await Task.Delay(70);
            anchor = Press("工作区 I ");
            await VerifyPanel(Tab.Workspaces, "workspaces");
            Click("设置");
            await VerifyPanel(Tab.Settings, "settings-from-workspaces");
            flyout.Close();
            anchor = Press("更多选项");
            await VerifyPanel(Tab.Settings, "settings");
            flyout.Refresh(new Palette(true));
            await VerifyPanel(Tab.Settings, "dark");
            Click("退出预览");
            await Task.Delay(50);
            Check(model.State == null && !flyout.IsOpen, "leave preview");
            await VerifyTipsAsync(host, "offline", "启动 komorebi");
            anchor = Press("启动 komorebi");
            await VerifyPanel(Tab.Settings, "offline");
            flyout.Close();
            model.TogglePreview();
            var plan = new Strip(model, colors, bar, (_, _) => { });
            foreach (int width in new[] { 32, 80, 152, 206, 295, 346, 480, 685, 980 })
            {
                var content = plan.Create(model.State!.Focused, width, 32);
                content.Measure(new Size(double.PositiveInfinity, 32));
                Check(content.DesiredSize.Width <= width && content.DesiredSize.Height <= 32,
                    "WPF content fits " + width + " pixels");
            }
        }
        finally { flyout.Close(); }
        host.Dispose();
        await VerifyCompactAsync(bar, colors);
    }

    private static void CheckAnchor(Flyout flyout, Button anchor, TaskbarInfo bar, Native.Rect rect, string name)
    {
        var pos = flyout.Root.PointToScreen(new Point(0,0));
        var end = flyout.Root.PointToScreen(new Point(flyout.Root.ActualWidth, flyout.Root.ActualHeight));
        double center = anchor.PointToScreen(new Point(anchor.ActualWidth/2, 0)).X;
        double expected = Math.Clamp(center - (end.X - pos.X)/2, bar.Info.Screen.Left, bar.Info.Screen.Right - (end.X - pos.X));
        Console.WriteLine($"{name}: trigger={center}, popup={pos.X}..{end.X}, expected left={expected}");
        Check(Math.Abs(pos.X - expected) <= 1.5, name + " centered on trigger or clamped to monitor");
        double offset = bar.OpensForward ? pos.Y - rect.Bottom : rect.Top - end.Y;
        Check(pos.Y >= bar.Info.Screen.Top && Math.Abs(offset) <= 1.5, "panel directly beside taskbar");
    }

    private static async Task VerifyCompactAsync(TaskbarInfo bar, Palette colors)
    {
        using var compact = new StatusModel(new(Compact:true, Position:Anchor.Right), preview:true);
        var flyout = new Flyout(compact, () => { });
        using var host = new TaskbarHost(bar, compact, (b, tab, item) => flyout.Show(tab, b, item, colors));
        compact.Changed += () => host.Update(bar, colors, true);
        Check(host.Update(bar, colors, true), "compact attached");
        await Task.Delay(220);
        Check(Native.GetWindowRect(host.Handle, out var rect), "compact bounds");
        Capture("compact", rect.Left, rect.Top - 6, rect.Width, rect.Height + 12);
        Button[] Icons() => Descendants<Button>(host.Root).Where(b =>
            AutomationProperties.GetName(b).StartsWith("聚焦堆叠窗口 ")).ToArray();
        void NoText()
        {
            var labels = Descendants<TextBlock>(host.Root).Select(t => t.Text).ToList();
            Check(!labels.Any(t => t.Contains('/') || t == "0" || t == "1" || t == "\uE81E" ||
                compact.State!.Focused.Current.Stack.Any(w => w.Label == t)), "icons without stack counter or title");
        }
        try
        {
            Check(Icons().Length == 3 && Icons()[1].BorderThickness.Left > 0, "one compact icon per window, current marked");
            NoText();
            await VerifyTipsAsync(host, "compact", "工作区 I ", "布局 ", "聚焦堆叠窗口 2 ");
            await VerifyTipRefreshAsync(host, compact, bar, colors);
            foreach (var (name, tab) in new[] { ("工作区 I ", Tab.Workspaces), ("布局 ", Tab.Layouts), ("聚焦堆叠窗口 2 ", Tab.Stack) })
            {
                var target = Descendants<Button>(host.Root).Single(b => AutomationProperties.GetName(b).StartsWith(name));
                target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(100);
                Check(flyout.IsOpen && flyout.Current == tab, "compact " + tab);
                CheckAnchor(flyout, target, bar, rect, "compact " + tab);
                flyout.Close();
            }
            Icons()[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(65);
            Check(compact.State?.Focused.Current.Active == 2, "compact direct switch");
            var wheel = new System.Windows.Input.MouseWheelEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, -120)
            { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseWheelEvent };
            Icons()[2].RaiseEvent(wheel);
            await Task.Delay(65);
            Check(wheel.Handled && compact.State?.Focused.Current.Active == 0, "compact wheel wraps");
            compact.Dispatch(compact.State!.Focused, new(Operation.Workspace, 1));
            await Task.Delay(65);
            Check(Icons().Length == 1, "compact shows actual single window icon");
            NoText();
            compact.Dispatch(compact.State!.Focused, new(Operation.Workspace, 2));
            await Task.Delay(65);
            Check(Icons().Length == 0 && Descendants<Button>(host.Root).Any(b => AutomationProperties.GetName(b) == "空工作区"),
                "empty compact stack has a placeholder");
            NoText();
        }
        finally { flyout.Close(); }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T item) yield return item;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static void Render(FrameworkElement element, string name)
    {
        var image = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),
            96, 96, PixelFormats.Pbgra32);
        image.Render(element);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(".local", name + ".png"));
        encoder.Save(file);
    }

    private static void Capture(string name, int x, int y, int width, int height)
    {
        Directory.CreateDirectory(".local");
        using var bitmap = new System.Drawing.Bitmap(width, height);
        using var g = System.Drawing.Graphics.FromImage(bitmap);
        g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(width, height));
        bitmap.Save(Path.Combine(".local", name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
    }
}
