namespace KomorebiStatus.Shell;

// The stored Left/Right preferences map to top/bottom on a vertical taskbar.
internal enum Anchor { Auto, Left, Right }
internal enum TaskbarEdge { Bottom, Top, Left, Right }
internal enum PlacementAction { Place, Keep, Wait, Full }
internal readonly record struct Segment(int Start, int End)
{
    public int Length => End - Start;
}

internal static class Placement
{
    // Explorer's transparent surface sometimes extends into the work area.
    // Trim only the reserved band, keeping an auto-hidden bar at full size.
    public static TaskbarEdge VisibleBand(ref Native.Rect rect, Native.MonitorInfo info, double scale)
    {
        var screen = info.Screen;
        var work = info.Work;
        if (rect.Height > rect.Width)
        {
            if (rect.Left + rect.Width / 2d < screen.Left + screen.Width / 2d)
            {
                if (work.Left - screen.Left >= 24 * scale && rect.Left <= screen.Left)
                    rect.Right = Math.Min(rect.Right, work.Left);
                return TaskbarEdge.Left;
            }
            if (screen.Right - work.Right >= 24 * scale && rect.Right >= screen.Right)
                rect.Left = Math.Max(rect.Left, work.Right);
            return TaskbarEdge.Right;
        }
        if (rect.Top + rect.Height / 2d < screen.Top + screen.Height / 2d)
        {
            if (work.Top - screen.Top >= 24 * scale && rect.Top <= screen.Top)
                rect.Bottom = Math.Min(rect.Bottom, work.Top);
            return TaskbarEdge.Top;
        }
        if (screen.Bottom - work.Bottom >= 24 * scale && rect.Bottom >= screen.Bottom)
            rect.Top = Math.Max(rect.Top, work.Bottom);
        return TaskbarEdge.Bottom;
    }

    // Project intersecting screen bounds onto the long axis of the visible band.
    public static Segment? Project(Native.Rect bar, bool vertical, double left, double top, double right, double bottom)
    {
        if (right <= left || bottom <= top || left >= bar.Right || right <= bar.Left ||
            top >= bar.Bottom || bottom <= bar.Top) return null;
        int origin = vertical ? bar.Top : bar.Left;
        int start = (int)Math.Floor(vertical ? top : left) - origin;
        int end = (int)Math.Ceiling(vertical ? bottom : right) - origin;
        return new(Math.Max(0, start), Math.Min(vertical ? bar.Height : bar.Width, end));
    }

    // Start and Search can hide every Explorer control for the entire time
    // they are open. An empty reading cannot justify moving or adding a widget.
    public static PlacementAction Decide(TaskbarInfo bar, TaskbarInfo? attached)
    {
        if (bar.Occupied.Length == 0)
            return attached != null && bar.SameGeometry(attached) ? PlacementAction.Keep : PlacementAction.Wait;

        int minimum = (int)Math.Ceiling(32 * bar.Scale);
        return Pick(bar.Length, bar.Occupied, bar.Scale, Anchor.Auto, minimum, minimum) == null
            ? PlacementAction.Full : PlacementAction.Place;
    }

    public static Segment? Pick(int length, IEnumerable<Segment> occupied, double scale,
        Anchor anchor, int desired, int minimum)
    {
        var ranges = occupied.Where(r => r.End > r.Start && r.End > 0 && r.Start < length)
                             .OrderBy(r => r.Start).ToArray();
        if (ranges.Length == 0) return null;
        int padding = (int)Math.Ceiling(8 * scale);
        var free = new List<Segment>();
        int start = padding;
        foreach (var range in ranges)
        {
            if (range.Start - padding - start >= minimum)
                free.Add(new(start, range.Start - padding));
            start = Math.Max(start, range.End + padding);
        }
        if (length - padding - start >= minimum)
            free.Add(new(start, length - padding));
        if (free.Count == 0) return null;
        if (anchor == Anchor.Right) return free[^1];
        if (anchor == Anchor.Left) return free[0];
        // Prefer the first free gap when either end has room for the full strip.
        return free.MaxBy(gap => Math.Min(desired, gap.Length));
    }
}

internal sealed record TaskbarInfo(nint Handle, nint Monitor, Native.MonitorInfo Info,
    int X, int Y, int Width, int Height, double Scale, Segment[] Occupied, TaskbarEdge Edge)
{
    public bool Primary => (Info.Flags & 1) != 0;
    public bool Vertical => Edge is TaskbarEdge.Left or TaskbarEdge.Right;
    public bool OpensForward => Edge is TaskbarEdge.Left or TaskbarEdge.Top;
    public int Length => Vertical ? Height : Width;
    public int Thickness => Vertical ? Width : Height;

    public bool SameGeometry(TaskbarInfo other) =>
        Handle == other.Handle && Monitor == other.Monitor && Edge == other.Edge && Scale == other.Scale &&
        X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;

    // Auto-hide can move the taskbar between scans.
    public int? CrossStart()
    {
        var point = new Native.Point { X = X, Y = Y };
        if (!Native.ClientToScreen(Handle, ref point)) return null;
        return Vertical ? point.X : point.Y;
    }

    public (int X, int Y, int Width, int Height) ChildBounds(Segment gap, bool alignEnd, int length, int thickness)
    {
        int along = alignEnd ? gap.End - length : gap.Start;
        int across = (Thickness - thickness) / 2;
        return Vertical ? (X + across, Y + along, thickness, length) : (X + along, Y + across, length, thickness);
    }
}
