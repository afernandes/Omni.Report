using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Reporting.CodeFirst.Tests.Http;

internal sealed class LoopbackService : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    internal LoopbackService() => _listener.Start();

    internal Uri Origin => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}");
    internal bool Pending => _listener.Pending();

    internal ValueTask<TcpClient> AcceptAsync(CancellationToken cancellationToken)
        => _listener.AcceptTcpClientAsync(cancellationToken);

    internal async Task<string> RespondAsync(string status, string headers, byte[] body)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var client = await AcceptAsync(timeout.Token);
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        var request = new StringBuilder();
        while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 } line)
        {
            request.AppendLine(line);
        }
        var response = $"HTTP/1.1 {status}\r\n{headers}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(response), timeout.Token);
        await stream.WriteAsync(body, timeout.Token);
        return request.ToString();
    }

    public void Dispose() => _listener.Stop();
}
