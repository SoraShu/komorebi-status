using System.Net.Sockets;
using System.Text;

namespace KomorebiStatus.Komorebi;

/// <summary>komorebi reads one JSON command per line and replies until EOF.</summary>
internal sealed class Transport(string socketPath)
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "komorebi", "komorebi.sock");

    public async Task<string> ExchangeAsync(IEnumerable<Message> messages, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        var token = timeout.Token;
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), token).ConfigureAwait(false);
        using var stream = new NetworkStream(socket, ownsSocket: false);
        var data = Encoding.UTF8.GetBytes(string.Join('\n', messages.Select(m => m.Encode())) + "\n");
        await stream.WriteAsync(data, token).ConfigureAwait(false);
        socket.Shutdown(SocketShutdown.Send);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync(token).ConfigureAwait(false);
    }

    public Task<string> QueryAsync(CancellationToken token) => ExchangeAsync([new("State")], token);
}
