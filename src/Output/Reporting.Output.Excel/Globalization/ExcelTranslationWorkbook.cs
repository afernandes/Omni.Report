using ClosedXML.Excel;
using Reporting.Globalization;

namespace Reporting.Output.Excel;

/// <summary>Optional, single-sheet translation exchange for report definitions and Canvas catalogs.</summary>
public sealed class ExcelTranslationWorkbook : ITranslationWorkbook
{
    internal const string SheetName = "Translations v1";
    internal static readonly string[] Headers = ["Language", "Key", "Original", "Translation", "Status"];
    internal const int MaxCharacters = 4 * 1024 * 1024;

    /// <inheritdoc />
    public byte[] Export(TranslationCatalog catalog, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet(SheetName);
        sheet.SheetView.Freeze(1, 2);
        sheet.ShowGridLines = false;
        double[] widths = [15, 38, 48, 48, 18];
        for (int i = 0; i < Headers.Length; i++)
        {
            sheet.Column(i + 1).Width = widths[i];
            sheet.Cell(1, i + 1).Value = Headers[i];
        }

        var header = sheet.Range(1, 1, 1, Headers.Length);
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#183552");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Font.Bold = true;
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(1).Height = 26;
        int index = 1;
        int characters = 0;
        foreach (var row in catalog.ExportRows(language))
        {
            string status = row.Status switch
            {
                TranslationStatus.Missing => "Pending",
                TranslationStatus.Outdated => "Outdated",
                TranslationStatus.Invalid => "Invalid",
                _ => "Translated"
            };
            if (row.Text == "") status = "Blank";
            string[] cells = [row.Language, row.Key, row.Original, row.Text ?? "", status];
            characters += cells.Sum(value => value.Length);
            if (characters > MaxCharacters) throw new InvalidDataException("Translation workbook is too large.");
            index++;
            for (int column = 0; column < cells.Length; column++)
            {
                string value = cells[column];
                // ClosedXML uses the first apostrophe as an Excel quote prefix.
                sheet.Cell(index, column + 1).Value = value.StartsWith('\'') ? "'" + value : value;
            }
            sheet.Row(index).Height = 36;
            var stripe = sheet.Range(index, 1, index, 3);
            stripe.Style.Fill.BackgroundColor = XLColor.FromHtml(index % 2 == 0 ? "#EFF4F9" : "#F8FAFC");
            sheet.Cell(index, 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFFBEA");
            sheet.Cell(index, 5).Style.Fill.BackgroundColor = XLColor.FromHtml(status switch
            {
                "Pending" => "#FFE5A3",
                "Outdated" or "Invalid" => "#FFD7D1",
                "Blank" => "#E1E7EF",
                _ => "#CFF1DE"
            });
        }
        if (index > 1)
        {
            var data = sheet.Range(2, 1, index, Headers.Length);
            data.Style.NumberFormat.Format = "@";
            data.Style.Alignment.WrapText = true;
            data.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
        sheet.Range(1, 1, index, Headers.Length).SetAutoFilter();
        using var buffer = new MemoryStream();
        book.SaveAs(buffer);
        if (buffer.Length > TranslationJson.MaxBytes) throw new InvalidDataException("Translation workbook is too large.");
        return buffer.ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<TranslationRow> Read(ReadOnlyMemory<byte> workbook) => TranslationWorkbookReader.Read(workbook);
}
