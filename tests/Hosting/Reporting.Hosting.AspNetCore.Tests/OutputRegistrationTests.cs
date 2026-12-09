using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Output;
using Reporting.Output.Docx;
using Reporting.Output.Excel;
using Reporting.Output.Pdf;
using Xunit;

namespace Reporting.Hosting.AspNetCore.Tests;

public class OutputRegistrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UseOutput_CombinedWithAllFormats_PreservesExplicitSelectionAndUniqueFormats(bool bundleFirst)
    {
        var services = new ServiceCollection();
        if (bundleFirst)
        {
            services.AddOmniReportExporters();
        }
        var pdf = new SkiaPdfExporter(new PdfExportOptions { Title = "Quarterly sales" });
        var excel = new ExcelExportOptions { Title = "Sales" };
        var docx = new DocxExportOptions { Title = "Summary" };
        services.AddReporting(reporting => reporting.UsePdfOutput().UseExcelOutput(excel)
            .UseDocxOutput(docx).UseOutput(pdf));
        services.AddOmniReportExporters();
        using var provider = services.BuildServiceProvider();
        var formats = provider.GetServices<IReportExporter>().ToDictionary(e => e.Format, StringComparer.OrdinalIgnoreCase);

        formats.Should().HaveCount(9);
        provider.GetService<PdfExportOptions>().Should().BeNull("the replacement exporter supplies its own options");
        formats["pdf"].Should().BeSameAs(pdf);
        provider.GetRequiredService<SkiaPdfExporter>().Should().BeSameAs(pdf);
        formats["xlsx"].Should().BeSameAs(provider.GetRequiredService<ExcelExporter>());
        formats["docx"].Should().BeSameAs(provider.GetRequiredService<DocxExporter>());
        provider.GetRequiredService<ExcelExportOptions>().Should().BeSameAs(excel);
        provider.GetRequiredService<DocxExportOptions>().Should().BeSameAs(docx);
    }
}
