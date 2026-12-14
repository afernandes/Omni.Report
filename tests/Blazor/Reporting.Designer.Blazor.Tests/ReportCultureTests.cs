using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout.Primitives;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ReportCultureTests
{
    [Theory]
    [InlineData("pt-BR", "")]
    [InlineData("en-US", "")]
    [InlineData("pt-BR", "en-US")]
    [InlineData("en-US", "pt-BR")]
    [InlineData("en-US", null)]
    public async Task Culture_DesignerRoundTrip_PreservesFormattingAcrossHosts(string host, string? name)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(host);
            var builder = ReportBuilder.Create("Orders");
            if (name is not null)
                builder.Culture(CultureInfo.GetCultureInfo(name));

            var row = new { Price = 1234.56m, Ordered = new DateTime(2026, 12, 13) };
            var report = builder.DataSource("Orders", new[] { row })
                .DetailDataSet("Orders")
                .Detail(b => b.Height(10)
                    .Text("{Fields.Price:N2}").Bounds(0, 0, 50, 6)
                    .Text("{Fields.Ordered:D}").Bounds(50, 0, 100, 6))
                .Build();
            var expected = CultureInfo.GetCultureInfo(name ?? "pt-BR");
            var xml = new RepxSerializer();
            var json = new RepJsonSerializer();
            foreach (var definition in new[]
            {
                report.Definition,
                xml.LoadFromBytes(xml.SaveToBytes(report.Definition)),
                json.LoadFromBytes(json.SaveToBytes(report.Definition))
            })
            {
                var state = new DesignerState();
                state.LoadDefinition(definition);
                var edited = state.BuildDefinition();
                Assert.Equal(name is not null, edited.Metadata.TryGetValue("Language", out var language));
                Assert.Equal(name, language);
                var pages = await new Report(edited, report.DataSources).PaginateAsync();
                var texts = Assert.Single(pages.Pages).Primitives.OfType<DrawTextPrimitive>().Select(t => t.Text);
                Assert.Equal([row.Price.ToString("N2", expected), row.Ordered.ToString("D", expected)], texts);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Save_InvariantCulture_ReportsLossAndRejectsStrictRdl()
    {
        var report = ReportBuilder.Create("Orders").Culture(CultureInfo.InvariantCulture)
            .Detail(b => b.Height(10)).Build();
        var exporter = new RdlExporter();
        exporter.SaveToBytes(report.Definition);
        Assert.Contains(exporter.Warnings, warning => warning.Contains("invariant culture"));
        var strict = new RdlExporter { StrictMode = true };
        Assert.Throws<RdlMigrationException>(() => strict.SaveToBytes(report.Definition));
    }

    [Fact]
    public void Language_EmptyName_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ReportBuilder.Create("Orders").Language(""));
    }
}
