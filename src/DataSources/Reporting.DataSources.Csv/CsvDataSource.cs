using System.Globalization;
using System.Runtime.CompilerServices;
using Reporting.Data;

namespace Reporting.DataSources.Csv;

/// <summary>Forward-only reader. Values stay textual until the binding projects the selected types.</summary>
internal sealed class CsvDataSource(Func<CancellationToken, ValueTask<Stream>> open, DelimitedTextOptions options,
    string culture, int? limit, int? byteLimit, bool ownsStream) : IReportDataSource
{
    public string Name => "Csv";
    public IReportRecordSchema Schema { get; private set; } = new ReportRecordSchema([]);

    public async IAsyncEnumerable<IReportRecord> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var format = CultureInfo.GetCultureInfo(culture);
        var stream = await open(cancellationToken).ConfigureAwait(false);
        await using var owner = ownsStream ? stream : null;
        var parser = new CsvParser(options);
        string[]? names = null;
        Type?[] types = [];
        var count = 0;
        await foreach (var (line, cells) in parser.ReadAsync(stream, byteLimit, cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (names is null)
            {
                names = Headers(cells, line, options.HasHeader);
                types = new Type?[names.Length];
                Schema = new ReportRecordSchema(names.Select(name => new ReportField(name, typeof(string))));
                if (options.HasHeader) continue;
            }
            if (cells.Length != names.Length) throw new DelimitedTextException(line, "Inconsistent column count.");
            var values = new Dictionary<string, object?>(names.Length, StringComparer.OrdinalIgnoreCase);
            var changed = false;
            for (var index = 0; index < names.Length; index++)
            {
                values.Add(names[index], cells[index]);
                if (!limit.HasValue || cells[index] is not { } text || types[index] == typeof(string)) continue;
                var candidate = Infer(text, format);
                var next = types[index] is { } current ? TypeInference.WidenType(current, candidate) : candidate;
                changed |= next != types[index];
                types[index] = next;
            }
            if (changed)
            {
                Schema = new ReportRecordSchema(names.Select((name, i) => new ReportField(name, types[i] ?? typeof(string))));
            }
            yield return new DictionaryRecord(Schema, values);
            if (++count == limit) yield break;
        }
    }

    private static string[] Headers(string?[] cells, int line, bool header)
    {
        var names = new string[cells.Length];
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < cells.Length; index++)
        {
            var name = header ? cells[index]?.Trim() : $"Column{index + 1}";
            if (string.IsNullOrEmpty(name)) throw new DelimitedTextException(line, "Missing column name.");
            if (!seen.Add(name)) throw new DelimitedTextException(line, "Duplicate column name.");
            names[index] = name;
        }
        return names;
    }

    private static Type Infer(string text, CultureInfo format)
    {
        if (text.Length > 1 && text[0] is '0' or '+' && text.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0)
            return typeof(string);
        if (bool.TryParse(text, out _)) return typeof(bool);
        if (long.TryParse(text, NumberStyles.Integer, format, out _)) return typeof(long);
        if (decimal.TryParse(text, NumberStyles.Float, format, out _)) return typeof(decimal);
        if (text.Length >= 8 && DateTime.TryParse(text, format, DateTimeStyles.RoundtripKind, out _)) return typeof(DateTime);
        return typeof(string);
    }
}
