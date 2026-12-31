using System.IO.Compression;
using ClosedXML.Excel;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class TranslationWorkbookTests
{
    private readonly ExcelTranslationWorkbook _adapter = new();

    [Fact]
    public void Export_SingleLanguage_PreservesTextAndSeparatesBlankFromPending()
    {
        var catalog = new TranslationCatalog([
            new("a", "Amount"), new("b", "Note"), new("c", "Description"), new("d", "Key")
        ], [
            new("fr", "a", "Amount", "=1+1"),
            new("fr", "b", "Note", ""),
            new("fr", "d", "Key", "'00123"),
            new("es", "a", "Amount", "Precio")
        ]);
        var bytes = _adapter.Export(catalog, "fr");
        using var stream = new MemoryStream(bytes);
        using var book = new XLWorkbook(stream);
        var sheet = book.Worksheet("Translations v1");
        Assert.True(sheet.AutoFilter.IsEnabled);
        Assert.Equal(2, sheet.SheetView.SplitColumn);
        Assert.Equal(1, sheet.SheetView.SplitRow);
        Assert.False(sheet.Cell("D2").HasFormula);
        Assert.Equal("Blank", sheet.Cell("E3").GetString());
        Assert.Equal("Pending", sheet.Cell("E4").GetString());
        Assert.NotEqual(sheet.Cell("E2").Style.Fill.BackgroundColor, sheet.Cell("E4").Style.Fill.BackgroundColor);
        var rows = _adapter.Read(bytes);
        Assert.Equal(["=1+1", "", null, "'00123"], rows.Select(row => row.Text));
        Assert.All(rows, row => Assert.Equal("fr", row.Language));
        Assert.Equal(8, _adapter.Read(_adapter.Export(catalog)).Count);
    }

    [Fact]
    public async Task WithTranslations_EditedWorkbook_RendersSelectedChangesWithoutChangingSource()
    {
        var report = Sample42_LocalizedDashboard.Build();
        var catalog = report.TemplateDefinition.GetTranslationCatalog();
        byte[] edited = Edit(_adapter.Export(catalog, "fr"), sheet =>
        {
            foreach (var row in sheet.RowsUsed().Skip(1))
            {
                if (row.Cell(2).GetString() == "sales.Title") row.Cell(4).Value = "Ventes mensuelles";
                if (row.Cell(2).GetString() == "intro.Paragraphs.0.Runs.1.Value") row.Cell(4).Value = "Invalid";
            }
        });
        var rows = _adapter.Read(edited);
        var review = catalog.ReviewRows(rows);
        Assert.Single(review.Rows, row => row.Status == TranslationStatus.Invalid);
        Assert.Single(review.Rows, row => row.CanApply);
        var translated = report.WithTranslations(rows).WithLanguage(new ReportLanguage("fr"));
        var page = (await translated.PaginateAsync()).Pages[0];
        Assert.Contains(page.Primitives.OfType<DrawTextPrimitive>(), p => p.Text == "Ventes mensuelles");
        Assert.DoesNotContain(report.Definition.Translations, entry => entry.Language == "fr");
    }

    [Fact]
    public void ReviewRows_CanvasCatalog_MatchesJsonAndPreservesNumberedPlaceholders()
    {
        TranslationSource[] sources = [TranslationSource.Pattern("order", "Order {0}"), new("note", "Note")];
        var sender = new TranslationCatalog(sources, [
            new("fr", "order", "Order {0}", "Commande {0}"),
            new("fr", "note", "Note", "  line 1\nline 2  ")
        ]);
        var receiver = new TranslationCatalog(sources);
        var review = receiver.ReviewRows(_adapter.Read(_adapter.Export(sender)));
        Assert.Equal(receiver.ReviewJson(sender.ExportJson()).Rows.ToArray(), review.Rows.ToArray());
        var messages = new ReportLanguage("fr-CA").Bind(review.Apply().Entries);
        Assert.Equal("Commande 42", messages.Tr("order", 42));
        Assert.Equal("  line 1\nline 2  ", messages.Text("note", "Note"));
    }

    [Theory]
    [InlineData("formula")]
    [InlineData("number")]
    [InlineData("boolean")]
    [InlineData("header")]
    [InlineData("version")]
    [InlineData("extra")]
    [InlineData("duplicate")]
    [InlineData("language")]
    public void Read_InvalidWorkbook_RejectsWithoutPartialMerge(string issue)
    {
        var catalog = new TranslationCatalog([new("a", "One"), new("b", "Two")], languages: ["fr"]);
        byte[] edited = Edit(_adapter.Export(catalog), sheet =>
        {
            sheet.Cell("D2").Value = "Un";
            switch (issue)
            {
                case "formula": sheet.Cell("D3").FormulaA1 = "1+1"; break;
                case "number": sheet.Cell("D3").Value = 12; break;
                case "boolean": sheet.Cell("D3").Value = true; break;
                case "header": sheet.Cell("C1").Value = "Other"; break;
                case "version": sheet.Name = "Translations v2"; break;
                case "extra": sheet.Cell("F2").Value = "Other"; break;
                case "duplicate": sheet.Cell("B3").Value = "a"; break;
                case "language": sheet.Cell("A3").Value = "en_US"; break;
            }
        });
        Assert.Throws<InvalidDataException>(() => catalog.ReviewRows(_adapter.Read(edited)));
        Assert.Empty(catalog.Entries);
    }

    [Fact]
    public void Read_InvalidOrOversizedPackage_RejectsBeforeReview()
    {
        Assert.Throws<InvalidDataException>(() => _adapter.Read("invalid"u8.ToArray()));
        Assert.Throws<InvalidDataException>(() => _adapter.Read(new byte[TranslationJson.MaxBytes + 1]));
    }

    [Fact]
    public void Read_OversizedExpandedPackage_RejectsEvenWhenCompressedFileIsSmall()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = archive.CreateEntry("xl/sharedStrings.xml").Open();
            var block = new byte[65536];
            for (int index = 0; index < 513; index++) entry.Write(block);
        }
        Assert.True(stream.Length < TranslationJson.MaxBytes);
        Assert.Throws<InvalidDataException>(() => _adapter.Read(stream.ToArray()));
    }

    [Fact]
    public void ReviewRows_TooManyEntries_RejectsEntireBatch()
    {
        var catalog = new TranslationCatalog([]);
        var rows = Enumerable.Range(0, TranslationCatalog.MaxRows + 1)
            .Select(i => new TranslationRow("en", $"key{i}", "Label", null));
        Assert.Throws<InvalidDataException>(() => catalog.ReviewRows(rows));
    }

    [Fact]
    public void Read_StaleAndOrphanedEntries_CannotOverrideCurrentMessages()
    {
        var source = new TranslationCatalog([new("title", "Invoice"), new("old", "Note")],
            [new("fr", "title", "Bill", "Facture"), new("fr", "old", "Note", "Remarque")]);
        var current = new TranslationCatalog([new("title", "Invoice")]);
        var review = current.ReviewRows(_adapter.Read(_adapter.Export(source)));
        Assert.Equal([TranslationStatus.Orphaned, TranslationStatus.Outdated], review.Rows.Select(row => row.Status));
        Assert.Empty(review.Apply().Entries);
    }

    private static byte[] Edit(byte[] bytes, Action<IXLWorksheet> edit)
    {
        using var stream = new MemoryStream(bytes);
        using var book = new XLWorkbook(stream);
        edit(book.Worksheet(1));
        using var result = new MemoryStream();
        book.SaveAs(result);
        return result.ToArray();
    }
}
