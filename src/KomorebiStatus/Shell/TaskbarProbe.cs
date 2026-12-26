using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace KomorebiStatus.Shell;

internal static class TaskbarProbe
{
    private static readonly Condition Interactive = new AndCondition(
        new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
        new OrCondition(new[] { ControlType.Button, ControlType.CheckBox, ControlType.RadioButton,
            ControlType.ListItem, ControlType.MenuItem, ControlType.Edit, ControlType.ComboBox,
            ControlType.SplitButton, ControlType.TabItem, ControlType.Hyperlink }
            .Select(type => (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, type))
            .ToArray()));

    public static List<TaskbarInfo> Scan()
    {
        var results = new List<TaskbarInfo>();
        foreach (var className in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            nint handle = 0;
            while ((handle = Native.FindWindowEx(0, handle, className, null)) != 0)
            {
                try
                {
                    if (Probe(handle) is { } bar) results.Add(bar);
                }
                catch (Exception ex) when (ex is COMException or InvalidOperationException or
                    ElementNotAvailableException or UnauthorizedAccessException or ArgumentException
                    or System.ComponentModel.Win32Exception or TimeoutException or NotSupportedException)
                {
                    // Explorer can replace its controls during a scan. Retry on the next tick.
                }
            }
        }
        return results;
    }

    internal static TaskbarInfo? Probe(nint handle)
    {
        var monitor = Native.MonitorFromWindow(handle, 2);
        if (Native.ReadMonitor(monitor) is not { } info ||
            !Native.GetWindowRect(handle, out var rect)) return null;
        var dpi = Native.GetDpiForWindow(handle);
        double scale = dpi == 0 ? 1 : dpi / 96d;
        var origin = new Native.Point();
        if (!Native.ClientToScreen(handle, ref origin)) return null;

        var edge = Placement.VisibleBand(ref rect, info, scale);
        bool vertical = edge is TaskbarEdge.Left or TaskbarEdge.Right;
        if ((vertical ? rect.Width : rect.Height) < 22 * scale) return null;
        var blocks = ReadControls(handle, rect, vertical);
        return new TaskbarInfo(handle, monitor, info, rect.Left - origin.X, rect.Top - origin.Y,
            rect.Width, rect.Height, scale, blocks, edge);
    }

    private static Segment[] ReadControls(nint handle, Native.Rect bar, bool vertical)
    {
        var root = AutomationElement.FromHandle(handle);
        int explorer = root.Current.ProcessId;
        if (explorer <= 0) return [];
        var explorerOnly = new PropertyCondition(AutomationElement.ProcessIdProperty, explorer);
        var ranges = new HashSet<Segment>();
        var cache = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
        cache.Add(AutomationElement.BoundingRectangleProperty);
        // Only enter Explorer's direct children. Traversing our own WPF surface
        // would feed our buttons back into free-space detection.
        foreach (AutomationElement host in root.FindAll(TreeScope.Children, explorerOnly))
        {
            using (cache.Activate())
            {
                foreach (AutomationElement item in host.FindAll(TreeScope.Subtree, Interactive))
                {
                    var r = item.Cached.BoundingRectangle;
                    if (!r.IsEmpty && Placement.Project(bar, vertical, r.Left, r.Top, r.Right, r.Bottom) is { } span)
                        ranges.Add(span);
                }
            }
        }
        if (ranges.Count == 0) return [];

        // Reserve the notification zone as one unit, as well as small windows
        // hosted by third-party taskbar tools which do not have UIA buttons.
        var tray = Native.FindWindowEx(handle, 0, "TrayNotifyWnd", null);
        var visited = new HashSet<nint>();
        for (nint child = Native.GetWindow(handle, 5); child != 0 && visited.Add(child); child = Native.GetWindow(child, 2))
        {
            Native.GetWindowThreadProcessId(child, out var owner);
            if (child != tray && (owner == explorer || owner == Environment.ProcessId)) continue;
            if (!Native.IsWindowVisible(child) || !Native.GetWindowRect(child, out var r) ||
                (vertical ? r.Height >= bar.Height : r.Width >= bar.Width)) continue;
            if (Placement.Project(bar, vertical, r.Left, r.Top, r.Right, r.Bottom) is { } span)
                ranges.Add(span);
        }
        return ranges.ToArray();
    }
}
