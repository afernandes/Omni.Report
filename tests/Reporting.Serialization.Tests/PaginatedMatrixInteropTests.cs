using System.Text;
using System.Xml.Linq;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class PaginatedMatrixInteropTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Reopen_NativeMatrix_PreservesEveryPage(bool byStore, bool json)
    {
        var report = Sample24_PaginatedSalesMatrix.Build(byStore);
        IReportSerializer serializer = json ? new RepJsonSerializer() : new RepxSerializer();
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(report.Definition));
        Assert.Equal(report.Definition, reopened);
        await CheckPages(report, reopened);
    }

    [Fact]
    public async Task Reopen_ConsolidatedRdl_PreservesTilesMeasuresAndTotals()
    {
        var report = Sample24_PaginatedSalesMatrix.Build(byStore: false);
        var rdl = new RdlExporter { StrictMode = true };
        byte[] bytes = rdl.SaveToBytes(report.Definition);
        var xml = XDocument.Load(new MemoryStream(bytes));
        var table = Assert.Single(xml.Descendants(), e => e.Name.LocalName == "Tablix");
        var ns = table.Name.Namespace;
        Assert.Equal("Sales", table.Element(ns + "DataSetName")?.Value);
        Assert.Equal("true", table.Element(ns + "RepeatColumnHeaders")?.Value);
        Assert.Equal("true", table.Element(ns + "RepeatRowHeaders")?.Value);
        var reopened = rdl.LoadFromBytes(bytes);
        var matrix = Assert.IsType<TablixElement>(Assert.Single(reopened.ReportHeader!.Elements));
        Assert.Equal(new[] { "Amount", "Qty" }, matrix.GetMeasureCells().Select(c => c.MeasureTitle));
        Assert.True(matrix.RowSubtotals && matrix.ColumnSubtotals);
        Assert.Equal(Assert.IsType<TablixElement>(report.Definition.Detail.Elements[0]).MinColumnWidth, matrix.MinColumnWidth);
        await CheckPages(report, reopened);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_RepeatingDetail_IdentifiesEachScopeLossBeforeWriting(bool linked)
    {
        var definition = Sample24_PaginatedSalesMatrix.Build(byStore: true).Definition;
        if (!linked)
        {
            var elements = definition.Detail.Elements.Select(e => e is TablixElement t ? t with { MasterRelation = null } : e);
            definition = definition with { Detail = definition.Detail with { Elements = new(elements) } };
        }
        var normal = new RdlExporter();
        Assert.NotEmpty(normal.SaveToBytes(definition));
        Assert.Contains(normal.Warnings, w => w.StartsWith("RDL_DETAIL_SCOPE") && w.Contains("Stores"));
        Assert.Equal(linked, normal.Warnings.Any(w => w.StartsWith("RDL_MATRIX_RELATION") && w.Contains("StoreSales")));
        Assert.Contains(normal.Warnings, w => w.StartsWith("RDL_FOOTER_SCOPE"));

        using var output = new MemoryStream();
        output.WriteByte(42);
        var strict = new RdlExporter { StrictMode = true };
        var error = Assert.Throws<RdlMigrationException>(() => strict.Save(definition, output));
        Assert.Equal(normal.Warnings, error.Diagnostics);
        Assert.Equal(new byte[] { 42 }, output.ToArray());
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("0", false)]
    [InlineData("true", true)]
    public void Load_StandardRdlMatrix_ReadsNativePaginationFlags(string? repeat, bool expected)
    {
        var source = Sample24_PaginatedSalesMatrix.Build(false);
        var exporter = new RdlExporter();
        var xml = XDocument.Load(new MemoryStream(exporter.SaveToBytes(source.Definition)));
        var ns = xml.Root!.Name.Namespace;
        xml.Descendants(ns + "CustomProperties").Remove();
        var matrix = xml.Descendants(ns + "Tablix").Single();
        matrix.SetAttributeValue("Name", "SalesMatrix");
        matrix.SetElementValue(ns + "RepeatColumnHeaders", repeat);
        matrix.SetElementValue(ns + "KeepTogether", "1");
        var imported = exporter.LoadFromBytes(Encoding.UTF8.GetBytes(xml.ToString()));
        var table = Assert.IsType<TablixElement>(Assert.Single(imported.ReportHeader!.Elements));
        Assert.Equal(expected, table.RepeatColumnHeaders);
        Assert.True(table.KeepTogether);
    }

    [Fact]
    public async Task Load_LegacyOmniRdlWithoutNativeFlags_KeepsRepeatingHeaders()
    {
        var report = Sample24_PaginatedSalesMatrix.Build(false);
        var serializer = new RdlExporter { StrictMode = true };
        var xml = XDocument.Load(new MemoryStream(serializer.SaveToBytes(report.Definition)));
        var table = xml.Descendants(xml.Root!.Name.Namespace + "Tablix").Single();
        table.Element(table.Name.Namespace + "RepeatColumnHeaders")!.Remove();
        table.Element(table.Name.Namespace + "RepeatRowHeaders")!.Remove();
        await CheckPages(report, serializer.LoadFromBytes(Encoding.UTF8.GetBytes(xml.ToString())));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Load_ArchivedProductCatalog_PreservesItsDataGrid(bool json)
    {
        var sample = Sample13_TabelaProdutos.Build();
        IReportSerializer serializer = json ? new RepJsonSerializer() : new RepxSerializer();
        var definition = serializer.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Legacy", "13-tabela-produtos" + serializer.FileExtension));
        var actual = await new Report(definition, sample.DataSources).PaginateAsync();
        var expected = await sample.PaginateAsync();
        var catalog = Assert.Single(definition.ReportHeader!.Elements.OfType<TablixElement>());
        Assert.Null(catalog.MasterRelation);
        var current = Assert.Single(sample.Definition.ReportHeader!.Elements.OfType<TablixElement>());
        static IEnumerable<string> GridText(RenderedReport report, string id) => report.Pages.SelectMany(p => p.Primitives)
            .OfType<DrawTextPrimitive>().Where(t => t.SourceElementId == id).Select(t => t.Text);
        var cells = GridText(actual, catalog.Id).ToArray();
        Assert.True(cells.Length > 5);
        Assert.Equal(GridText(expected, current.Id), cells);
    }

    [Fact]
    public void Save_ImplicitChildDataset_PreservesSalesWhenMasterScopeIsLost()
    {
        var definition = Sample24_PaginatedSalesMatrix.Build(true).Definition;
        var elements = definition.Detail.Elements.Select(e => e is TablixElement t ? t with { Name = "LinkedSales", DataSetName = null } : e);
        var source = definition with { Detail = definition.Detail with { Elements = new(elements) } };
        var rdl = new RdlExporter();
        var xml = XDocument.Load(new MemoryStream(rdl.SaveToBytes(source)));
        var table = Assert.Single(xml.Descendants(), e => e.Name.LocalName == "Tablix" && (string?)e.Attribute("Name") == "LinkedSales");
        Assert.Equal("Sales", table.Element(table.Name.Namespace + "DataSetName")?.Value);
        Assert.Contains(rdl.Warnings, message => message.StartsWith("RDL_MATRIX_RELATION"));
    }

    [Theory]
    [InlineData(true, "RDL_NESTED_SCOPE")]
    [InlineData(false, "RDL_MATRIX_ROW_HEADERS")]
    public void Load_UnrepresentableScope_ReportsLossAndRejectsStrictImport(bool nested, string code)
    {
        var exporter = new RdlExporter();
        var xml = XDocument.Load(new MemoryStream(exporter.SaveToBytes(Sample24_PaginatedSalesMatrix.Build(false).Definition)));
        var ns = xml.Root!.Name.Namespace;
        var table = xml.Descendants(ns + "Tablix").Single();
        if (nested)
        {
            var child = new XElement(table);
            child.SetAttributeValue("Name", "NestedSales");
            table.Element(ns + "TablixBody")!.Descendants(ns + "CellContents").First().ReplaceNodes(child);
        }
        else
        {
            table.SetElementValue(ns + "RepeatRowHeaders", "false");
        }
        var bytes = Encoding.UTF8.GetBytes(xml.ToString());
        Assert.Contains(code, exporter.LoadFromBytes(bytes).Metadata["ImportWarnings"]);
        var strict = new RdlExporter { StrictMode = true };
        var failure = Assert.Throws<RdlMigrationException>(() => strict.LoadFromBytes(bytes));
        Assert.Contains(failure.Diagnostics, warning => warning.StartsWith(code));
    }

    private static async Task CheckPages(Report original, ReportDefinition reopened)
    {
        var expected = await original.PaginateAsync();
        var actual = await new Report(reopened, original.DataSources).PaginateAsync();
        Assert.Empty(actual.Diagnostics);
        Assert.Equal(expected.PageCount, actual.PageCount);
        for (int i = 0; i < expected.PageCount; i++)
        {
            Assert.Equal(Cells(expected.Pages[i]), Cells(actual.Pages[i]));
        }

        static IEnumerable<(string, object?, Reporting.Geometry.Rectangle)> Cells(RenderedPage page) =>
            page.Primitives.OfType<DrawTextPrimitive>().Select(p => (p.Text, p.SemanticValue, p.Bounds));
    }
}
