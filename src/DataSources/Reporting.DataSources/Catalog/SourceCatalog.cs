using System.Globalization;
using Reporting.Data;

namespace Reporting.DataSources;

/// <summary>Scoped catalog. Only resources explicitly registered by the host can be opened.</summary>
public sealed class SourceCatalog
{
    private readonly int _sampleRows = 50;
    private readonly int _sampleBytes = 5 * 1024 * 1024;
    private readonly Dictionary<(string, string), CatalogSource> _entries = [];

    /// <summary>Creates a catalog and rejects ambiguous resource identifiers.</summary>
    public SourceCatalog(IEnumerable<CatalogSource> sources)
    {
        foreach (var entry in sources)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Provider);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);
            _entries.Add((entry.Provider, entry.Id), entry);
        }
    }

    /// <summary>Optional reader for local XML samples.</summary>
    public IXmlSampleReader? XmlReader { get; init; }

    /// <summary>Optional reader for browser-provided delimited samples.</summary>
    public IDelimitedTextReader? DelimitedReader { get; init; }

    /// <summary>Show manual schema and SQL configuration alongside the host catalog.</summary>
    public bool AllowManualSources { get; init; } = true;

    /// <summary>Upper bound for discovery and grid reads.</summary>
    public int SampleRows
    {
        get => _sampleRows;
        init => _sampleRows = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Maximum decoded sample input per resource.</summary>
    public int SampleBytes
    {
        get => _sampleBytes;
        init => _sampleBytes = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Deadline for discovery and sample reads.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Resources visible for authoring in the current host context.</summary>
    public IEnumerable<CatalogSource> Available => _entries.Values
        .Where(entry => entry.Authorize(SourceOperation.List) && entry.Authorize(SourceOperation.Configure));

    /// <summary>Checks the requested operation without opening the resource.</summary>
    public CatalogSource Require(SourceBinding binding, SourceOperation operation)
    {
        if (binding.Version != 1 || !_entries.TryGetValue((binding.Provider, binding.Resource), out var entry)
            || !entry.Authorize(operation))
        {
            throw new InvalidOperationException("The report data resource is unavailable or access was denied.");
        }
        return entry;
    }

    /// <summary>Inspects metadata or requests a bounded sample. Preview never grants execution rights.</summary>
    public async Task<SourceSnapshot> DiscoverAsync(SourceBinding binding, IReadOnlyDictionary<string, object?> parameters,
        bool sample = false, CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string>? testArguments = null)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timer.CancelAfter(Timeout);
        var token = timer.Token;
        token.ThrowIfCancellationRequested();
        Require(binding, SourceOperation.Configure);
        var entry = Require(binding, SourceOperation.Inspect);
        if (!sample && entry.Inspect is not null)
        {
            var schema = await entry.Inspect(Request(entry, binding, parameters, SourceOperation.Inspect, SampleRows), token);
            token.ThrowIfCancellationRequested();
            return schema with { Rows = [] };
        }
        Require(binding, SourceOperation.Sample);
        var source = await entry.Open(Request(entry, binding, parameters, SourceOperation.Sample, SampleRows, testArguments), token);
        var rows = new List<IReportRecord>();
        await foreach (var row in source.ReadAsync(token).WithCancellation(token))
        {
            token.ThrowIfCancellationRequested();
            rows.Add(row);
            if (rows.Count >= SampleRows) break;
        }
        token.ThrowIfCancellationRequested();
        return new(source.Schema.Fields, rows, source is ICollectionSource nested ? nested.Collections : []);
    }

    internal SourceRequest Request(CatalogSource entry, SourceBinding binding, IReadOnlyDictionary<string, object?> values,
        SourceOperation operation, int? limit, IReadOnlyDictionary<string, string>? testArguments = null)
    {
        var mapped = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var argument in entry.Arguments)
        {
            if (operation == SourceOperation.Sample && testArguments is not null
                && testArguments.TryGetValue(argument.Name, out var text) && !string.IsNullOrEmpty(text))
            {
                mapped.Add(argument.Name, ConvertValue(text, argument.Type, argument.Name));
                continue;
            }
            if (!binding.Arguments.TryGetValue(argument.Name, out var name) || !values.TryGetValue(name, out var value))
                throw new InvalidOperationException($"Missing report parameter for '{argument.Name}'.");
            mapped.Add(argument.Name, ConvertValue(value, argument.Type, argument.Name));
        }
        return new(binding.Collection, mapped, operation, limit, limit.HasValue ? SampleBytes : null,
            binding.Culture, binding.DelimitedText);
    }

    /// <summary>Validates and projects a sample cell with the same conversion used by runtime records.</summary>
    public static object? ConvertValue(object? value, Type? type, string field, string culture = "")
    {
        if (value is null or DBNull || type is null || type.IsInstanceOfType(value)) return value is DBNull ? null : value;
        try
        {
            var format = CultureInfo.GetCultureInfo(culture);
            var target = Nullable.GetUnderlyingType(type) ?? type;
            if (target == typeof(DateOnly)) return DateOnly.Parse(value.ToString()!, format);
            if (target == typeof(DateTimeOffset)) return DateTimeOffset.Parse(value.ToString()!, format);
            if (target == typeof(int) || target == typeof(long))
            {
                if (value is decimal number && decimal.Truncate(number) != number
                    || value is double real && Math.Truncate(real) != real
                    || value is float single && MathF.Truncate(single) != single)
                {
                    throw new InvalidCastException();
                }
            }
            if (target == typeof(decimal) && value is string text)
            {
                return decimal.Parse(text, NumberStyles.Float, format);
            }
            return Convert.ChangeType(value, target, format);
        }
        catch (Exception error) when (error is FormatException or InvalidCastException or OverflowException or CultureNotFoundException)
        {
            throw new InvalidOperationException($"Incompatible value for '{field}'.");
        }
    }
}
