using System.Globalization;
using System.IO.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Reporting.Layout.Tabular;

namespace Reporting.Output.Excel;

internal sealed class ExcelAnalysisWriter(AnalysisPackage workbook, ExcelExportOptions options, CancellationToken token)
    : IAnalysisSink, IDisposable
{
    private readonly WorksheetNames _names = new(options.MaxWorksheets);
    private readonly Sheets _sheets = new();
    private readonly Dictionary<object, List<IReadOnlyList<object?>>> _groups = [];
    private readonly object _missing = new();
    private AnalysisTable? _schema;
    private AnalysisStyles? _styles;
    private AnalysisSheet? _sheet;
    private long _count;
    private uint _sheetCount;

    internal static async Task WriteAsync(AnalysisSource source, Stream output, ExcelExportOptions options,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);
        token.ThrowIfCancellationRequested();
        if (!output.CanWrite) throw new ArgumentException("A writable stream is required.", nameof(output));
        // Commit only a closed, complete package. The destination may be a forward-only HTTP response.
        await using var file = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536,
            FileOptions.DeleteOnClose | FileOptions.Asynchronous | FileOptions.SequentialScan);
        using (var package = Package.Open(file, FileMode.Create, FileAccess.Write))
        {
            var workbook = new AnalysisPackage(package);
            using var writer = new ExcelAnalysisWriter(workbook, options, token);
            await source(writer, token).ConfigureAwait(false);
            writer.Finish();
            package.PackageProperties.Title = options.Title ?? writer._schema!.Name;
            package.PackageProperties.Creator = options.Author;
        }
        token.ThrowIfCancellationRequested();
        file.Position = 0;
        await file.CopyToAsync(output, 65536, token).ConfigureAwait(false);
    }

    public void Start(AnalysisTable schema)
    {
        token.ThrowIfCancellationRequested();
        if (_schema is not null) throw new InvalidOperationException("Duplicate analysis schema.");
        int width = schema.Headers.Count;
        if (width is < 1 or > 16384 || schema.Formats.Count != width ||
            schema.GroupColumn is int key && (key < 0 || key >= width))
        {
            throw new ArgumentException("Invalid analysis table dimensions or grouping key.", nameof(schema));
        }
        _schema = schema;
        _styles = new AnalysisStyles(schema);
        if (schema.GroupColumn is null) Open(options.SheetName ?? schema.Name);
    }

    public void WriteRow(IReadOnlyList<object?> row)
    {
        token.ThrowIfCancellationRequested();
        if (_schema is null) throw new InvalidOperationException("Missing analysis schema.");
        if (row.Count != _schema.Headers.Count) throw new ArgumentException("Inconsistent analysis row width.", nameof(row));
        if (_schema.GroupColumn is int key)
        {
            var value = row[key] ?? _missing;
            if (!_groups.TryGetValue(value, out var rows))
            {
                if (_groups.Count >= options.MaxWorksheets)
                {
                    throw new InvalidOperationException($"Worksheet limit ({options.MaxWorksheets}) exceeded.");
                }
                _groups.Add(value, rows = []);
            }
            if (rows.Count >= 1048575) throw new InvalidOperationException("Too many rows for an Excel worksheet.");
            rows.Add(row);
        }
        else
        {
            Emit(row);
        }
    }

    private void Emit(IReadOnlyList<object?> row)
    {
        _sheet!.Write(row, token);
        if (++_count == 1 || _count % 4096 == 0)
        {
            options.OnAnalysisProgress?.Invoke(_count);
            token.ThrowIfCancellationRequested();
        }
    }

    private void Open(string name)
    {
        var title = _names.Claim(name);
        var part = workbook.OpenSheet(++_sheetCount, out string id);
        _sheets.Append(new Sheet { Id = id, Name = title, SheetId = _sheetCount });
        _sheet = new AnalysisSheet(part, _schema!, _styles!, options);
    }

    private void Close()
    {
        _sheet!.Finish();
        _sheet.Dispose();
        _sheet = null;
    }

    private void Finish()
    {
        token.ThrowIfCancellationRequested();
        if (_schema is null) throw new InvalidOperationException("Missing analysis schema.");
        if (_schema.GroupColumn is int key && _groups.Count > 0)
        {
            var culture = CultureInfo.GetCultureInfo(_schema.CultureName);
            foreach (var rows in _groups.Values)
            {
                token.ThrowIfCancellationRequested();
                var name = Convert.ToString(rows[0][key], culture);
                Open(string.IsNullOrWhiteSpace(name) ? "Blank" : name);
                foreach (var row in rows) Emit(row);
                Close();
            }
        }
        else
        {
            if (_sheet is null) Open(options.SheetName ?? _schema.Name);
            Close();
        }
        workbook.Save(new Workbook(_sheets), _styles!.Build());
        if (_count != 1 && (_count == 0 || _count % 4096 != 0)) options.OnAnalysisProgress?.Invoke(_count);
        token.ThrowIfCancellationRequested();
    }

    public void Dispose() => _sheet?.Dispose();
}
