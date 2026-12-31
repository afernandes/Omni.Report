using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private ElementViewModel? _ruleTarget;
    private ConditionalFormatRule? _formulaRule;
    private BandViewModel? _ruleBand;
    private bool IsMeasureRule => _ruleTarget?.CellOwner is { TablixIsMatrix: true } owner &&
        owner.MatrixMeasures.Any(cell => cell.Content == _ruleTarget.CellSource);
    private string? RuleSource => _ruleBand is not null ? SourceForBand(_ruleBand) : SourceFor(_ruleTarget?.CellOwner ?? _ruleTarget, _ruleTarget?.CellOwner is not null);

    private IReadOnlyList<string> RuleOperands => IsMeasureRule ? ["Value"] :
        State.DataSources.Where(ds => ds.Name == RuleSource)
            .SelectMany(ds => ds.Fields.Select(field => "Fields." + field.Name))
            .Append("RowNumber()").Append("RowNumber() % 2").ToArray();

    private void OpenBandRules(BandViewModel band) => _ruleBand = band;

    private void OpenRules(ElementViewModel element)
    {
        _ruleTarget = element;
        StateHasChanged();
    }

    private void CloseRules()
    {
        _formulaRule = null;
        _ruleTarget = null;
        _ruleBand = null;
    }

    private void EditRuleFormula(ConditionalFormatRule rule) => _formulaRule = rule;

    private void ApplyRuleFormula(string value)
    {
        if (_formulaRule is not null) _formulaRule.Condition = value;
        _formulaRule = null;
    }

    private string? ValidateRule(string expression) => string.IsNullOrWhiteSpace(expression)
        ? T("Enter a condition.")
        : ExpressionValidator.Validate(expression, State.DataSources, State.Parameters, T, true, RuleSource, ActiveFunctions, IsMeasureRule);

    private async Task<ExpressionTestResult> TestRuleFormulaAsync(string expression, int record, CancellationToken token)
    {
        var result = await TestRulesAsync([new ConditionalFormat(expression, Style.Default)], record, token);
        return result with { Value = result.EffectiveStyle is null ? null : (result.MatchedRules.Count > 0).ToString() };
    }

    private string PrepareRuleProbe(ReportDefinitionViewModel copy)
    {
        if (_ruleBand is { } band)
        {
            // An empty, zero-size label observes the band's actual row without changing its extent.
            var section = copy.Bands[State.Report.Bands.IndexOf(band)];
            section.ConditionalFormats = default;
            var marker = ElementViewModel.FromElement(new LabelElement
            {
                Text = string.Empty,
                Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.Zero, Unit.Zero),
                Style = new Style(BackgroundColor: band.BackgroundColor)
            });
            marker.SetPropertyExpression("Style.BackgroundColor", band.PropertyExpressions.GetValueOrDefault("BackgroundColor"));
            section.AddElement(marker);
            return marker.Id;
        }
        var target = _ruleTarget ?? throw new InvalidOperationException(T("Select an element to test its expression."));
        var owner = copy.AllElements().Single(item => item.Id == (target.CellOwner ?? target).Id);
        if (target.CellOwner is null)
        {
            owner.ConditionalFormats.Clear();
            return owner.Id;
        }
        var table = (TablixElement)owner.ToElement();
        var id = target.CellSource!.Id;
        owner.LoadFrom(table with
        {
            Cells = new(table.Cells.Select(cell => cell.Content is { } content && content.Id == id
                ? cell with { Content = content with { ConditionalFormats = default } } : cell))
        });
        return id;
    }

    private async Task<ExpressionTestResult> TestRulesAsync(IReadOnlyList<ConditionalFormat> rules, int record, CancellationToken token)
    {
        var copy = ReportDefinitionViewModel.FromDefinition(PreviewDefinition());
        var targetId = PrepareRuleProbe(copy);
        var definition = copy.Build(State.DataSources, State.Relations, State.Parameters, State.Variables);
        using var scripts = OpenScriptRun(definition, token);
        var request = new PaginationRequest
        {
            Language = PreviewContentLanguage,
            Definition = definition,
            DataSources = BuildRuntimeRegistry(),
            Parameters = CoerceParameterValues(),
            ScriptRun = scripts,
            ReportScriptResolver = ScriptResolver(definition, scripts),
            Functions = ActiveFunctions,
            Limits = PreviewLimits
        };
        var paginator = new ReportPaginator
        {
            MapShapes = Services.GetService(typeof(Reporting.Maps.MapShapeCatalog)) as Reporting.Maps.MapShapeCatalog
        };
        return await paginator.TestConditionalFormatsAsync(request, targetId, rules, record, token);
    }
}
