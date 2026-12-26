using System.Net.Sockets;
using System.Text;
using KomorebiStatus.Komorebi;

namespace KomorebiStatus.Tests;

internal static partial class Tests
{
    private static async Task PauseTests()
    {
        Directory.CreateDirectory(".local");
        string path = Path.GetFullPath($".local/pause-{Environment.ProcessId}.sock");
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var client = new Connection(new Transport(path), () => 0);
        List<string> warnings = [];
        List<bool> observed = [];
        client.Warning += warnings.Add;
        client.Changed += state => observed.Add(state!.Paused);

        try
        {
            using var server = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            server.Bind(new UnixDomainSocketEndPoint(path));
            server.Listen(3);
            bool paused = false;
            for (int pass = 0; pass < 2; pass++)
            {
                var toggle = client.ExecuteAsync([new("TogglePause")], false, stop.Token);
                int connections = 0, toggles = 0;
                while (connections < 2)
                {
                    using (var stream = new NetworkStream(await server.AcceptAsync(stop.Token), ownsSocket:true))
                    {
                        connections++;
                        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen:true);
                        string[] commands = (await reader.ReadToEndAsync(stop.Token))
                            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
                        foreach (var command in commands)
                        {
                            bool pausedOnEntry = paused;
                            if (command == """{"type":"TogglePause"}""")
                            {
                                toggles++;
                                paused = !paused;
                            }
                            else if (command == """{"type":"State"}""")
                            {
                                string state = paused ? Fixture.Replace("\"is_paused\":false", "\"is_paused\":true") : Fixture;
                                await stream.WriteAsync(Encoding.UTF8.GetBytes(state), stop.Token);
                            }
                            else throw new Exception("Unexpected command during pause");
                            // v0.1.41 returns immediately after the first command read while paused.
                            if (pausedOnEntry) break;
                        }
                    }
                }
                await toggle;
                Check(warnings.Count == 0, $"no spurious notification on {(paused ? "pause" : "resume")}");
                Check(observed.Count == pass + 1 && observed[^1] == paused, "confirmed pause state without subscription");
                Check(toggles == 1 && connections == 2, "toggle executed exactly once");
            }
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
        await client.ExecuteAsync([new("TogglePause")], false, stop.Token);
        Check(warnings.Count == 1, "real connection failures are still reported");
    }
}
