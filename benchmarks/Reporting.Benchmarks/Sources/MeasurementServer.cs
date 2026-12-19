using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Reporting.Benchmarks;

internal sealed class MeasurementServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    internal MeasurementServer() => _listener.Start();

    internal Uri Origin => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}");

    internal async Task ServeAsync(byte[] payload, string format)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var client = await _listener.AcceptTcpClientAsync(timeout.Token);
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 }) { }
        var header = $"HTTP/1.1 200 OK\r\nContent-Type: application/{format}\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(header), timeout.Token);
        await stream.WriteAsync(payload, timeout.Token);
    }

    public void Dispose() => _listener.Stop();
}
