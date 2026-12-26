using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace KomorebiStatus.Komorebi;

/// <summary>The reader runs off the UI thread. A named pipe gives immediate updates and
/// EOF on daemon exit without creating a subscriber file in the user's profile.</summary>
internal sealed class Connection(Transport transport, Func<long> foreground)
{
    private readonly SemaphoreSlim _send = new(1);
    private readonly string _name = $"komorebi-status-{Environment.ProcessId}-{Guid.NewGuid():N}";
    private volatile bool _subscribed;

    public event Action<Desktop?>? Changed;
    public event Action<string>? Warning;
    public bool Subscribed => _subscribed;

    private static bool Recoverable(Exception ex) =>
        ex is SocketException or IOException or UnauthorizedAccessException or OperationCanceledException
            or JsonException or InvalidDataException or ArgumentException or PlatformNotSupportedException;

    public async Task RunAsync(CancellationToken stop)
    {
        var nextSubscription = 0L;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    var snapshot = StateReader.Read(await transport.QueryAsync(stop), foreground());
                    Changed?.Invoke(snapshot);
                    if (!snapshot.Paused && Environment.TickCount64 >= nextSubscription)
                    {
                        try
                        {
                            await SubscribeAsync(stop);
                            nextSubscription = 0;
                            continue;
                        }
                        catch (Exception ex) when (Recoverable(ex) && !stop.IsCancellationRequested)
                        {
                            // Keep controls usable even if pipe creation is not permitted.
                            nextSubscription = Environment.TickCount64 + 15_000;
                        }
                    }
                    await Task.Delay(800, stop);
                }
                catch (Exception ex) when (Recoverable(ex) && !stop.IsCancellationRequested)
                {
                    Changed?.Invoke(null);
                    nextSubscription = 0;
                    await Task.Delay(1500, stop);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex) when (Recoverable(ex) && stop.IsCancellationRequested) { }
    }

    private async Task SubscribeAsync(CancellationToken stop)
    {
        using var pipe = new NamedPipeServerStream(_name, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var connect = CancellationTokenSource.CreateLinkedTokenSource(stop);
        connect.CancelAfter(TimeSpan.FromSeconds(3));
        var waiting = pipe.WaitForConnectionAsync(connect.Token);
        try
        {
            var registration = transport.ExchangeAsync([new("AddSubscriberPipe", _name)], connect.Token);
            // Registration itself pushes the full state. Drain that first message while
            // the command is pending, since the state can exceed the pipe's buffer.
            await waiting;
            using var reader = new StreamReader(pipe, Encoding.UTF8, false, 32 * 1024, leaveOpen: true);
            var first = reader.ReadLineAsync(connect.Token).AsTask();
            await Task.WhenAll((Task)registration, first);
            if (first.Result is not { } initial) throw new EndOfStreamException();
            _subscribed = true;
            Changed?.Invoke(StateReader.Read(initial, foreground()));
            while (await reader.ReadLineAsync(stop) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try { Changed?.Invoke(StateReader.Read(line, foreground())); }
                catch (JsonException) { /* Skip malformed notifications, keep the stream alive. */ }
            }
        }
        finally
        {
            _subscribed = false;
            if (pipe.IsConnected)
            {
                using var cleanup = new CancellationTokenSource(450);
                try { await transport.ExchangeAsync([new("RemoveSubscriberPipe", _name)], cleanup.Token); }
                catch (Exception ex) when (Recoverable(ex)) { }
            }
        }
    }

    public async Task ExecuteAsync(IReadOnlyList<Message> commands, bool keepPointer, CancellationToken stop)
    {
        if (commands.Count == 0 || stop.IsCancellationRequested) return;
        await _send.WaitAsync(stop);
        try
        {
            string json;
            if (commands is [{ Type: "TogglePause" }])
            {
                // A paused komorebi returns after the first command, even on resume.
                // Acknowledge on a fresh connection. Never retry the toggle itself.
                await transport.ExchangeAsync(commands, stop);
                json = await transport.QueryAsync(stop);
            }
            else
            {
                var batch = new List<Message>();
                if (keepPointer) batch.Add(new("MouseFollowsFocus", false));
                batch.AddRange(commands);
                if (keepPointer) batch.Add(new("MouseFollowsFocus", true));
                batch.Add(new("State"));
                json = await transport.ExchangeAsync(batch, stop);
            }
            if (json.Length == 0) throw new InvalidDataException();
            var state = StateReader.Read(json, foreground());
            if (!_subscribed) Changed?.Invoke(state);
        }
        catch (Exception ex) when (Recoverable(ex))
        {
            if (keepPointer)
            {
                // An invalidated stack index can abort a batch before the restore command.
                using var recovery = new CancellationTokenSource(650);
                try { await transport.ExchangeAsync([new("MouseFollowsFocus", true)], recovery.Token); }
                catch (Exception retry) when (Recoverable(retry)) { }
            }
            if (!stop.IsCancellationRequested)
                Warning?.Invoke("操作没有完成，请确认 komorebi 正在运行，或重新选择窗口。");
        }
        finally { _send.Release(); }
    }
}
