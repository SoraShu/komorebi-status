using System.ComponentModel;
using System.Diagnostics;

namespace KomorebiStatus.Komorebi;

internal static class Launcher
{
    private static bool Running(string name)
    {
        using var current = Process.GetCurrentProcess();
        var matches = Process.GetProcessesByName(name);
        try
        {
            foreach (var process in matches)
            {
                try { if (process.SessionId == current.SessionId && !process.HasExited) return true; }
                catch (InvalidOperationException) { /* the process exited */ }
            }
            return false;
        }
        finally { foreach (var process in matches) process.Dispose(); }
    }

    public static void StartMissing(bool connected, bool hotkeys)
    {
        if (connected || Running("komorebi"))
        {
            if (hotkeys && !Running("whkd")) Start("whkd", "whkd.exe");
            return;
        }
        if (hotkeys) Start("komorebi", "komorebic.exe", "start", "--whkd");
        else Start("komorebi", "komorebic.exe", "start");
    }

    private static void Start(string product, string executable, params string[] arguments)
    {
        var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            product, "bin", executable);
        string? path = File.Exists(installed) ? installed :
            (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Where(Path.IsPathFullyQualified)
            .Select(dir => Path.Combine(dir, executable)).FirstOrDefault(File.Exists);
        if (path == null) throw new FileNotFoundException("未找到程序", executable);

        var info = new ProcessStartInfo(path)
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(path)!
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        using var process = Process.Start(info);
        if (process == null) throw new Win32Exception();
    }
}
