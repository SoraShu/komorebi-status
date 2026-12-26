using KomorebiStatus.Shell;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private static void ProbeTest()
    {
        var bars = TaskbarProbe.Scan();
        Check(bars.Count > 0, "real taskbar detected");
        foreach (var bar in bars)
        {
            var chosen = Placement.Pick(bar.Length, bar.Occupied, bar.Scale, Anchor.Auto, 560, 32);
            Console.WriteLine($"Taskbar {bar.Handle} {bar.Edge}  {bar.Width}x{bar.Height} @ {bar.Scale}  {bar.Occupied.Length} controls  available {chosen}");
            var widget = Native.FindWindowEx(bar.Handle, 0, null, "Komorebi Status");
            if (widget != 0)
            {
                Native.GetWindowThreadProcessId(widget, out var pid);
                var start = new Native.Point { X = bar.X, Y = bar.Y };
                Check(Native.IsWindowVisible(widget) && Native.ClientToScreen(bar.Handle, ref start) &&
                    Native.GetWindowRect(widget, out var rect) && rect.Left >= start.X && rect.Top >= start.Y &&
                    rect.Right <= start.X + bar.Width && rect.Bottom <= start.Y + bar.Height &&
                    rect.Width > 0 && rect.Height > 0, $"installed widget PID {pid} is visible inside the {bar.Edge} taskbar");
            }
            Check(chosen != null && bar.Occupied.All(r =>
                r.End <= chosen.Value.Start || r.Start >= chosen.Value.End), "available area excludes shell controls");
        }
    }

    private static void PlacementTests()
    {
        Segment[] busy = [new(1126, 1435), new(2175, 2560), new(2207, 2239)];
        Check(Placement.Pick(2560, busy, 1, Anchor.Auto, 520, 32) == new Segment(8,1118), "native centered taskbar");
        Check(Placement.Pick(2560, busy, 1, Anchor.Right, 520, 32) == new Segment(1443,2167), "right gap");
        Check(Placement.Pick(1920, [new(0,750),new(1500,2100)], 1.5, Anchor.Auto, 780, 48)
            == new Segment(762,1488), "left-aligned taskbar at 150%");
        Check(Placement.Pick(1920, [], 1, Anchor.Auto, 520, 32) == null, "missing UIA data");
        Check(Placement.Pick(1920, [new(0,1400),new(1432,1920)], 1, Anchor.Auto, 520, 32) == null, "tray fallback when full");
        var random = new Random(901);
        for (var i = 0; i < 5000; i++)
        {
            var width = random.Next(500,5000);
            var blocked = Enumerable.Range(0, random.Next(1,80)).Select(_ =>
            {
                int start = random.Next(-100, width);
                return new Segment(start, start + random.Next(1,300));
            }).ToList();
            double scale = random.Next(4,12) / 4d;
            var pick = Placement.Pick(width, blocked, scale, (Anchor)(i % 3), 480, 32);
            if (pick is { } gap && (gap.Start < 0 || gap.End > width || gap.Length < 32 ||
                blocked.Any(r => r.Start < gap.End && r.End > gap.Start)))
                throw new Exception($"Bad placement {gap}");
        }
        Check(true, "5,000 randomized taskbars avoid occupied ranges");
    }
}
