using System.Diagnostics;
using System.IO.Compression;
using System.Xml;
using ClosedXML.Excel;
using Reporting.Layout.Tabular;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.Output.Excel;

namespace Reporting.Benchmarks;

internal static class ExcelMeasurement
{
    internal static async Task RunAsync(string mode, int count, string path)
    {
        int consumed = 0;
        var origin = new DateTime(2026, 1, 1);
        var rows = Enumerable.Range(1, count).Select(i =>
        {
            consumed++;
            return new { Id = i, Label = $"Item {i:D7}", Day = origin.AddDays(i % 365), Amount = i / 100m };
        });
        var report = ReportBuilder.Create("Sales").DataSource("Sales", rows).DetailDataSet("Sales")
            .Analysis("Sales", "Sales", new AnalysisColumn("Id", "Fields.Id"),
                new AnalysisColumn("Label", "Fields.Label"),
                new AnalysisColumn("Day", "Fields.Day", AnalysisValueType.DateTime, "yyyy-MM-dd"),
                new AnalysisColumn("Amount", "Fields.Amount", AnalysisValueType.Number, "N2")).Build();
        using var process = Process.GetCurrentProcess();
        var timer = new Stopwatch();
        long first = -1;
        long last = 0;
        int readAtFirst = 0;
        var exporter = new ExcelExporter(new ExcelExportOptions
        {
            OnAnalysisProgress = n =>
            {
                if (n == 1)
                {
                    first = timer.ElapsedMilliseconds;
                    readAtFirst = consumed;
                }
                last = n;
            }
        });
        bool Allow(ReportDefinition definition, AnalysisColumn column) =>
            definition == report.Definition && definition.Analysis!.Columns.Contains(column);
        long before = GC.GetTotalAllocatedBytes(true);
        timer.Start();
        await using (var file = File.Create(path))
        {
            if (mode == "stream")
            {
                await exporter.ExportAnalysisAsync(report.StreamAnalysis(Allow), file);
            }
            else if (mode == "snapshot")
            {
                await exporter.ExportAnalysisAsync(await report.ProjectAsync(Allow), file);
            }
            else
            {
                var table = await report.ProjectAsync(Allow);
                WriteClosedXml(table, file, () =>
                {
                    first = timer.ElapsedMilliseconds;
                    readAtFirst = consumed;
                });
                last = table.Rows.Count;
            }
        }
        timer.Stop();
        long allocated = GC.GetTotalAllocatedBytes(true) - before;
        process.Refresh();
        long peak = process.PeakWorkingSet64;
        if (last != count || consumed != count || readAtFirst != (mode == "stream" ? 1 : count))
        {
            throw new InvalidDataException($"Unexpected source consumption: {readAtFirst}, {consumed}, {last}.");
        }
        Verify(path, count);
        Console.WriteLine($"mode={mode} rows={count} firstMs={first} readAtFirst={readAtFirst} " +
            $"totalMs={timer.ElapsedMilliseconds} peakBytes={peak} allocatedBytes={allocated} " +
            $"fileBytes={new FileInfo(path).Length} verified=true");
    }

    // Fixed four-column reference for measuring the cost of a materialized workbook.
    private static void WriteClosedXml(AnalysisTable table, Stream file, Action onFirstRow)
    {
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet(table.Name);
        for (int i = 0; i < table.Headers.Count; i++) sheet.Cell(1, i + 1).Value = table.Headers[i];
        sheet.Row(1).Style.Font.Bold = true;
        int row = 1;
        foreach (var values in table.Rows)
        {
            row++;
            sheet.Cell(row, 1).Value = (int)values[0]!;
            sheet.Cell(row, 2).Value = (string)values[1]!;
            sheet.Cell(row, 3).Value = (DateTime)values[2]!;
            sheet.Cell(row, 4).Value = (decimal)values[3]!;
            if (row == 2) onFirstRow();
        }
        sheet.Column(3).Style.DateFormat.Format = "yyyy-mm-dd";
        sheet.Column(4).Style.NumberFormat.Format = "#,##0.00";
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, row, 4).SetAutoFilter();
        sheet.Columns(1, 4).Width = 22;
        book.SaveAs(file);
    }

    private static void Verify(string path, int count)
    {
        using var archive = ZipFile.OpenRead(path);
        using var stream = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        using var reader = XmlReader.Create(stream);
        int rows = 0;
        int cells = 0;
        decimal total = 0m;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element) continue;
            if (reader.LocalName == "row") rows++;
            if (reader.LocalName != "c") continue;
            cells++;
            if (cells % 4 == 0 && rows > 1)
            {
                if (!reader.ReadToDescendant("v", reader.NamespaceURI)) throw new InvalidDataException("Missing amount.");
                total += reader.ReadElementContentAsDecimal();
            }
        }
        if (rows != count + 1 || cells != rows * 4 || total != count * (count + 1m) / 200m)
        {
            throw new InvalidDataException($"Unexpected workbook: {rows}, {cells}, {total}.");
        }
    }
}
