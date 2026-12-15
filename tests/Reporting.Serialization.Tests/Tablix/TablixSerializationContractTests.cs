using System.Text.Json.Nodes;
using System.Xml.Linq;
using Reporting.Elements;
using Reporting.Geometry;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class TablixSerializationContractTests
{
    private static byte[] Fixture(string extension) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Tablix", "Fixtures", $"Sales.{extension}"));

    [Fact]
    public void LoadFromBytes_ReferenceMatrix_PreservesBothNativeContracts()
    {
        var xml = new RepxSerializer();
        var json = new RepJsonSerializer();
        var repx = Fixture("repx");
        var repjson = Fixture("repjson");
        var fromXml = xml.LoadFromBytes(repx);
        var fromJson = json.LoadFromBytes(repjson);

        Assert.Equal(fromXml, fromJson);
        var matrix = Assert.IsType<TablixElement>(Assert.Single(fromXml.Detail.Elements));
        Assert.Equal("StoreSales", matrix.MasterRelation);
        Assert.True(matrix.RowGroups[0].SortDescending);
        Assert.False(matrix.RepeatColumnHeaders);
        Assert.True(matrix.KeepTogether);
        Assert.Equal(Unit.FromMm(12), matrix.MinColumnWidth);
        Assert.Equal(new[] { "Revenue", "Units" }, matrix.GetMeasureCells().Select(c => c.MeasureTitle));
        Assert.Equal("C2", matrix.GetMeasureCells()[0].Content!.Style.Format);

        using var expected = new MemoryStream(repx);
        using var actual = new MemoryStream(xml.SaveToBytes(fromJson));
        Assert.True(XNode.DeepEquals(XDocument.Load(expected), XDocument.Load(actual)));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(repjson), JsonNode.Parse(json.SaveToBytes(fromXml))));
    }

    [Theory]
    [InlineData(true, "stacked, merged or non-measure cells")]
    [InlineData(false, "dynamic groups on both axes")]
    public void Save_LossyMatrix_ReportsRelationBeforeLayoutAndRejectsStrictWrite(bool grouped, string issue)
    {
        using var input = new MemoryStream(Fixture("repx"));
        var xml = XDocument.Load(input);
        if (grouped)
        {
            xml.Descendants("Cell").First(c => c.Attribute("MeasureTitle") != null).SetAttributeValue("RowSpan", 2);
        }
        else
        {
            xml.Descendants("ColumnGroups").Remove();
        }

        using var source = new MemoryStream();
        xml.Save(source);
        var report = new RepxSerializer().LoadFromBytes(source.ToArray());
        var exporter = new RdlExporter();
        Assert.NotEmpty(exporter.SaveToBytes(report));
        var warnings = exporter.Warnings.ToList();
        var relation = warnings.FindIndex(w => w.StartsWith("RDL_MATRIX_RELATION", StringComparison.Ordinal));
        Assert.True(relation >= 0);
        Assert.Contains(issue, warnings[relation + 1]);

        using var destination = new MemoryStream();
        var strict = new RdlExporter { StrictMode = true };
        var error = Assert.Throws<RdlMigrationException>(() => strict.Save(report, destination));
        Assert.Equal(warnings, error.Diagnostics);
        Assert.Equal(0, destination.Length);
    }
}
