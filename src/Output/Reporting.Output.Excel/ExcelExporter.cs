using ClosedXML.Excel;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Layout.Tabular;
using Reporting.Output;

namespace Reporting.Output.Excel;

/// <summary>
/// Exports a <see cref="RenderedReport"/> to a <c>.xlsx</c> workbook using ClosedXML.
/// </summary>
/// <remarks>
/// <para>Strategy: walks every <see cref="DrawTextPrimitive"/> and lays it out on a grid by
/// quantizing the X / Y coordinates of each primitive into column and row indices via
/// <see cref="LayoutPrimitiveGrid"/>. Original scalar values are preserved. Formulas require explicit metadata and opt-in; labels never determine numeric values.</para>
/// </remarks>
public sealed class ExcelExporter : IExcelExporter
{
    private readonly ExcelExportOptions _options;
    private int FirstPage { get; init; } = 1;

    public ExcelExporter(ExcelExportOptions? options = null)
    {
        _options = options ?? ExcelExportOptions.Default;
    }

    /// <inheritdoc />
    public ExcelExportSettings Defaults => new(_options.SheetPerPage, _options.FreezeHeader, _options.AutoFilter);

    /// <inheritdoc />
    public IExcelExporter Configure(ExcelExportSettings settings, Action<long> onProgress) =>
        new ExcelExporter(_options with
        {
            SheetPerPage = settings.SheetPerPage,
            FreezeHeader = settings.FreezeHeader,
            AutoFilter = settings.AutoFilter,
            OnAnalysisProgress = _options.OnAnalysisProgress + onProgress
        })
        { FirstPage = settings.FirstPage };

    public string Format => "xlsx";
    public string FileExtension => ".xlsx";
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public void Export(RenderedReport report, Stream output)
    {
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("export");
        WriteReport(report, output, CancellationToken.None);
        operation.Complete();
    }

    /// <summary>Builds the workbook in memory, checking <paramref name="cancellationToken"/> between rows, and copies it
    /// to <paramref name="output"/> with asynchronous I/O — ClosedXML only writes the whole workbook at once.</summary>
    public async Task ExportAsync(RenderedReport report, Stream output, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var operation = Reporting.Diagnostics.ReportTelemetry.Start("export", cancellationToken);
        await AsyncExport.WriteBufferedAsync(output, (buffer, token) => WriteReport(report, buffer, token),
            cancellationToken).ConfigureAwait(false);
        operation.Complete();
    }

    /// <inheritdoc />
    public Task ExportAnalysisAsync(AnalysisTable table, Stream output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(output);
        return ExportAnalysisAsync((sink, token) =>
        {
            sink.Start(table with { Rows = [] });
            foreach (var row in table.Rows)
            {
                token.ThrowIfCancellationRequested();
                sink.WriteRow(row);
            }
            return Task.CompletedTask;
        }, output, cancellationToken);
    }

    /// <inheritdoc />
    public Task ExportAnalysisAsync(AnalysisSource source, Stream output, CancellationToken cancellationToken = default)
    {
        return ExcelAnalysisWriter.WriteAsync(source, output, _options, cancellationToken);
    }

    private void WriteReport(RenderedReport report, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(output);

        using var wb = new XLWorkbook();
        wb.Properties.Title = _options.Title ?? report.Name;
        if (_options.Author is not null)
        {
            wb.Properties.Author = _options.Author;
        }

        var names = new WorksheetNames(_options.MaxWorksheets);
        if (_options.SheetPerPage && report.PageCount > 0)
        {
            if (report.PageCount > _options.MaxWorksheets)
            {
                throw new InvalidOperationException($"Worksheet limit ({_options.MaxWorksheets}) exceeded.");
            }
            for (int i = 0; i < report.PageCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = names.Claim($"{_options.SheetName ?? "Page"} {i + FirstPage}");
                WriteSheet(wb.AddWorksheet(name), report with { Pages = new([report.Pages[i]]) }, cancellationToken);
            }
        }
        else
        {
            WriteSheet(wb.AddWorksheet(names.Claim(_options.SheetName ?? report.Name)), report, cancellationToken);
        }
        cancellationToken.ThrowIfCancellationRequested();
        wb.SaveAs(output);
    }

    private void WriteSheet(IXLWorksheet ws, RenderedReport report, CancellationToken cancellationToken)
    {
        var grid = LayoutPrimitiveGrid.BuildSemantic(report);
        ReportDroppedContent(grid);
        WriteGrid(ws, grid, cancellationToken);

        int frozenRows = WorksheetLayout.FrozenRows(_options, grid.Rows);
        if (frozenRows > 0) ws.SheetView.FreezeRows(frozenRows);
        if (_options.AlternateRowColors && grid.Rows.Count > 1)
        {
            ApplyZebraStripes(ws, grid);
        }
        for (int row = 0; row < grid.Rows.Count; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var (column, color) in grid.Rows[row].BackgroundColors)
            {
                ws.Cell(row + 1, column + 1).Style.Fill.BackgroundColor = XLColor.FromArgb(color.R, color.G, color.B);
            }
        }
        ExcelTableAppearance.Apply(ws, grid, cancellationToken);
        ExcelFormattedText.Apply(ws, grid, _options.OnWarning, cancellationToken);
        ws.Columns().AdjustToContents();
    }

    /// <summary>Reports what the text grid could not carry. A workbook is a data surface — charts, images,
    /// barcodes, gauges and maps have no cell to live in — so the loss is by design; what this removes is the
    /// SILENCE. Does nothing unless the caller wired <see cref="ExcelExportOptions.OnWarning"/>.</summary>
    private void ReportDroppedContent(LayoutPrimitiveGrid grid)
    {
        if (_options.OnWarning is not { } onWarning || grid.DroppedPrimitives.Count == 0)
        {
            return;
        }
        foreach (var (primitive, count) in grid.DroppedPrimitives.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            onWarning(new ExportWarning(
                ExportWarning.PrimitiveNotRepresentable,
                $"{count} × {FriendlyName(primitive)} não cabe numa planilha (o .xlsx é orientado a dados, só texto vira célula) — exporte em PDF/PNG/SVG para manter o visual.",
                count));
        }
    }

    /// <summary>Primitive type name → the word the report author actually used.</summary>
    private static string FriendlyName(string primitiveTypeName) => primitiveTypeName switch
    {
        "DrawImagePrimitive" => "imagem (foto, logo, gráfico rasterizado, barcode ou QR)",
        "DrawLinePrimitive" => "linha/régua",
        "DrawRectanglePrimitive" => "retângulo/preenchimento",
        "DrawEllipsePrimitive" => "elipse",
        "DrawPolygonPrimitive" => "polígono (mapa, medidor)",
        _ => primitiveTypeName,
    };

    // ── Worksheet writer ────────────────────────────────────────────────────────

    private static bool TryGetRotation(double angle, out int degrees)
    {
        degrees = 0;
        if (angle != Math.Truncate(angle) || angle is > 90 and < 270) return false;
        degrees = angle > 90 ? 360 - (int)angle : -(int)angle;
        return true;
    }

    private void WriteGrid(IXLWorksheet ws, LayoutPrimitiveGrid grid, CancellationToken cancellationToken)
    {
        if (_options.OnWarning is { } warn)
        {
            int count = grid.Rows.Sum(row => row.Sources.Values.Count(text => !TryGetRotation(text.Style.Angle, out _)));
            if (count > 0)
            {
                warn(new ExportWarning(ExportWarning.TextRotationNotRepresentable,
                    "Unsupported text angles were exported horizontally. Use PDF or SVG to preserve the rotation.", count));
            }
        }
        for (int r = 0; r < grid.Rows.Count; r++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var gridRow = grid.Rows[r];
            int xlRow = r + 1;
            if (r > 0 && gridRow.PageIndex != grid.Rows[r - 1].PageIndex)
            {
                ws.PageSetup.AddHorizontalPageBreak(r);
            }
            foreach (var kv in gridRow.Cells)
            {
                int xlCol = kv.Key + 1;
                var cell = ws.Cell(xlRow, xlCol);
                gridRow.Sources.TryGetValue(kv.Key, out var source);
                ExcelCellWriter.Write(cell, source, kv.Value, _options.EmitFormulas);
                if (source is not null && TryGetRotation(source.Style.Angle, out int rotation) && rotation != 0)
                {
                    // ClosedXML uses negative angles for clockwise rotation.
                    cell.Style.Alignment.TextRotation = rotation;
                }
                if (gridRow.Kind == RowKind.Title)
                {
                    cell.Style.Font.Bold = true;
                }
                else if (gridRow.Kind == RowKind.Header)
                {
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.BackgroundColor = XLColor.LightGray;
                }
                else if (gridRow.Kind == RowKind.GroupHeader)
                {
                    cell.Style.Font.Bold = true;
                    cell.Style.Font.FontColor = XLColor.FromHtml("#C2410C");
                }
                else if (gridRow.Kind is RowKind.Subtotal or RowKind.Total)
                {
                    cell.Style.Font.Bold = true;
                    cell.Style.Border.TopBorder = XLBorderStyleValues.Thin;
                }
            }
        }

    }

    private static void ApplyZebraStripes(IXLWorksheet ws, LayoutPrimitiveGrid grid)
    {
        bool alt = false;
        for (int r = 0; r < grid.Rows.Count; r++)
        {
            if (grid.Rows[r].Kind != RowKind.Detail)
            {
                alt = false;
                continue;
            }
            if (alt)
            {
                int xlRow = r + 1;
                int lastCol = grid.ColumnXs.Count;
                ws.Range(xlRow, 1, xlRow, lastCol).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8F7F1");
            }
            alt = !alt;
        }
    }
}
