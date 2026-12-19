using System.Text.RegularExpressions;

namespace Reporting.DataSources.WebService;

/// <summary>Host-owned pagination contract and hard limits for a single JSON enumeration.</summary>
public sealed record HttpPagination
{
    internal enum Strategy { Page, Offset, Cursor, Link }

    private HttpPagination(Strategy mode, string[] keys, int size, string path = "", int first = 0)
    {
        Mode = mode;
        Keys = keys.ToArray();
        Size = size;
        Path = path;
        First = first;
    }

    internal Strategy Mode { get; }
    internal string[] Keys { get; }
    internal int Size { get; }
    internal string Path { get; }
    internal int First { get; }

    /// <summary>Maximum number of GET requests, including the first and any terminating empty response.</summary>
    public int MaxPages { get; init; } = 1_000;

    /// <summary>Maximum number of records per execution.</summary>
    public int MaxRows { get; init; } = 1_000_000;

    /// <summary>Maximum cumulative decoded response bytes per execution.</summary>
    public int MaxBytes { get; init; } = 128 * 1024 * 1024;

    /// <summary>Stop on a short numeric page only if the server guarantees that it is final.</summary>
    public bool StopOnShortPage { get; init; }

    /// <summary>Request numbered pages starting at zero or one.</summary>
    public static HttpPagination ByPage(int size, string page = "page", string pageSize = "pageSize", int first = 1)
        => new(Strategy.Page, [page, pageSize], size, first: first);

    /// <summary>Advance by the number of records actually received.</summary>
    public static HttpPagination ByOffset(int size, string offset = "offset", string limit = "limit")
        => new(Strategy.Offset, [offset, limit], size);

    /// <summary>Read an opaque string cursor from a dotted JSON path. Omit it on the first GET.</summary>
    public static HttpPagination ByCursor(string path, string cursor = "cursor")
        => new(Strategy.Cursor, [cursor], 0, path);

    /// <summary>Accept same-route links with only the listed pagination query keys and unchanged filters.</summary>
    public static HttpPagination ByNextLink(string path, params string[] allowedKeys)
        => new(Strategy.Link, allowedKeys, 0, path);

    internal void Validate(HttpSourceArgument[] arguments)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxPages);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxRows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxBytes);
        if (Mode is Strategy.Page or Strategy.Offset)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Size);
            if (First is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(First));
        }
        else if (string.IsNullOrWhiteSpace(Path) || Path.Split('.').Any(string.IsNullOrWhiteSpace) || StopOnShortPage)
        {
            throw new ArgumentException("Invalid continuation configuration.");
        }

        var names = arguments.Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (Keys.Length == 0 || Keys.Any(key => !Regex.IsMatch(key, @"\A[A-Za-z_$][A-Za-z0-9_$-]{0,63}\z") || !names.Add(key)))
        {
            throw new ArgumentException("Invalid or conflicting pagination query key.");
        }
    }
}
