using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Metadata;
using Reporting.Parameters;
using Reporting.Paper;
using Reporting.Styling;
using Xunit;

namespace Reporting.Expressions.Tests;

public sealed class LayoutExpressionValidatorTests
{
    private static LayoutExpressionValidator Validator(ReportDefinition? report = null, Dictionary<string, object?>? overrides = null)
        => new(report ?? ReportDefinition.Empty("Orders"), overrides ?? [], new ExpressionCompiler());

    [Fact]
    public void Validate_ImportedParentAndMemberBindings_ReportsBothConflictingPaths()
    {
        var box = new TextBoxElement
        {
            Expression = "1",
            PropertyExpressions = new(new Dictionary<string, string>
            {
                ["Style.Border"] = "1",
                ["Style.Border.Top.Color"] = "'#202020'"
            })
        };
        var report = ReportDefinition.Empty("Edges") with { Detail = DetailBand.Empty with { Elements = new([box]) } };
        var error = Assert.Single(Validator(report).Validate(), error => error.Code == "BindingConflict");
        Assert.Equal(new[] { "Style.Border.Top.Color", "Style.Border" }, error.Chain);
    }

    [Theory]
    [InlineData("Page.Total", ReportEvaluationPhase.Layout, false)]
    [InlineData("Code.Caption([Page.Number])", ReportEvaluationPhase.Layout, false)]
    [InlineData("Sum(1, 'Page')", ReportEvaluationPhase.Layout, false)]
    [InlineData("IIF(true, CountRows('Page'), 1)", ReportEvaluationPhase.Layout, false)]
    [InlineData("Sum(1, 'Report')", ReportEvaluationPhase.Layout, true)]
    [InlineData("CountRows()", ReportEvaluationPhase.PageSetup, false)]
    [InlineData("Fields.Quantity", ReportEvaluationPhase.Preparation, false)]
    [InlineData("TotalPages()", ReportEvaluationPhase.Drawing, true)]
    [InlineData("'Page.Total'", ReportEvaluationPhase.Layout, true)]
    public void Validate_PhaseAndParsedReference_ReportsAvailability(string expression, ReportEvaluationPhase phase, bool valid)
    {
        var error = Validator().Validate("Test.Property", expression, phase);
        Assert.Equal(valid, error is null);
        if (error is not null)
        {
            Assert.Equal("UnavailableReference", error.Code);
            Assert.Equal("Test.Property", error.Property);
            Assert.Equal(phase, error.Phase);
        }
    }

    [Fact]
    public void Validate_VariableAndCalculatedFieldCycle_IncludesWholePath()
    {
        var source = new DataSourceDefinition("Orders", CalculatedFields: EquatableArray.Create(new CalculatedField("Size", "Variables.RowHeight")));
        var report = ReportDefinition.Empty("Orders") with
        {
            Variables = EquatableArray.Create(new ReportVariable("RowHeight", "Fields.Size")),
            DataSources = EquatableArray.Create(source)
        };
        var error = Validator(report).Validate("Detail.Height", "Code.Measure(Variables.RowHeight)", ReportEvaluationPhase.Layout, "Orders");
        Assert.NotNull(error);
        Assert.Equal("Cycle", error.Code);
        Assert.Equal(["Detail.Height", "Variables.RowHeight", "Fields.Orders.Size", "Variables.RowHeight"], error.Chain);
    }

    [Fact]
    public void Validate_SharedAcyclicDependency_AllowsBothBranches()
    {
        var report = ReportDefinition.Empty("Orders") with
        {
            Variables = EquatableArray.Create(new ReportVariable("Width", "Variables.Base + 1"),
                new ReportVariable("Height", "Variables.Base * 2"), new ReportVariable("Base", "10"))
        };
        Assert.Null(Validator(report).Validate("Detail.Height", "Variables.Width + Variables.Height", ReportEvaluationPhase.Layout));
    }

    [Fact]
    public void Validate_ParameterCycleAndHostOverride_UsesActualPreparationContext()
    {
        var report = ReportDefinition.Empty("Orders") with
        {
            Parameters = EquatableArray.Create(
                new ReportParameter("First", typeof(int)) { DefaultValueExpression = "Parameters.Second" },
                new ReportParameter("Second", typeof(int)) { DefaultValueExpression = "Parameters.First" })
        };
        var error = Validator(report).Validate().First();
        Assert.Equal("Cycle", error.Code);
        Assert.Equal(["Parameters.First", "Parameters.Second", "Parameters.First"], error.Chain);
        Assert.Empty(Validator(report, new() { ["First"] = 7 }).Validate());
        Assert.Equal("UnavailableReference", Validator(report, new() { ["Second"] = 7 }).Validate().First().Code);
    }

    [Fact]
    public void Validate_PageSetupAndPreparation_UseCatalogPhases()
    {
        Assert.Equal(ReportEvaluationPhase.PageSetup, ReportPropertyPath.Find(typeof(PageSetup), "Margins")!.Phase);
        Assert.Equal(ReportEvaluationPhase.Preparation, ReportPropertyPath.Find(typeof(ReportParameter), "DefaultValueExpression")!.Phase);
    }

    [Fact]
    public void Validate_FixedAndGrowingText_OnlyMeasurementRejectsFinalPageCount()
    {
        var box = new TextBoxElement { Name = "Caption", Expression = "Page {Page.Number} of {Page.Total}" };
        var report = ReportDefinition.Empty("Test");
        var basis = report.Detail;
        ReportDefinition WithBox(TextBoxElement text) => report with { Detail = basis with { Elements = EquatableArray.Create<ReportElement>(text) } };
        Assert.Empty(Validator(WithBox(box)).Validate());
        var error = Assert.Single(Validator(WithBox(box with { CanGrow = true })).Validate());
        Assert.Equal("Caption.Expression", error.Property);
        Assert.Equal(ReportEvaluationPhase.Layout, error.Phase);
    }

    [Fact]
    public void Validate_MutuallyReferencingNamedText_ReportsCycleBeforeForwardReference()
    {
        var report = ReportDefinition.Empty("Test");
        var elements = EquatableArray.Create<ReportElement>(
            new TextBoxElement { Name = "First", Expression = "{ReportItems.Second}" },
            new TextBoxElement { Name = "Second", Expression = "{ReportItems.First}" });
        var errors = Validator(report with { Detail = report.Detail with { Elements = elements } }).Validate().ToArray();
        Assert.Equal(2, errors.Length);
        Assert.All(errors, error => Assert.Equal("Cycle", error.Code));
    }

    [Theory]
    [InlineData("Sum(Fields.Quantity)", true)]
    [InlineData("Sum(Fields.Quantity) + Fields.Quantity", false)]
    public void Validate_ReportVariable_DistinguishesAggregateInputFromActiveRow(string formula, bool valid)
    {
        var report = ReportDefinition.Empty("Test") with
        {
            Variables = EquatableArray.Create(new ReportVariable("Reserved", formula, VariableScope.Report))
        };
        var error = Validator(report).Validate("Detail.Height", "Variables.Reserved", ReportEvaluationPhase.Layout);
        Assert.Equal(valid, error is null);
        if (error is not null) Assert.Equal(ReportEvaluationPhase.ReportData, error.Phase);
    }

    [Theory]
    [InlineData("Report", true)]
    [InlineData("Page", false)]
    public void Validate_ParameterAggregateScope_UsesSuppliedValue(string scope, bool valid)
    {
        var report = ReportDefinition.Empty("Test") with { Parameters = EquatableArray.Create(new ReportParameter("Scope", typeof(string))) };
        var validator = Validator(report, new() { ["Scope"] = scope });
        Assert.Equal(valid, validator.Validate("Detail.Height", "CountRows(Parameters.Scope)", ReportEvaluationPhase.Layout) is null);
    }

    [Fact]
    public void Validate_ForwardCalculatedField_IdentifiesUnavailableSourceMember()
    {
        var source = new DataSourceDefinition("Lines", CalculatedFields: EquatableArray.Create(
            new CalculatedField("First", "Fields.Second"), new CalculatedField("Second", "10")));
        var report = ReportDefinition.Empty("Test") with { DataSources = EquatableArray.Create(source) };
        var error = Validator(report).Validate("Detail.Height", "Fields.Lines.First", ReportEvaluationPhase.Layout);
        Assert.NotNull(error);
        Assert.Equal("UnavailableReference", error.Code);
        Assert.Equal(["Detail.Height", "Fields.Lines.First", "Fields.Lines.Second"], error.Chain);
    }

    [Fact]
    public void Validate_OuterGroupHeader_DoesNotResolveInnerGroupVariable()
    {
        var header = ReportBand.Empty(BandKind.GroupHeader) with
        {
            PropertyExpressions = EquatableDictionary<string, string>.Empty.SetItem("Visible", "Variables.InnerOnly")
        };
        var report = ReportDefinition.Empty("Test") with { Groups = EquatableArray.Create(
            new GroupBand("Outer", "1", Header: header),
            new GroupBand("Inner", "2", Variables: EquatableArray.Create(new ReportVariable("InnerOnly", "true")))) };
        var error = Assert.Single(Validator(report).Validate());
        Assert.Equal("GroupHeader[Outer].Visible", error.Property);
        Assert.Equal("UnavailableReference", error.Code);
    }

    [Fact]
    public void Validate_NestedShape_DistinguishesDrawingAndGeometry()
    {
        var shape = new EllipseElement
        {
            Name = "Badge",
            PropertyExpressions = EquatableDictionary<string, string>.Empty
                .SetItem("FillColor", "IIF(Page.Total = 1, '#FFFFFF', '#000000')")
                .SetItem("Bounds.Width", "Page.Total * 10")
        };
        var report = ReportDefinition.Empty("Test");
        var container = new RectangleElement { Children = EquatableArray.Create<ReportElement>(shape) };
        report = report with { Detail = report.Detail with { Elements = EquatableArray.Create<ReportElement>(container) } };
        var error = Assert.Single(Validator(report).Validate());
        Assert.Equal("Badge.Bounds.Width", error.Property);
        Assert.Equal(ReportEvaluationPhase.Layout, error.Phase);
    }

    [Fact]
    public void Validate_UnreferencedVariableCycle_ReturnsDeclarationPath()
    {
        var report = ReportDefinition.Empty("Test") with
        {
            Variables = EquatableArray.Create(new ReportVariable("A", "Variables.B"), new ReportVariable("B", "Variables.A"))
        };
        var error = Validator(report).Validate().First();
        Assert.Equal("Cycle", error.Code);
        Assert.Equal(["Variables.A", "Variables.B", "Variables.A"], error.Chain);
    }

    [Fact]
    public void Validate_ConditionalFormattingOnGrowingText_OnlySizeChangingRuleRequiresLayout()
    {
        var box = new TextBoxElement
        {
            Name = "Notes", Expression = "Fields.Notes", CanGrow = true,
            ConditionalFormats = EquatableArray.Create(
                new ConditionalFormat("Page.Total > 1", new Style(ForeColor: Color.Blue)),
                new ConditionalFormat("Page.Total > 1", new Style(Font: new Font("Arial", 14))))
        };
        var report = ReportDefinition.Empty("Notes");
        var error = Assert.Single(Validator(report with { Detail = report.Detail with { Elements = EquatableArray.Create<ReportElement>(box) } }).Validate());
        Assert.Equal("Notes.ConditionalFormats[1].Condition", error.Property);
        Assert.Equal(ReportEvaluationPhase.Layout, error.Phase);
    }
}
