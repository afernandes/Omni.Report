using Reporting.Authoring;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Paper;
using Xunit;

namespace Reporting.Core.Tests.Authoring;

public sealed class BlueprintRetargetTests
{
    private static readonly DataSourceDefinition Sales = new("Sales", Fields: new([
        new("Store", typeof(string)), new("Month", typeof(string)), new("Amount", typeof(decimal))]));

    private static ReportBlueprint Matrix => new ReportBlueprint("Sales", ReportTemplate.Matrix,
        PageSetup.A4Portrait, "Sales", Filter: "Fields.Amount > 0", Sort: "Month", Descending: true)
        .WithMatrix([new("Store")], [new("Month")],
            new("Amount", "Revenue", ConfirmNumeric: true),
            new("Amount", "Present", TablixAggregation.Count),
            new(null, "Rows", TablixAggregation.Count))
        .ForMaster("Stores", "StoreSales", "Name");

    [Fact]
    public void Retarget_SameMatrixSource_KeepsMasterAxesMeasuresAndFilter()
    {
        var original = Matrix;
        var result = original.Retarget(Sales, ReportTemplate.Matrix, out var removed);
        Assert.False(removed);
        Assert.Equal("StoreSales", result.Relation);
        Assert.Equal("Stores", result.MasterSource);
        Assert.Equal("Name", result.MasterCaption);
        Assert.Equal("Store", Assert.Single(result.MatrixRows!).Field);
        Assert.Equal("Month", Assert.Single(result.MatrixColumns!).Field);
        Assert.Equal(original.Measures!.ToArray(), result.Measures!.ToArray());
        Assert.Equal(original.Filter, result.Filter);
        Assert.True(result.Descending);
    }

    [Fact]
    public void Retarget_AmountBecomesText_KeepsCountsAndDropsSumAndMasterBinding()
    {
        var target = new DataSourceDefinition("Archive", Fields: new([
            new("Store", typeof(string)), new("Month", typeof(string)), new("Amount", typeof(string))]));
        var result = Matrix.Retarget(target, ReportTemplate.Matrix, out var removed);
        Assert.True(removed);
        Assert.Null(result.Filter);
        Assert.Null(result.MasterSource);
        Assert.Null(result.MasterCaption);
        Assert.Null(result.Relation);
        Assert.Equal(new[] { "Present", "Rows" }, result.Measures!.Select(measure => measure.Title));
        Assert.All(result.Measures!, measure => Assert.False(measure.ConfirmNumeric));
        Assert.Equal("Month", result.Sort);
        Assert.True(result.Descending);
    }

    [Fact]
    public void Retarget_MissingAxisAndAmount_PreservesRowCountAndClearsInvalidSort()
    {
        var target = new DataSourceDefinition("Stores", Fields: new([new("Store", typeof(string))]));
        var result = Matrix.Retarget(target, ReportTemplate.Matrix, out var removed);
        Assert.True(removed);
        Assert.Empty(result.MatrixColumns!);
        Assert.Equal("Rows", Assert.Single(result.Measures!).Title);
        Assert.Null(result.Sort);
        Assert.False(result.Descending);
    }

    [Fact]
    public void Retarget_BlankThenTabular_DropsBindingsAndSuggestsFreshFields()
    {
        var blank = Matrix.Retarget(Sales, ReportTemplate.Blank, out var cleared);
        Assert.True(cleared);
        Assert.Null(blank.Source);
        Assert.Null(blank.Measures);
        var list = blank.Retarget(Sales, ReportTemplate.Tabular, out var removed);
        Assert.False(removed);
        Assert.Equal("Sales", list.Source);
        Assert.Equal(new[] { "Store", "Month", "Amount" }, list.Fields);
    }
}
