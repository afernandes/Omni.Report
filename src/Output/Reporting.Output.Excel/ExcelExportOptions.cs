using Reporting.Output;

namespace Reporting.Output.Excel;

public sealed record ExcelExportOptions
{
    /// <summary>Creates one layout worksheet per physical report page.</summary>
    public bool SheetPerPage { get; init; }

    /// <summary>Rejects exports above this sheet count before writing the destination.</summary>
    public int MaxWorksheets { get; init; } = 256;

    /// <summary>Name used for the worksheet. Defaults to the report's name (truncated to 31 chars).</summary>
    public string? SheetName { get; init; }

    /// <summary>Document author embedded in the workbook properties.</summary>
    public string? Author { get; init; }

    /// <summary>Document title; defaults to the report's name.</summary>
    public string? Title { get; init; }

    /// <summary>If true, explicitly supplied SpreadsheetFormula metadata is emitted. Labels never generate formulas.</summary>
    public bool EmitFormulas { get; init; } = false;

    /// <summary>Enables freezing through the initial header block. False overrides FrozenRowCount.</summary>
    public bool FreezeHeader { get; init; } = true;

    /// <summary>Enables header filters in analysis worksheets.</summary>
    public bool AutoFilter { get; init; } = true;

    /// <summary>Explicit number of leading rows to freeze, limited to the populated rows.
    /// Null detects the first header block after any report titles. Zero disables freezing.</summary>
    public int? FrozenRowCount { get; init; }

    /// <summary>If true, applies a light banded style (alternating row colors) to detail rows.</summary>
    public bool AlternateRowColors { get; init; } = true;

    /// <summary>Called for each fidelity loss taken while writing — charts, images, barcodes, gauges and maps
    /// have no cell to live in, so a data-oriented workbook cannot carry them. Null (the default) keeps the
    /// historical behaviour of dropping them quietly; wire it to your logger to find out what a user's
    /// spreadsheet is missing. See <see cref="ExportWarning"/> for why this is a callback and not a mutable
    /// property on the exporter.</summary>
    public ExportWarningHandler? OnWarning { get; init; }

    /// <summary>Reports the first data row, every 4096 rows and the final count before delivery.</summary>
    public Action<long>? OnAnalysisProgress { get; init; }

    public static readonly ExcelExportOptions Default = new();
}
