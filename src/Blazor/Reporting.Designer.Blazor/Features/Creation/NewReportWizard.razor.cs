using Microsoft.AspNetCore.Components;
using Reporting.Authoring;
using Reporting.Data;
using Reporting.Designer.Blazor.Services;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Layout.Analysis;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Viewer.Blazor;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class NewReportWizard
{
    [Parameter, EditorRequired] public ReportDefinition Schema { get; set; } = default!;
    [Parameter, EditorRequired] public Func<WizardPreviewRequest, CancellationToken, Task<PreparedReport>> Prepare { get; set; } = default!;
    [Parameter] public EventCallback<ReportDefinition> Create { get; set; }
    [Parameter] public EventCallback Cancel { get; set; }
    [Parameter] public bool AllowAddSource { get; set; } = true;
    [Parameter] public string Theme { get; set; } = "vs";

    [Parameter] public Reporting.Expressions.ExpressionFunctionRegistry? Functions { get; set; }

    private bool _filterOpen;
    private readonly Dictionary<string, WizardMatrixOptions> _matrices = [];
    private WizardMatrixOptions Matrix => _matrices[_data.Source!.Name];
    private readonly WizardListOptions _list = new();
    private bool IsList => _template is ReportTemplate.Grouped or ReportTemplate.Tabular or ReportTemplate.MasterDetail;

    private void RefreshList()
    {
        if (IsList || _template == ReportTemplate.Invoice)
        {
            var previous = _list.Link;
            _list.Select(_data, _schema, _template);
            if (LinkedInvoice && (previous != _list.Link || _business.ItemAmount is null))
            {
                _business.ItemAmount = _list.ChildFields.LastOrDefault(field => field.IsNumeric && _list.Items.ContainsKey(field.Name))?.Name;
                _business.ConfirmAmount = false;
            }
        }
        ClearIssues();
    }

    private void ApplyStock()
    {
        _paper = "A4";
        _landscape = false;
        ClearIssues();
    }

    private void ApplyFilter(string expression)
    {
        _data.Filter = expression;
        _filterOpen = false;
        ClearIssues();
    }

    private WizardDataSelection _data = new();
    private ReportDefinition _schema = default!;
    private ViewModels.DesignerDataSource? _editing;
    private IReadOnlyList<BlueprintIssue> _diagnostics = [];
    private bool _creating;

    private readonly ReportViewerOptions _options = new() { ShowPrint = false, ShowExport = false, InitialZoomMode = ReportViewerZoomMode.FitPage };
    private readonly PaperSize[] _papers = [PaperSize.A4, PaperSize.A5, PaperSize.Letter, PaperSize.Legal];
    private int _step;
    private string _name = "";
    private string? _error;
    private ReportTemplate _template;
    private string _title = "";
    private ReportDefinition? _custom;
    private IReportWizard? _wizard;
    private string? _choiceId;
    private readonly Dictionary<string, string> _optionValues = new(StringComparer.Ordinal);
    private bool Compatible => _wizard is null || _wizard.AcceptsSelection(_data.Fields, _data.Selected);
    private string _accent = "#234e79";
    private string _paper = "A4";
    private bool _landscape;
    private readonly WizardBusinessOptions _business = new();
    private bool Business => _template is ReportTemplate.Labels or ReportTemplate.Thermal or ReportTemplate.Invoice;
    private bool LinkedInvoice => _template == ReportTemplate.Invoice && !string.IsNullOrEmpty(_data.Relation);
    private PageSetup Paper => new(_papers.First(p => p.Name == _paper),
        _landscape ? Orientation.Landscape : Orientation.Portrait, Thickness.Uniform(Unit.FromMm(10)));

    private ReportDefinition? _draft;
    private PreparedReport? _preview;
    private CancellationTokenSource? _request;
    private IReadOnlyList<ReportIssue> _issues = [];
    private bool NeedsData => _custom is null && _template != ReportTemplate.Blank;
    private bool Busy => _business.Uploading || _request is not null || _creating;
    private bool HasFields => Compatible && _data.Source is not null && (_template == ReportTemplate.Matrix
        ? _data.Fields.Count > 0 : _data.Selected.Count > 0);

    protected override void OnInitialized() => _schema = Schema;

    private void SelectSource(string name)
    {
        _data.Select(_schema.DataSources.First(source => source.Name == name), _template);
        if (_template == ReportTemplate.Matrix && !_matrices.ContainsKey(name))
            _matrices.Add(name, new WizardMatrixOptions(_schema, _data.Source!));
        RefreshList();
    }

    private void Pick(CreationChoice choice)
    {
        var preserve = _choiceId == choice.Id;
        try
        {
            _custom = choice.Model?.Create();
        }
        catch (Exception)
        {
            _error = "Could not create the report.";
            return;
        }
        _choiceId = choice.Id;
        _template = choice.Kind;
        _title = choice.Origin is null ? T(choice.Title) : $"{T(choice.Title)} · {T(choice.Origin)}";
        _wizard = choice.Wizard;
        if (!preserve)
        {
            _optionValues.Clear();
            foreach (var option in _wizard?.Options ?? [])
                _optionValues.Add(option.Key, option.DefaultValue);
        }
        if (!preserve || _name.Length == 0)
            _name = T(choice.Kind == ReportTemplate.Blank && choice.Model is null ? "New report" : choice.Title);
        if (NeedsData && (_data.Source ?? _schema.DataSources.FirstOrDefault()) is { } source)
            SelectSource(source.Name);
        _step = 1;
        ClearIssues();
    }

    private void AddSource()
    {
        if (!AllowAddSource) return;
        int number = 1;
        while (_schema.DataSources.Any(s => s.Name.Equals($"DataSource{number}", StringComparison.OrdinalIgnoreCase)))
            number++;
        _editing = new($"DataSource{number}", [new("Field1", ViewModels.DesignerFieldType.Text)]);
    }

    private void ApplySource(ViewModels.DesignerDataSource source)
    {
        var definition = source.ToDefinition();
        _schema = _schema with { DataSources = new(_schema.DataSources.Append(definition)) };
        // Newly authored sources already have an explicit projection. Do not intersect
        // their columns with those of the previously selected template source.
        _data = new();
        SelectSource(definition.Name);
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private ReportBlueprint Blueprint()
    {
        var labels = _template == ReportTemplate.Labels;
        var page = Paper;
        var plan = new ReportBlueprint(_name, _template, page, _data.Source?.Name, _data.OrderedFields,
            _template is ReportTemplate.Matrix or ReportTemplate.Grouped ? Optional(_data.Group) : null,
            _template == ReportTemplate.Matrix ? Optional(_data.Column) : null,
            labels ? null : Optional(_data.Total), Optional(_data.Filter),
            Optional(_data.Sort), _data.Descending, _data.Relation, Color.FromHex(_accent), _data.Count, _data.ConfirmNumeric);
        if (Business) return _business.Apply(plan, _list, _data);
        if (_template == ReportTemplate.Matrix) return Matrix.Apply(plan) with { MatrixGrandTotalLabel = T("Grand total") };
        return IsList ? _list.Apply(plan, _data) : plan;
    }

    private BlueprintIssue? IssueFor(string option) => _diagnostics.FirstOrDefault(issue => issue.Path == option);

    private void ClearIssues()
    {
        _error = null;
        _parameterIssue = null;
        _filterIssue = null;
        _diagnostics = [];
        _issues = [];
    }

    private void Back()
    {
        ClearIssues();
        ResetPreview();
        _draft = null;
        _step = _step == 3 && !NeedsData ? 1 : _step - 1;
    }

    private async Task NextAsync()
    {
        if (NeedsData && _step == 1)
        {
            if (HasFields && !string.IsNullOrWhiteSpace(_name)) _step = 2;
            return;
        }
        await CompleteAsync(_step == 3 || !NeedsData);
    }

    private async Task CompleteAsync(bool create)
    {
        if (Busy || (create && NeedsData && !CanFinish)) return;
        _error = null;
        try
        {
            if (_step != 3)
            {
                ClearIssues();
                if (_custom is not null)
                {
                    if (string.IsNullOrWhiteSpace(_name)) throw new ArgumentException("Enter a report name.");
                    _draft = _custom with { Name = _name.Trim() };
                }
                else
                {
                    var blueprint = Blueprint();
                    _diagnostics = blueprint.Validate(_schema.DataSources)
                        .Concat(_wizard?.CheckOptions(blueprint, _schema, _optionValues) ?? []).ToArray();
                    if (_diagnostics.Any(issue => issue.IsError)) return;
                    if (NeedsData && !string.IsNullOrWhiteSpace(blueprint.Filter))
                    {
                        _filterIssue = ViewModels.ExpressionValidator.Validate(blueprint.Filter,
                            _schema.DataSources.Select(ViewModels.DesignerDataSource.FromDefinition),
                            _schema.Parameters.Select(ViewModels.DesignerParameter.From), T,
                            formula: true, currentSource: blueprint.Source, functions: Functions);
                        if (_filterIssue is not null) return;
                    }
                    _draft = _wizard?.Create(blueprint, _schema, _optionValues) ?? blueprint.BuildFrom(_schema);
                }
                _parameterIssue = Reporting.Parameters.ParameterDependencies.Check(_draft.Parameters, T);
                if (_parameterIssue is not null) return;
                _issues = new ReportAnalyzer(key => T(key)).Analyze(_draft).ToArray();
                if (_issues.Any(i => i.Severity == IssueSeverity.Error)) return;
            }
            if (create)
            {
                _creating = true;
                await Create.InvokeAsync(_draft!);
                return;
            }
            _step = 3;
            await RunAsync(false);
        }
        catch (Exception) { _error = "Could not create the report."; }
        finally { _creating = false; }
    }

    public void Dispose() => ResetPreview();
}
