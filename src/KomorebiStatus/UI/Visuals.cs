using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace KomorebiStatus.UI;

internal sealed class Palette(bool dark)
{
    public bool Dark { get; } = dark;
    public Brush Text { get; } = SystemParameters.HighContrast ? SystemColors.WindowTextBrush :
        Ink(dark ? "#F5F7FB" : "#162332");
    public Brush Muted { get; } = SystemParameters.HighContrast ? SystemColors.WindowTextBrush :
        Ink(dark ? "#C0C9D4" : "#485768");
    public Brush Hint { get; } = Ink(dark ? "#9BAAB9" : "#657485");
    public Brush Accent { get; } = SystemParameters.HighContrast ? SystemColors.HighlightBrush :
        Ink(dark ? "#80D3FF" : "#0065AC");
    public Brush OnAccent { get; } = SystemParameters.HighContrast ? SystemColors.HighlightTextBrush :
        Ink(dark ? "#002B42" : "#FFFFFF");
    public Brush Tint { get; } = Ink(dark ? "#293E50" : "#DFEFFC");
    public Brush Surface { get; } = SystemParameters.HighContrast ? SystemColors.WindowBrush :
        Ink(dark ? "#24272B" : "#F9FAFC");
    public Brush Card { get; } = Ink(dark ? "#303439" : "#FFFFFF");
    public Brush Rule { get; } = Ink(dark ? "#33FFFFFF" : "#260F2842");
    public Brush Warning { get; } = Ink(dark ? "#FFCB7D" : "#8B5200");
    public Brush Success { get; } = Ink(dark ? "#5BDABA" : "#00856D");

    public static SolidColorBrush Ink(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

internal static class Visuals
{
    private static readonly FontFamily TextFont = new("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
    private static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private static readonly ResourceDictionary Styles = new()
    {
        Source = new Uri("/KomorebiStatus;component/UI/Controls.xaml", UriKind.Relative)
    };
    public static Style TaskbarTipStyle => (Style)Styles["TaskbarTip"];
    public static TextBlock Label(string value, Brush color, double size = 13, bool strong = false,
        double width = double.NaN)
    {
        var block = new TextBlock
        {
            Text = value.Replace('\r',' ').Replace('\n',' '), Foreground = color, FontSize = size,
            FontFamily = TextFont, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap, Width = width
        };
        TextOptions.SetTextFormattingMode(block, TextFormattingMode.Display);
        return block;
    }

    public static TextBlock Symbol(string glyph, Brush brush, double size = 15)
    {
        var text = Label(glyph, brush, size);
        text.FontFamily = IconFont;
        text.TextAlignment = TextAlignment.Center;
        return text;
    }

    public static T Space<T>(this T element, double left, double top = 0, double right = 0, double bottom = 0)
        where T : FrameworkElement
    {
        element.Margin = new(left, top, right, bottom);
        return element;
    }

    public static StackPanel Row(params UIElement[] items)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in items) panel.Children.Add(item);
        return panel;
    }

    public static StackPanel Column(params UIElement[] items)
    {
        var panel = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in items) panel.Children.Add(item);
        return panel;
    }

    public static Button Button(UIElement content, string name, Action action, double width = double.NaN,
        double height = 32, Brush? background = null, string? tip = null)
        => Button(content, name, _ => action(), width, height, background, tip);

    public static Button Button(UIElement content, string name, Action<Button> action, double width = double.NaN,
        double height = 32, Brush? background = null, string? tip = null)
    {
        var button = new Button
        {
            Style = (Style)Styles["FlatButton"], Content = content, Focusable = false,
            Width = width, Height = height, Padding = new(0), ToolTip = tip,
            Background = background ?? Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(button, name);
        if (tip != null) AutomationProperties.SetHelpText(button, tip);
        button.Click += (_, _) => action(button);
        return button;
    }

    public static Border Dot(Brush brush, double size = 4) => new()
    {
        Background = brush, Width = size, Height = size, CornerRadius = new(size / 2),
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
    };

    public static Border Separator(Palette palette, bool vertical) => new()
    {
        Background = palette.Rule, Height = vertical ? 1 : 18, Width = vertical ? 18 : 1,
        Margin = vertical ? new(0, 6, 0, 6) : new(6, 0, 6, 0),
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
    };
}
