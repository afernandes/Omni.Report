using System.Globalization;
using System.Text.RegularExpressions;

namespace Reporting.DataSources.WebService;

/// <summary>Describes one authorized GET operation relative to a host-controlled endpoint.</summary>
public static partial class HttpResource
{
    /// <summary>Creates a catalog resource. Route parameters occupy whole segments, e.g. orders/{Store}.</summary>
    public static CatalogSource Create(string id, string title, Func<SourceOperation, bool> authorize,
        HttpReportEndpoint endpoint, string route, WebServiceResponseFormat format,
        string collection = "", params HttpSourceArgument[] arguments)
    {
        return CreateCore(id, title, authorize, endpoint, route, format, collection, null, arguments);
    }

    /// <summary>Creates a paged JSON array resource. The host owns continuation and access rules.</summary>
    public static CatalogSource CreatePaged(string id, string title, Func<SourceOperation, bool> authorize,
        HttpReportEndpoint endpoint, string route, string collection, HttpPagination pagination,
        params HttpSourceArgument[] arguments)
    {
        ArgumentNullException.ThrowIfNull(pagination);
        pagination.Validate(arguments);
        return CreateCore(id, title, authorize, endpoint, route, WebServiceResponseFormat.Json,
            collection, pagination, arguments);
    }

    private static CatalogSource CreateCore(string id, string title, Func<SourceOperation, bool> authorize,
        HttpReportEndpoint endpoint, string route, WebServiceResponseFormat format,
        string collection, HttpPagination? pagination, HttpSourceArgument[] arguments)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(route);
        var provider = format switch
        {
            WebServiceResponseFormat.Json => "http-json",
            WebServiceResponseFormat.Xml => "http-xml",
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        var contract = arguments.ToArray();
        var segments = route.Split('/');
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var argument in contract)
        {
            if (!NamePattern().IsMatch(argument.Name) || !names.Add(argument.Name) || !Enum.IsDefined(argument.Location)
                || !SupportedTypes.Contains(argument.Type))
            {
                throw new ArgumentException("Invalid or duplicate HTTP argument.", nameof(arguments));
            }
            if (argument.Location == HttpArgumentLocation.Route && !segments.Contains("{" + argument.Name + "}"))
            {
                throw new ArgumentException("Missing route placeholder.", nameof(route));
            }
            if (argument.Location == HttpArgumentLocation.Header &&
                !argument.Name.StartsWith("X-Report-", StringComparison.OrdinalIgnoreCase) &&
                !argument.Name.Equals("Accept-Language", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Only public report headers are allowed.", nameof(arguments));
            }
        }
        foreach (var part in segments)
        {
            if (contract.Any(a => a.Location == HttpArgumentLocation.Route && part == "{" + a.Name + "}")) continue;
            if (part is "" or "." or ".." || part.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')))
            {
                throw new ArgumentException("Invalid route segment.", nameof(route));
            }
        }
        return new(provider, id, title, authorize, (request, token) =>
        {
            if (request.Operation is not (SourceOperation.Sample or SourceOperation.Execute) || !authorize(request.Operation))
            {
                throw new InvalidOperationException("Resource access denied.");
            }
            var path = segments.ToArray();
            var query = new List<string>();
            var headers = new Dictionary<string, string>();
            foreach (var argument in contract)
            {
                if (!request.Arguments.TryGetValue(argument.Name, out var value) || value is null)
                {
                    throw new InvalidOperationException("Missing HTTP argument.");
                }
                var text = Format(value);
                if (text.Length is 0 or > 2048 || text.Any(char.IsControl))
                {
                    throw new InvalidOperationException("Invalid HTTP argument.");
                }
                switch (argument.Location)
                {
                    case HttpArgumentLocation.Route:
                        if (text is "." or ".." || text.IndexOfAny(['/', '\\', '%']) >= 0)
                        {
                            throw new InvalidOperationException("Invalid route value.");
                        }
                        for (var i = 0; i < path.Length; i++)
                            if (path[i] == "{" + argument.Name + "}") path[i] = Uri.EscapeDataString(text);
                        break;
                    case HttpArgumentLocation.Query:
                        query.Add(argument.Name + "=" + Uri.EscapeDataString(text));
                        break;
                    case HttpArgumentLocation.Header:
                        if (text.Any(c => !char.IsAscii(c))) throw new InvalidOperationException("Invalid header value.");
                        headers.Add(argument.Name, text);
                        break;
                }
            }
            var target = string.Join('/', path) + (query.Count == 0 ? "" : "?" + string.Join('&', query));
            if (pagination is null) return endpoint.ReadAsync(target, headers, format, request, token);
            if (request.Collection != collection) throw new HttpSourceException("Unexpected paged collection.");
            return new HttpPageReader(endpoint, target, headers, request, pagination, authorize).OpenAsync(token);
        })
        {
            SampleFormat = format == WebServiceResponseFormat.Xml ? SourceSampleFormat.Xml : SourceSampleFormat.Json,
            UsesHttpGet = true,
            DefaultCollection = collection,
            Arguments = contract.Select(a => new ReportField(a.Name, a.Type)).ToArray(),
            HttpArguments = Array.AsReadOnly(contract)
        };
    }

    private static readonly Type[] SupportedTypes = [typeof(string), typeof(bool), typeof(int), typeof(long),
        typeof(decimal), typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly)];

    private static string Format(object value) => value switch
    {
        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset timestamp => timestamp.ToString("O", CultureInfo.InvariantCulture),
        DateOnly day => day.ToString("O", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_-]{0,63}\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
