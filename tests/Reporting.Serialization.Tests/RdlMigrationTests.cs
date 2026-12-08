using System.Text;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class RdlMigrationTests
{
    private static string Report(string op, string values)
        => $"""
            <Report><DataSets><DataSet Name="Orders"><Filters><Filter>
              <FilterExpression>=Fields!Amount.Value</FilterExpression><Operator>{op}</Operator>
              <FilterValues>{values}</FilterValues>
            </Filter></Filters></DataSet></DataSets></Report>
            """;

    [Theory]
    [InlineData("BottomPercent", "<FilterValue>5</FilterValue>")]
    [InlineData("In", "")]
    [InlineData("In", "<FilterValue/>")]
    [InlineData("TopN", "<FilterValue>=Fields!Count.Value</FilterValue>")]
    [InlineData("Equal", "<FilterValue>1</FilterValue><FilterValue>2</FilterValue>")]
    [InlineData("Between", "<FilterValue>5</FilterValue>")]
    [InlineData("TopN", "<FilterValue>-1</FilterValue>")]
    [InlineData("TopN", "<FilterValue>=1.5</FilterValue>")]
    public void ImportXml_InvalidFilter_WarnsByDefaultAndRejectsInStrictMode(string op, string values)
    {
        var xml = Report(op, values);
        var report = new RdlImporter().ImportXml(xml);
        Assert.Null(report.DataSources[0].FilterExpression);
        var warning = report.Metadata["ImportWarnings"];
        Assert.Contains("Orders", warning);
        Assert.Contains(op, warning);
        Assert.Contains("Amount", warning);
        var importer = new RdlImporter { StrictMode = true };
        var error = Assert.Throws<RdlMigrationException>(() => importer.ImportXml(xml));
        Assert.Equal(warning, Assert.Single(error.Diagnostics));
        Assert.False(importer.ImportXml("<Report/>").Metadata.ContainsKey("ImportWarnings"));
    }

    [Fact]
    public void Load_RegionAndGroupFilters_ReportsBothScopesWithoutChangingTheDataSet()
    {
        var xml = """
            <Report><DataSets><DataSet Name="Orders"/></DataSets>
              <Body><ReportItems><Tablix Name="Table"><DataSetName>Orders</DataSetName>
                <Filters/><TablixRowHierarchy><TablixMembers><TablixMember>
                  <Group Name="Customer"><Filters/></Group>
                </TablixMember></TablixMembers></TablixRowHierarchy>
              </Tablix></ReportItems></Body></Report>
            """;
        Assert.Null(new RdlImporter().ImportXml(xml).DataSources[0].FilterExpression);
        var error = Assert.Throws<RdlMigrationException>(() =>
            new RdlExporter { StrictMode = true }.LoadFromBytes(Encoding.UTF8.GetBytes(xml)));
        Assert.Contains(error.Diagnostics, d => d.Contains("Tablix 'Table'"));
        Assert.Contains(error.Diagnostics, d => d.Contains("Group 'Customer'"));
    }

    [Theory]
    [InlineData("Equal", "<FilterValue DataType='String'>007</FilterValue>")]
    [InlineData("Equal", "<FilterValue>007</FilterValue>")]
    [InlineData("In", "<FilterValue>x</FilterValue><FilterValue>=Parameters!Choices.Value</FilterValue>")]
    [InlineData("Between", "<FilterValue>1</FilterValue><FilterValue>2</FilterValue>")]
    [InlineData("TopN", "<FilterValue>=Parameters!Limit.Value</FilterValue>")]
    public void Save_ImportedFilter_RetainsOperatorAndValuesThroughNativeFormats(string op, string values)
    {
        var report = new RdlImporter { StrictMode = true }.ImportXml(Report(op, values));
        var expected = report.DataSources[0].FilterExpression;
        Assert.NotNull(expected);
        foreach (var serializer in new IReportSerializer[]
            { new RepxSerializer(), new RepJsonSerializer(), new RdlExporter { StrictMode = true } })
        {
            report = serializer.LoadFromBytes(serializer.SaveToBytes(report));
            Assert.Equal(expected, report.DataSources[0].FilterExpression);
        }
    }

    [Fact]
    public void SaveToFile_PriorImportLoss_DoesNotTruncateTheExistingFile()
    {
        var report = new RdlImporter().ImportXml(Report("BottomN", "<FilterValue>2</FilterValue>"));
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "original");
            var exporter = new RdlExporter { StrictMode = true };
            Assert.Throws<RdlMigrationException>(() => exporter.SaveToFile(report, path));
            Assert.Equal("original", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_EditedFilter_RejectsStaleMetadataBeforeWritingToStream()
    {
        var report = new RdlImporter().ImportXml(Report("TopN", "<FilterValue>2</FilterValue>"));
        var edited = report with { DataSources = new([report.DataSources[0] with { FilterExpression = "Fields.Amount > 10" }]) };
        using var stream = new MemoryStream();
        stream.WriteByte(42);
        var exporter = new RdlExporter { StrictMode = true };
        Assert.Throws<RdlMigrationException>(() => exporter.Save(edited, stream));
        Assert.Equal(new byte[] { 42 }, stream.ToArray());
        Assert.Contains(exporter.Warnings, d => d.Contains("Orders"));
    }
}
