using System.Windows;
using KomorebiStatus.Shell;
using KomorebiStatus.UI;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private static void SidePlacementTests()
    {
        foreach (bool left in new[] { true, false })
        foreach (double scale in new[] { 1d, 1.25, 1.5, 1.75, 2d })
        {
            int width = (int)(48 * scale);
            var screen = new Native.Rect { Left = -2560, Top = -480, Right = 0, Bottom = 960 };
            var work = screen;
            var raw = screen;
            if (left)
            {
                work.Left += width;
                raw.Right = work.Left + 12;
            }
            else
            {
                work.Right -= width;
                raw.Left = work.Right - 12;
            }
            var info = new Native.MonitorInfo { Screen = screen, Work = work };
            var rect = raw;
            var edge = Placement.VisibleBand(ref rect, info, scale);
            var bar = new TaskbarInfo(0, 0, info, rect.Left - raw.Left, 0, rect.Width, rect.Height, scale, [], edge);
            string label = $"{edge} {scale:P0}";
            Check(edge == (left ? TaskbarEdge.Left : TaskbarEdge.Right) && bar.Vertical &&
                bar.Thickness == width && bar.Length == screen.Height, label + " visible band");

            var occupied = Placement.Project(rect, true, rect.Left, rect.Top + 420.5, rect.Right, rect.Top + 710.25);
            var tray = Placement.Project(rect, true, rect.Left, rect.Bottom - 190, rect.Right, rect.Bottom + 3);
            Check(occupied == new Segment(420, 711) && tray == new Segment(1250, 1440) &&
                Placement.Project(rect, true, rect.Right, 0, rect.Right + 40, 41) == null,
                label + " vertical controls, tray and off-bar bounds");
            Segment[] blocks = [occupied!.Value, tray!.Value];
            var top = Placement.Pick(bar.Length, blocks, scale, Anchor.Left, 380, 32)!.Value;
            var bottom = Placement.Pick(bar.Length, blocks, scale, Anchor.Right, 380, 32)!.Value;
            int inset = (int)Math.Ceiling(8 * scale);
            var upper = bar.ChildBounds(top, false, 380, width - 6);
            var lower = bar.ChildBounds(bottom, true, 380, width - 6);
            Check(upper.Y == inset && lower.Y + lower.Height == 1250 - inset &&
                upper.X == bar.X + 3 && upper.Width == width - 6 && upper.Height == 380 &&
                lower.X == upper.X && upper.Y + upper.Height <= 420 && lower.Y >= 711,
                label + " top/bottom attachment and centered width");
            var auto = Placement.Pick(bar.Length, blocks, scale, Anchor.Auto, 435, 32);
            Check(auto == bottom, label + " automatic placement chooses sufficient length");

            var button = new Size(width - 8, 28 * scale);
            var tip = new Size(238 * scale, 56 * scale);
            var offset = TaskbarTip.Offset(bar, rect.Left, rect.Left + 4, button, tip);
            double gap = left ? offset.X + 4 - width : -offset.X - 4 - tip.Width;
            Check(gap == Math.Ceiling(TaskbarTip.Gap * scale) &&
                offset.Y + tip.Height / 2 == button.Height / 2, label + " tooltip opens toward desktop");

            var hidden = rect;
            if (left) { hidden.Left -= width - 2; hidden.Right -= width - 2; }
            else { hidden.Left += width - 2; hidden.Right += width - 2; }
            info.Work = screen;
            Check(Placement.VisibleBand(ref hidden, info, scale) == edge && hidden.Width == width,
                label + " auto-hidden band retains width");
        }
    }
}
