namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private static int _count;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception($"FAIL: {name}");
        Console.WriteLine($"OK {++_count}  {name}");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Run(string[] args)
    {
        if (args.Contains("--live-pause"))
        {
            CheckLivePauseAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Contains("--live"))
        {
            CheckLiveAsync().GetAwaiter().GetResult();
            return;
        }
        if (args.Contains("--desktop") || args.Contains("--sides"))
        {
            DesktopTest(args.Contains("--sides"));
            return;
        }
        if (args.Contains("--probe"))
        {
            Task.Run(ProbeTest).GetAwaiter().GetResult();
            return;
        }
        PlacementTests();
        TaskbarRefreshTests();
        TaskbarTipTests();
        SidePlacementTests();
        StripPlanTests();
        StateTests();
        CommandTests();
        PauseTests().GetAwaiter().GetResult();
        ConnectionTests().GetAwaiter().GetResult();
        Console.WriteLine($"Passed {_count} checks");
    }
}
