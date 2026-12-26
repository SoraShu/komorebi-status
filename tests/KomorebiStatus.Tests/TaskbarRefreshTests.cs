using System.Windows.Automation;
using System.Windows.Controls;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;
using KomorebiStatus.UI;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private static void TaskbarRefreshTests()
    {
        // Opening Start on a top-docked taskbar can leave the same shell HWND
        // and visible band intact while its entire set of UIA controls disappears.
        var bar = new TaskbarInfo(1, 2, new() { Flags = 1 }, 0, 0, 2560, 32, 1,
            [new(0, 250), new(2280, 2560)], TaskbarEdge.Top);
        var missing = bar with { Occupied = [] };
        var full = bar with { Occupied = [new(0, 2200), new(2240, 2560)] };
        Check(Placement.Decide(bar, null) == PlacementAction.Place, "normal taskbar accepts a widget");
        Check(Placement.Decide(missing, null) == PlacementAction.Wait, "startup during Start waits for a measurement");
        Check(Placement.Decide(missing, bar) == PlacementAction.Keep, "Start keeps the last safe position");
        Check(Placement.Decide(full, bar) == PlacementAction.Full, "positive evidence of a crowded taskbar supersedes prior space");
        Check(Placement.Decide(bar with { Occupied = [new(0, 500)] }, bar) == PlacementAction.Place,
            "real controls are measured again after Start closes");
        foreach (var changed in new[] { missing with { Handle = 8 }, missing with { Monitor = 9 },
                     missing with { Edge = TaskbarEdge.Bottom }, missing with { Scale = 1.5 },
                     missing with { Width = 1900 }, missing with { Height = 48 },
                     missing with { X = 12 }, missing with { Y = 1 } })
            if (Placement.Decide(changed, bar) != PlacementAction.Wait)
                throw new Exception("Reused an invalid taskbar position");
        Check(true, "unreadable replacement, moved, rotated, resized or rescaled taskbars never inherit a position");

        using var preview = new StatusModel(new(), preview:true);
        using var hosts = new TaskbarHosts();
        var colors = new Palette(false);
        bool Warn(params TaskbarInfo[] bars) => hosts.Refresh(bars, preview, colors, false, (_, _, _) => { });
        Check(!Warn() && !Warn(missing) && !Warn(missing), "startup with no measurements stays quiet");
        Check(!Warn(full, missing with { Handle = 3, Monitor = 4 }), "one unreadable monitor prevents a false global warning");
        Check(Warn(full) && !Warn(full) && !Warn(missing) && !Warn(full), "confirmed full taskbar warns once until recovery");
    }

    // Replay the shell readings against an actual child window. Side tests
    // supply a reading from a temporary parent with its UIA buttons hidden.
    private static async Task VerifyTaskbarRefreshAsync(TaskbarInfo bar, TaskbarInfo? missing = null)
    {
        using var preview = new StatusModel(new(Position:Anchor.Right, Compact:true, HideEmpty:true, Numbered:true), preview:true);
        using var hosts = new TaskbarHosts();
        var colors = new Palette(false);
        bool Warn(TaskbarInfo current, bool redraw = false) =>
            hosts.Refresh([current], preview, colors, redraw, (_, _, _) => { });
        missing ??= bar with { Occupied = [] };
        var full = bar with { Occupied = [new(0, bar.Length)] };
        Check(!Warn(missing) && hosts.Find(bar.Handle) == null, "no widget placed blindly on startup");
        Check(!Warn(bar), "first safe reading after startup");
        var attached = hosts.Find(bar.Handle) ?? throw new Exception("No room to test taskbar host");
        await Task.Delay(100);
        var widget = attached.Handle;
        Check(Native.GetWindowRect(widget, out var before), "record widget before Start");
        var original = ((Border)attached.Root).Child;
        preview.Dispatch(preview.State!.Focused, new(Operation.Layout, Key:"Columns"));
        for (int i = 0; i < 12; i++)
        {
            if (Warn(missing, i == 2) || hosts.Find(bar.Handle)?.Handle != widget ||
                !Native.IsWindowVisible(widget) || !Native.GetWindowRect(widget, out var now) ||
                !now.Equals(before) || ((Border)attached.Root).Child != original)
                throw new Exception($"Missing reading {i} warned, moved, redrew or detached the widget");
        }
        Check(true, "repeated missing readings preserve the visible HWND and bounds without warning");
        Check(!Warn(bar) && hosts.Find(bar.Handle)?.Handle == widget, "recovery reuses the same HWND");
        await Task.Delay(80);
        Check(Descendants<Button>(attached.Root).Any(b => AutomationProperties.GetName(b) == "布局 分栏"),
            "recovery refreshes content changed while Start was open");
        Check(Warn(full) && !Warn(full) && !Native.IsWindow(widget), "real crowding removes widget and warns once");
        Check(!Warn(missing) && hosts.Find(bar.Handle) == null, "no stale widget restored after confirmed crowding");
        Check(!Warn(bar) && hosts.Find(bar.Handle)?.Valid == true, "available space restores widget");
        Check(!Warn(missing with { Scale = bar.Scale + .25 }) && hosts.Find(bar.Handle) == null,
            "geometry change invalidates stale placement without a false warning");
        Check(!Warn(bar) && Warn(full), "a later confirmed shortage can warn again");
    }
}
