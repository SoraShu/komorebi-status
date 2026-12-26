using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KomorebiStatus.Komorebi;
using KomorebiStatus.Shell;

namespace KomorebiStatus.UI;

internal static class WindowIcons
{
    private static readonly Dictionary<(long, string), (ImageSource? Icon, long Expiry)> Cache = new();

    public static FrameworkElement View(ClientWindow? window, Brush color, double size)
    {
        var placeholder = Placeholder(window, color, size);
        if (window is not { Hwnd: not 0 }) return placeholder;
        var box = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        void Use(ImageSource? source)
        {
            box.Children.Clear();
            if (source == null) box.Children.Add(placeholder);
            else
            {
                var image = new Image { Source = source, Width = size, Height = size };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                box.Children.Add(image);
            }
        }
        var key = (window.Hwnd, window.App);
        if (Cache.TryGetValue(key, out var entry) && entry.Expiry > Environment.TickCount64)
            Use(entry.Icon);
        else
        {
            Use(null);
            box.Loaded += async (_, _) =>
            {
                var source = await Task.Run(() => Load((nint)window.Hwnd));
                if (Cache.Count >= 100) Cache.Clear();
                Cache[key] = (source, Environment.TickCount64 + (source == null ? 10_000 : 120_000));
                Use(source);
            };
        }
        return box;
    }

    private static FrameworkElement Placeholder(ClientWindow? window, Brush color, double size)
    {
        if (window?.App == "文件资源管理器")
            return Visuals.Symbol("\uE8B7", Palette.Ink("#C08A0B"), size);
        if (string.IsNullOrEmpty(window?.App))
            return Visuals.Symbol("\uE8A7", color, size - 1);
        string text = window.App switch
        {
            "Code" => "<>",
            "终端" => ">_",
            _ => System.Globalization.StringInfo.GetNextTextElement(window.App).ToUpperInvariant()
        };
        var label = Visuals.Label(text, Brushes.White, size * .54, true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border
        {
            Child = label, Width = size, Height = size, CornerRadius = new(3),
            Background = Palette.Ink(window.App == "Code" ? "#0076B8" : "#36516C"),
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private static ImageSource? Load(nint window)
    {
        try
        {
            if (!Native.IsWindow(window)) return null;
            // WM_GETICON returns a borrowed icon. Copy its pixels without destroying the handle.
            foreach (var kind in new[] { 2, 0, 1 })
            {
                Native.SendMessageTimeout(window, 0x007F, kind, 0, 0x0002, 60, out var icon);
                if (icon != 0) return Copy(icon);
            }
            nint fallback = Native.GetClassLongPtr(window, -34);
            if (fallback == 0) fallback = Native.GetClassLongPtr(window, -14);
            return fallback != 0 ? Copy(fallback) : null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or
            System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException or
            NotSupportedException)
        {
            return null;
        }
    }

    private static BitmapSource Copy(nint icon)
    {
        var source = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        source.Freeze();
        return source;
    }
}
