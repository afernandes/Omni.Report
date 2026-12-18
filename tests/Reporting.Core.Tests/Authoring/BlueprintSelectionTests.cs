using Reporting.Authoring;
using Reporting.Data;
using Reporting.Paper;
using Xunit;

namespace Reporting.Core.Tests.Authoring;

public sealed class BlueprintSelectionTests
{
    private static readonly DataSourceDefinition Sales = new("Sales", Fields: new([
        new("Store", typeof(string)), new("Month", typeof(string)),
        new("Amount", typeof(decimal?), "Net price"), new("Notes", typeof(string))]));

    private static ReportBlueprint Matrix => ReportBlueprint.Suggest("Sales", ReportTemplate.Matrix, PageSetup.A4Portrait, Sales);

    [Fact]
    public void Suggest_TrailingString_PicksNullableAmountAndKeepsTechnicalNames()
    {
        Assert.Equal("Store", Matrix.Group);
        Assert.Equal("Month", Matrix.Column);
        Assert.Equal("Amount", Matrix.Total);
        Assert.Equal("Net price", BlueprintField.From(Sales)[2].Caption);
        Assert.Empty((Matrix with { Fields = null }).Validate([Sales]));
    }

    [Fact]
    public void Validate_TextMeasure_BlocksSumEvenWithConfirmationAndAcceptsCount()
    {
        var invalid = Matrix with { Total = "Notes", ConfirmNumeric = true };
        var issue = Assert.Single(invalid.Validate([Sales]));
        Assert.Equal("measure.numeric", issue.Code);
        Assert.Equal("Total", issue.Path);
        Assert.Throws<ArgumentException>(() => invalid.Build([Sales]));
        Assert.Empty((invalid with { Count = true }).Validate([Sales]));
    }

    [Fact]
    public void Validate_UnknownCalculatedMeasure_RequiresExplicitConfirmation()
    {
        var schema = Sales with { CalculatedFields = new([new("Adjusted", "Fields.Amount * 2")]) };
        var report = Matrix with { Total = "Adjusted" };
        Assert.True(BlueprintField.From(schema).Last().Calculated);
        Assert.Equal("measure.unknown", Assert.Single(report.Validate([schema])).Code);
        Assert.Empty((report with { ConfirmNumeric = true }).Validate([schema]));
    }

    [Fact]
    public void Retarget_MissingMeasure_PreservesOrderAndRequiresNewChoice()
    {
        var target = new DataSourceDefinition("Orders", Fields: new([
            new("Store"), new("Month"), new("Quantity", typeof(int))]));
        var source = Matrix with { Fields = ["Month", "Store", "Amount"], Filter = "Fields.Amount > 0" };
        var updated = source.Retarget(target, ReportTemplate.Matrix, out var removed);
        Assert.True(removed);
        Assert.Null(updated.Total);
        Assert.Null(updated.Filter);
        Assert.Equal(new[] { "Month", "Store" }, updated.Fields);
        Assert.Equal("measure.required", Assert.Single(updated.Validate([target])).Code);
    }

    [Fact]
    public void Validate_ExcessWidthAndDuplicateGroups_ReportsBothProblems()
    {
        var plan = ReportBlueprint.Suggest("Sales", ReportTemplate.Grouped, PageSetup.A4Portrait, Sales)
            .WithColumns(new("Store", WidthMm: 140), new("Amount", WidthMm: 100))
            .GroupBy(new("Month"), new("Month"));
        var issues = plan.Validate([Sales]);
        Assert.Contains(issues, issue => issue.Code == "width.overflow");
        Assert.Contains(issues, issue => issue.Code == "keys.invalid");
    }

    [Fact]
    public void Validate_EmptyChildSelection_RequiresAnExplicitColumn()
    {
        var master = Sales with { Relations = new([new("Orders", "Sales", "Store", "Lines", "Branch")]) };
        var lines = new DataSourceDefinition("Lines", Fields: new([new("Branch"), new("Item")]));
        var plan = ReportBlueprint.Suggest("Orders", ReportTemplate.MasterDetail, PageSetup.A4Portrait, master)
            .WithItems("Orders");
        Assert.Equal("child.required", Assert.Single(plan.Validate([master, lines])).Code);
    }

    [Fact]
    public void Validate_InvalidMatrix_IdentifiesEachUnsupportedOption()
    {
        var plan = Matrix.WithMatrix([new("Store")], [new("Store")],
            new("Notes", "Text"), new("Amount", "Unsupported", (Reporting.Elements.TablixAggregation)99),
            new("Amount", "Broken format", Format: "N999999999"))
            .ForMaster("Missing", "Orders");
        var issues = plan.Validate([Sales]);
        Assert.Contains(issues, issue => issue.Code == "column.invalid");
        Assert.Contains(issues, issue => issue.Code == "matrix.master");
        Assert.Contains(issues, issue => issue.Code == "measure.numeric" && issue.Path == "Measures[0]");
        Assert.Contains(issues, issue => issue.Code == "measure.title" && issue.Path == "Measures[1]");
        Assert.Contains(issues, issue => issue.Code == "measure.format" && issue.Path == "Measures[2]");
        Assert.Throws<ArgumentException>(() => plan.Build([Sales]));
    }

    [Fact]
    public void Build_AdditionalMatrixFilter_PreservesSourceAndCombinesConditions()
    {
        var source = Sales with { FilterExpression = "Fields.Amount > 2" };
        var plan = Matrix.WithMatrixTotals(false, true) with { Filter = "Fields.Amount < 15" };
        var model = plan.Build([source]);
        Assert.Equal("(Fields.Amount > 2) and (Fields.Amount < 15)", model.DataSources[0].FilterExpression);
        Assert.Equal("Fields.Amount > 2", source.FilterExpression);
        var matrix = Assert.IsType<Reporting.Elements.TablixElement>(Assert.Single(model.Detail.Elements));
        Assert.False(matrix.RowSubtotals);
        Assert.True(matrix.ColumnSubtotals);
        Assert.Null(model.Detail.DataSetName);
    }
}
