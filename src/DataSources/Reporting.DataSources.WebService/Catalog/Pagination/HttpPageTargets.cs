using System.Globalization;

namespace Reporting.DataSources.WebService;

/// <summary>Builds every request from the original trusted route and immutable public arguments.</summary>
internal sealed class HttpPageTargets(Uri origin, string target, HttpPagination options)
{
    private readonly Uri _initial = new(origin, target);

    internal string First => options.Mode is HttpPagination.Strategy.Page or HttpPagination.Strategy.Offset
        ? Numeric(options.First)
        : target;

    internal string? Next(HttpPage page, int requests, int rows)
    {
        if (options.Mode is HttpPagination.Strategy.Page or HttpPagination.Strategy.Offset)
        {
            if (page.Count == 0 || (options.StopOnShortPage && page.Count < options.Size)) return null;
            return Numeric(options.Mode == HttpPagination.Strategy.Page ? (long)options.First + requests : rows);
        }
        if (page.Continuation is not { Length: > 0 } value) return null;
        if (value.Length > 8192 || value.Any(char.IsControl)) throw InvalidLink();
        return options.Mode == HttpPagination.Strategy.Cursor
            ? Append(options.Keys[0] + "=" + Uri.EscapeDataString(value))
            : Link(value);
    }

    private string Numeric(long position) => Append(string.Create(CultureInfo.InvariantCulture,
        $"{options.Keys[0]}={position}&{options.Keys[1]}={options.Size}"));

    private string Append(string query) => target + (target.Contains('?') ? "&" : "?") + query;

    private string Link(string value)
    {
        if (value.Contains('\\') || !Uri.TryCreate(_initial, value, out var link) ||
            link.Scheme != origin.Scheme || link.IdnHost != origin.IdnHost || link.Port != origin.Port ||
            link.UserInfo.Length != 0 || link.Fragment.Length != 0 || link.AbsolutePath != _initial.AbsolutePath)
        {
            throw InvalidLink();
        }

        var query = ParseQuery(link);
        foreach (var pair in ParseQuery(_initial))
        {
            if (!query.Remove(pair.Key, out var actual) || actual != pair.Value) throw InvalidLink();
        }
        if (query.Count == 0 || query.Keys.Any(key => !options.Keys.Contains(key))) throw InvalidLink();
        return Append(string.Join('&', options.Keys.Where(query.ContainsKey)
            .Select(key => key + "=" + Uri.EscapeDataString(query[key]))));
    }

    private static Dictionary<string, string> ParseQuery(Uri uri)
    {
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        if (uri.Query.Length == 0) return query;
        foreach (var pair in uri.Query[1..].Split('&'))
        {
            int equals = pair.IndexOf('=');
            if (equals <= 0 || !query.TryAdd(pair[..equals], System.Net.WebUtility.UrlDecode(pair[(equals + 1)..])))
            {
                throw InvalidLink();
            }
        }
        return query;
    }

    private static HttpSourceException InvalidLink() => new("Invalid HTTP continuation.");
}
