using Reporting.Bands;
using Reporting.Paper;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class PageFormFormatTests
{
    [Theory]
    [InlineData("native")]
    [InlineData("package")]
    [InlineData("xml")]
    [InlineData("json")]
    public void Save_PageForm_PreservesEditableDefinition(string format)
    {
        IReportSerializer serializer = format switch
        {
            "native" => new OmniJsonSerializer(),
            "package" => new OmniPackageSerializer(),
            "xml" => new RepxSerializer(),
            _ => new RepJsonSerializer()
        };
        var form = new PageForm(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII="))
        { Area = PageFormArea.Content };
        form = form with
        {
            Area = PageFormArea.Manual,
            Destinations = PageFormDestination.Preview | PageFormDestination.Print,
            X = new(114),
            Y = new(250),
            Width = new(3540),
            Height = new(5000),
            Expressions = new PageFormExpressions { Visible = "Page.Number > 1", Width = "20 + 5" },
            GuideOpacity = 0.65,
            PreserveAspectRatio = false
        };
        var report = new ReportDefinition("Guide", PageSetup.A4Portrait with { Form = form }, DetailBand.Empty);
        var restored = serializer.LoadFromBytes(serializer.SaveToBytes(report));
        Assert.Equal(form, restored.PageSetup.Form);
        var guide = report with { PageSetup = report.PageSetup with { Form = form with { Destinations = default } } };
        Assert.Equal(guide, serializer.LoadFromBytes(serializer.SaveToBytes(guide)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_RdlFormLoss_ReportsDiagnosticBeforeStrictWrite(bool strict)
    {
        var setup = PageSetup.A4Portrait with { Form = new PageForm(default) };
        var report = new ReportDefinition("Invoice", setup, DetailBand.Empty);
        var exporter = new RdlExporter { StrictMode = strict };
        using var output = new MemoryStream();
        if (strict)
        {
            Assert.Throws<RdlMigrationException>(() => exporter.Save(report, output));
            Assert.Equal(0, output.Length);
        }
        else
        {
            exporter.Save(report, output);
            Assert.True(output.Length > 0);
        }
        Assert.Contains(exporter.Warnings, message => message.Contains("RDL_PAGE_FORM", StringComparison.Ordinal));
    }
}
