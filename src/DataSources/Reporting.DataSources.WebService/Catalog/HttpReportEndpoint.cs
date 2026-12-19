using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using Reporting.DataSources.Xml;

namespace Reporting.DataSources.WebService;

/// <summary>A reusable, host-owned HTTP connection pool pinned to an approved server address.</summary>
public sealed class HttpReportEndpoint : IDisposable
{
    private readonly HttpClient _client;
    private readonly int _maxBytes;
    private readonly TimeSpan _timeout;
    private readonly Func<CancellationToken, ValueTask<AuthenticationHeaderValue?>>? _authentication;

    /// <summary>Uses the origin for TLS and Host, and connects only to the approved IP. Plain HTTP requires
    /// an explicit development opt-in and a loopback origin and address.</summary>
    public HttpReportEndpoint(Uri origin, IPAddress address, bool allowLoopbackHttp = false,
        int maxBytes = 16 * 1024 * 1024, TimeSpan? timeout = null,
        Func<CancellationToken, ValueTask<AuthenticationHeaderValue?>>? authentication = null)
    {
        ArgumentNullException.ThrowIfNull(origin);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        if (!origin.IsAbsoluteUri || origin.UserInfo.Length != 0 || origin.PathAndQuery != "/" || origin.Fragment.Length != 0
            || (origin.Scheme != "https" && !(allowLoopbackHttp && origin.Scheme == "http"
                && origin.IsLoopback && IPAddress.IsLoopback(address))))
        {
            throw new ArgumentException("A trusted HTTPS origin is required.", nameof(origin));
        }
        _timeout = timeout ?? TimeSpan.FromSeconds(30);
        if (_timeout <= TimeSpan.Zero || _timeout > TimeSpan.FromDays(1))
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }
        _maxBytes = maxBytes;
        _authentication = authentication;
        var destination = new IPEndPoint(address, origin.Port);
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectCallback = async (context, token) =>
            {
                if (!context.DnsEndPoint.Host.Equals(origin.IdnHost, StringComparison.OrdinalIgnoreCase)
                    || context.DnsEndPoint.Port != destination.Port)
                {
                    throw new HttpRequestException("Unexpected destination.");
                }
                var socket = new Socket(destination.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(destination, token).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
        _client = new HttpClient(handler) { BaseAddress = origin, Timeout = Timeout.InfiniteTimeSpan };
    }

    internal ValueTask<IReportDataSource> ReadAsync(string target, Dictionary<string, string> headers,
        WebServiceResponseFormat format, SourceRequest request, CancellationToken token)
        => SendAsync<IReportDataSource>(target, headers, format, request.ByteLimit, async (input, limit, ct) =>
        {
            if (format != WebServiceResponseFormat.Xml)
            {
                return await JsonTable.ReadAsync(input, request.Collection, limit, request.RowLimit, ct).ConfigureAwait(false);
            }

            using var buffer = await SourceBuffer.ReadAsync(input, limit,
                () => new HttpSourceException("HTTP response size limit exceeded."), ct).ConfigureAwait(false);
            var payload = buffer.GetBuffer();
            var length = (int)buffer.Length;
            var resource = XmlResource.Create("response", "XML", _ => true,
                _ => ValueTask.FromResult<Stream>(new MemoryStream(payload, 0, length, writable: false)), maxCharacters: limit);
            return await resource.Open(request, ct).ConfigureAwait(false);
        }, token);

    internal Uri Origin => _client.BaseAddress!;

    internal async ValueTask<T> SendAsync<T>(string target, Dictionary<string, string> headers,
        WebServiceResponseFormat format, int? byteLimit, Func<Stream, int, CancellationToken, ValueTask<T>> parse,
        CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(_timeout);
        var ct = deadline.Token;
        ct.ThrowIfCancellationRequested();
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, target);
            var xml = format == WebServiceResponseFormat.Xml;
            var suffix = xml ? "xml" : "json";
            message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/" + suffix));
            foreach (var pair in headers) message.Headers.Add(pair.Key, pair.Value);
            if (_authentication is not null)
            {
                message.Headers.Authorization = await _authentication(ct).AsTask().WaitAsync(ct).ConfigureAwait(false)
                    ?? throw new HttpSourceException("HTTP authentication failed.");
            }
            using var response = await _client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new HttpSourceException("HTTP authentication failed.");
            }
            if ((int)response.StatusCode is >= 300 and < 400)
            {
                throw new HttpSourceException("HTTP redirects are not allowed.");
            }
            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw new HttpSourceException("The HTTP service could not complete the request.");
            }
            var content = response.Content;
            var media = content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (content.Headers.ContentEncoding.Count != 0 || media is null ||
                (media != "application/" + suffix && !(xml && media == "text/xml") && !media.EndsWith("+" + suffix, StringComparison.Ordinal)))
            {
                throw new HttpSourceException("Unexpected HTTP response format.");
            }
            var limit = Math.Min(byteLimit ?? _maxBytes, _maxBytes);
            if (content.Headers.ContentLength > limit) throw new HttpSourceException("HTTP response size limit exceeded.");
            await using var input = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            return await parse(input, limit, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            token.ThrowIfCancellationRequested();
            throw new HttpSourceException("The data request timed out.");
        }
        catch (HttpSourceException) { throw; }
        catch (Exception)
        {
            token.ThrowIfCancellationRequested();
            throw new HttpSourceException("Check the HTTP service, arguments and response format.");
        }
    }

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();
}
