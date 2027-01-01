using System.Runtime.Versioning;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Printing;
using Reporting.Printing.WindowsSpooler;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Printing.WindowsSpooler.Tests;

[SupportedOSPlatform("windows")]
[Collection("Windows print spooler")]
public class WindowsSpoolerPrinterTests
{
    private const string PrintToPdf = "Microsoft Print to PDF";

    [Theory]
    [InlineData(PaperMode.PlainPaper, true)]
    [InlineData(PaperMode.PreprintedPaper, false)]
    public async Task PrintPreparedAsync_ReopenedDeliveryNotes_RespectsPaperAndSelection(PaperMode mode, bool artwork)
    {
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == PrintToPdf)) return;
        var report = await Sample43_DeliveryForms.Build().PaginateAsync();
        using var stream = new MemoryStream();
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        using var document = RenderedReportFile.OpenPackage(stream);
        var path = Path.Combine(Path.GetTempPath(), $"delivery-{Guid.NewGuid():N}.pdf");
        try
        {
            var options = new PrintOptions(PrintToPdf) { OutputFile = path, PaperMode = mode };
            var result = await printer.PrintPreparedAsync(document, options, indexes: [1]);
            Assert.True(result.Succeeded, result.ErrorMessage);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            var sheet = Assert.Single(pdf.GetPages());
            Assert.True(sheet.Width > sheet.Height);
            Assert.Equal(artwork, sheet.GetImages().Any());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(PaperMode.UseDocumentSettings, false, true)]
    [InlineData(PaperMode.PlainPaper, true, true)]
    [InlineData(PaperMode.PreprintedPaper, false, false)]
    public async Task PrintAsync_MixedFormDestinations_IncludesOnlyPrintableArtwork(
        PaperMode mode, bool first, bool second)
    {
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == PrintToPdf)) return;
        var image = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");
        var report = ReportBuilder.Create("Forms").Detail(d => d.Height(10).Label("Order").At(0, 0).Size(40, 8)).Build();
        var original = Assert.Single((await report.PaginateAsync()).Pages);
        var setup = original.PageSetup;
        RenderedPage Sheet(int number, PageFormDestination destination) => original with
        {
            PageNumber = number,
            PageSetup = setup with { Form = new PageForm(image) { Destinations = destination } }
        };
        var sheets = new RenderedReport("Forms", new([Sheet(1, PageFormDestination.Digital), Sheet(2, PageFormDestination.All)]));
        var path = Path.Combine(Path.GetTempPath(), $"omni-forms-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await printer.PrintAsync(sheets, new PrintOptions(PrintToPdf) { OutputFile = path, PaperMode = mode });
            Assert.True(result.Succeeded, result.ErrorMessage);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            Assert.Equal(new[] { first, second }, pdf.GetPages().Select(page => page.GetImages().Any()));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task PrintAsync_RotatedSymbols_PrintsAllFourOrientations()
    {
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == PrintToPdf)) return;
        var report = await Sample36_RotatedLabels.BuildSymbols().PaginateAsync();
        var path = Path.Combine(Path.GetTempPath(), $"symbols-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await printer.PrintAsync(report, new PrintOptions(PrintToPdf) { OutputFile = path });
            Assert.True(result.Succeeded, result.ErrorMessage);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            Assert.Equal(1, pdf.NumberOfPages);
            var page = pdf.GetPage(1);
            Assert.True(page.Paths.Any(p => p.IsFilled) || page.GetImages().Any());
            if (Environment.GetEnvironmentVariable("OMNIREPORT_FIDELITY_DIR") is { Length: > 0 } directory)
            {
                Directory.CreateDirectory(directory);
                File.Copy(path, Path.Combine(directory, "Symbols.print.pdf"), overwrite: true);
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Driver_identifier_is_windows_spooler()
    {
        new WindowsSpoolerPrinter().Driver.Should().Be("windows-spooler");
    }

    [Fact]
    public async Task List_printers_returns_at_least_one()
    {
        var p = new WindowsSpoolerPrinter();
        var printers = await p.ListPrintersAsync();
        // Every Windows install has at least "Microsoft Print to PDF" / "Microsoft XPS Document Writer".
        printers.Should().NotBeEmpty();
        printers.Should().Contain(pi => pi.Name.Contains("PDF") || pi.Name.Contains("XPS"));
    }

    [Fact]
    public async Task Get_capabilities_for_print_to_pdf_returns_papers()
    {
        var p = new WindowsSpoolerPrinter();
        var printers = await p.ListPrintersAsync();
        if (!printers.Any(pi => pi.Name == PrintToPdf))
        {
            // Skip — host lacks Microsoft Print to PDF (rare but possible on stripped builds).
            return;
        }
        var caps = await p.GetCapabilitiesAsync(PrintToPdf);
        caps.PrinterName.Should().Be(PrintToPdf);
        caps.SupportedPapers.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Get_capabilities_throws_for_unknown_printer()
    {
        var p = new WindowsSpoolerPrinter();
        Func<Task> act = async () => await p.GetCapabilitiesAsync("Definitely-Not-A-Printer-42");
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Print_to_unknown_printer_returns_failure_result()
    {
        var p = new WindowsSpoolerPrinter();
        var rendered = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var result = await p.PrintAsync(rendered, new PrintOptions("Definitely-Not-A-Printer-42"));
        result.Succeeded.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrEmpty();
        result.PagesPrinted.Should().Be(0);
    }

    [Fact]
    public async Task Print_sample01_to_pdf_produces_real_pdf_file_with_selectable_text()
    {
        var p = new WindowsSpoolerPrinter();
        var printers = await p.ListPrintersAsync();
        if (!printers.Any(pi => pi.Name == PrintToPdf))
        {
            // Host lacks Microsoft Print to PDF — skip the integration assertion.
            return;
        }

        var rendered = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var outputPath = Path.Combine(Path.GetTempPath(), $"omni-spool-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await p.PrintAsync(rendered, new PrintOptions(PrintToPdf)
            {
                OutputFile = outputPath,
                DocumentName = "OmniReport spooler test",
            });

            result.Succeeded.Should().BeTrue($"Print failed: {result.ErrorMessage}");
            result.PagesPrinted.Should().Be(rendered.Pages.Count);
            File.Exists(outputPath).Should().BeTrue();

            using var pdf = await PdfPrintOutput.OpenCompletedAsync(outputPath);
            pdf.NumberOfPages.Should().Be(rendered.Pages.Count);
            var text = string.Join(" ", pdf.GetPages().Select(pg => pg.Text));
            text.Should().Contain("Vendas");
        }
        finally
        {
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }
    }

    [Theory]
    [InlineData(90, false)]
    [InlineData(35.5, false)]
    [InlineData(90, true)]
    public async Task PrintAsync_RotatedTextRange_PrintsOnlyRequestedRecordsWithInk(double step, bool formatted)
    {
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == PrintToPdf)) return;

        var rows = Enumerable.Range(0, 4).Select(i => new { Code = $"ID{i}", Degrees = i * step }).ToArray();
        var report = await ReportBuilder.Create("Orders")
            .Page(p => p.A4().Margins(15))
            .DataSource("Rows", rows).DetailDataSet("Rows")
            .Detail(b =>
            {
                b.Height(245).Text("Fields.Code").Bounds(0, 0, 40, 10);
                var label = formatted ? b.Text(t => t.Literal("AX", r => r.Bold()).Literal("IS")) : b.Label("AXIS");
                label.Bounds(55, 70, 40, 55).Center().AlignMiddle().Bind("Angle", "Fields.Degrees");
            })
            .Build().PaginateAsync();
        Assert.Equal(4, report.Pages.Count);
        var path = Path.Combine(Path.GetTempPath(), $"omni-rotation-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await printer.PrintAsync(report, new PrintOptions(PrintToPdf)
            {
                OutputFile = path,
                PageRange = (2, 3)
            });
            Assert.True(result.Succeeded, result.ErrorMessage);
            Assert.Equal(2, result.PagesPrinted);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            Assert.Equal(2, pdf.NumberOfPages);
            for (int number = 1; number <= 2; number++)
            {
                var page = pdf.GetPage(number);
                Assert.Contains($"ID{number}", page.Text);
                Assert.True(page.Text.Contains("AXIS", StringComparison.Ordinal)
                    || page.Paths.Any(p => p.IsFilled) || page.GetImages().Any());
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task PrintAsync_SelectedInvoiceCopies_PrintsOnlyOriginalDraftPagesWithDecoration()
    {
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == PrintToPdf)) return;

        var report = await Sample26_WatermarkedInvoice.BuildCopies().PaginateAsync();
        var path = Path.Combine(Path.GetTempPath(), $"omni-copies-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await printer.PrintAsync(report, new PrintOptions(PrintToPdf)
            {
                OutputFile = path,
                PageRange = (2, 4)
            });
            Assert.True(result.Succeeded, result.ErrorMessage);
            Assert.Equal(3, result.PagesPrinted);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            // The Windows driver can convert rotated glyphs to filled vector outlines.
            Assert.Equal(new[] { false, true, true }, pdf.GetPages().Select(page =>
                page.Text.Contains("DRAFT", StringComparison.Ordinal) || page.GetImages().Any()
                || page.Paths.Any(path => path.IsFilled)));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task PrintAsync_WatermarkedInvoice_PrintsOneDecoratedPage()
    {
        var printer = new WindowsSpoolerPrinter();
        if (!(await printer.ListPrintersAsync()).Any(p => p.Name == PrintToPdf)) return;

        var report = await Sample26_WatermarkedInvoice.Build().PaginateAsync();
        var path = Path.Combine(Path.GetTempPath(), $"omni-watermark-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await printer.PrintAsync(report, new PrintOptions(PrintToPdf) { OutputFile = path });
            Assert.True(result.Succeeded, result.ErrorMessage);
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(path);
            var page = Assert.Single(pdf.GetPages());
            Assert.Contains("Invoice", page.Text);
            // Drivers can flatten translucent page decorations into images.
            Assert.True(page.Text.Contains("DRAFT", StringComparison.Ordinal) || page.GetImages().Any());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Print_with_page_range_only_emits_requested_pages()
    {
        var p = new WindowsSpoolerPrinter();
        var printers = await p.ListPrintersAsync();
        if (!printers.Any(pi => pi.Name == PrintToPdf))
        {
            return;
        }
        var rendered = await Sample01_VendasPorCliente.Build().PaginateAsync();
        if (rendered.Pages.Count < 1)
        {
            return;
        }
        var outputPath = Path.Combine(Path.GetTempPath(), $"omni-spool-range-{Guid.NewGuid():N}.pdf");
        try
        {
            var result = await p.PrintAsync(rendered, new PrintOptions(PrintToPdf)
            {
                OutputFile = outputPath,
                PageRange = (1, 1),
            });
            result.Succeeded.Should().BeTrue($"Print failed: {result.ErrorMessage}");
            using var pdf = await PdfPrintOutput.OpenCompletedAsync(outputPath);
            pdf.NumberOfPages.Should().Be(1);
        }
        finally
        {
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }
    }
}
