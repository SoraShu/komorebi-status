using System.Runtime.InteropServices;

namespace KomorebiStatus.Shell;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MonitorInfo
    {
        public int Size;
        public Rect Screen;
        public Rect Work;
        public int Flags;
    }

    public const int Child = 0x40000000;
    public const int ClipSiblings = 0x04000000;
    public const int ExNoActivate = 0x08000000;
    public const int ExToolWindow = 0x80;
    public const int MouseActivate = 0x0021;
    public const int NoActivate = 3;
    public const uint SwpNoActivate = 0x10;
    public const uint SwpShow = 0x40;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint FindWindowEx(nint parent, nint after, string? className, string? title);
    [DllImport("user32.dll")]
    public static extern bool IsWindow(nint window);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")]
    public static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")]
    public static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")]
    public static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")]
    public static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint SendMessageTimeout(nint window, uint message, nint wParam, nint lParam,
        uint flags, uint milliseconds, out nint result);
    [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
    public static extern nint GetClassLongPtr(nint window, int index);

    public static MonitorInfo? ReadMonitor(nint monitor)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(monitor, ref info) ? info : null;
    }
}
