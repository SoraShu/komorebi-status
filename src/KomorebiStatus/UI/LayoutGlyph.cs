using System.Windows;
using System.Windows.Media;

namespace KomorebiStatus.UI;

/// <summary>The same tile diagrams are used in the strip and the layout picker.</summary>
internal sealed class LayoutGlyph : FrameworkElement
{
    private readonly string _key;
    private readonly Brush _color;
    public LayoutGlyph(string key, Brush color, double width = 20, double height = 16)
    {
        _key = key;
        _color = color;
        Width = width;
        Height = height;
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Center;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, gap = w > 25 ? 2.4 : 1.6;
        void Tile(double x, double y, double right, double bottom, bool primary = false)
        {
            double x1 = (w + gap) * x, y1 = (h + gap) * y;
            double x2 = (w + gap) * right - gap, y2 = (h + gap) * bottom - gap;
            if (!primary) dc.PushOpacity(.52);
            dc.DrawRoundedRectangle(_color, null, new Rect(x1, y1, x2 - x1, y2 - y1), 1.2, 1.2);
            if (!primary) dc.Pop();
        }
        switch (_key)
        {
            case "Columns":
                Tile(0,0,.333,1,true); Tile(.333,0,.666,1); Tile(.666,0,1,1); break;
            case "Rows":
                Tile(0,0,1,.333,true); Tile(0,.333,1,.666); Tile(0,.666,1,1); break;
            case "VerticalStack":
                Tile(0,0,.55,1,true); Tile(.55,0,1,.5); Tile(.55,.5,1,1); break;
            case "RightMainVerticalStack":
                Tile(0,0,.45,.5); Tile(0,.5,.45,1); Tile(.45,0,1,1,true); break;
            case "HorizontalStack":
                Tile(0,0,1,.55,true); Tile(0,.55,.5,1); Tile(.5,.55,1,1); break;
            case "UltrawideVerticalStack":
                Tile(0,0,.27,1); Tile(.27,0,.73,1,true); Tile(.73,0,1,.5); Tile(.73,.5,1,1); break;
            case "Grid":
                Tile(0,0,.5,.5,true); Tile(.5,0,1,.5); Tile(0,.5,.5,1); Tile(.5,.5,1,1); break;
            case "Scrolling":
                Tile(0,0,.19,1); Tile(.19,0,.58,1,true); Tile(.58,0,.85,1); Tile(.85,0,1,1); break;
            case "Monocle":
                Tile(0,0,1,1,true); break;
            case "Paused":
                Tile(.18,0,.45,1,true); Tile(.55,0,.82,1,true); break;
            case "Floating":
                Tile(0,0,.7,.7); Tile(.3,.3,1,1,true); break;
            case "Custom":
                Tile(0,0,.5,.33,true); Tile(0,.33,.5,1); Tile(.5,0,1,.67,true); Tile(.5,.67,1,1); break;
            default: // BSP
                Tile(0,0,.5,1,true); Tile(.5,0,1,.5); Tile(.5,.5,.75,1); Tile(.75,.5,1,1); break;
        }
    }
}
