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
    [Parameter, EditorRequired] public Func<ReportDefinition, CancellationToken, Task<PreparedReport>> Prepare { get; set; } = default!;
    [Parameter] public EventCallback<ReportDefinition> Create { get; set; }
    [Parameter] public EventCallback Cancel { get; set; }
    [Inject] private IEnumerable<IReportTemplateProvider> Templates { get; set; } = [];
    [Inject] private IEnumerable<IReportWizard> Wizards { get; set; } = [];

    private readonly ReportViewerOptions _options = new() { ShowPrint = false, ShowExport = false, InitialZoomMode = ReportViewerZoomMode.FitPage };
    private readonly PaperSize[] _papers = [PaperSize.A4, PaperSize.A5, PaperSize.Letter, PaperSize.Legal];
    private int _step;
    private string _name = "";
    private string? _error;
    private string? _source;
    private ReportTemplate _template;
    private ReportDefinition? _custom;
    private IReportWizard? _wizard;
    private List<string> _fields = [];
    private readonly HashSet<string> _selected = [];
    private string? _group;
    private string? _column;
    private string? _total;
    private string? _relation;
    private string? _sort;
    private bool _descending;
    private bool _count;
    private string? _filter;
    private string _accent = "#234e79";
    private string _paper = "A4";
    private bool _landscape;
    private int _columns = 2;
    private double _height = 36;
    private double _gap = 3;
    private double _vertical = 2;
    private ReportDefinition? _draft;
    private PreparedReport? _preview;
    private CancellationTokenSource? _request;
    private IReadOnlyList<ReportIssue> _issues = [];
    private DataSourceDefinition? SelectedSource => Schema.DataSources.FirstOrDefault(d => d.Name == _source);
    private bool NeedsData => _custom is null && _template != ReportTemplate.Blank;

    protected override void OnInitialized()
    {
        _name = T("New report");
        SelectSource(Schema.DataSources.FirstOrDefault()?.Name);
    }

    private void SelectSource(string? name)
    {
        _source = name;
        _fields = SelectedSource is { } source
            ? source.Fields.Select(f => f.Name).Concat(source.CalculatedFields.Select(f => f.Name)).Distinct().ToList() : [];
        _selected.Clear();
        _selected.UnionWith(_fields.Take(6));
        _group = _fields.FirstOrDefault();
        _column = _fields.Skip(1).FirstOrDefault();
        _total = _template is ReportTemplate.Invoice or ReportTemplate.Matrix ? _fields.LastOrDefault() : null;
        _relation = SelectedSource?.Relations.FirstOrDefault()?.Name;
        _sort = null;
        _filter = null;
    }

    private void Pick(ReportTemplate template, ReportDefinition? custom = null, IReportWizard? wizard = null)
    {
        _template = template;
        _custom = custom;
        _wizard = wizard;
        _name = custom?.Name ?? wizard?.Title ?? T(template == ReportTemplate.Blank ? "New report" : template.ToString());
        SelectSource(_source);
        _step = 1;
        _error = null;
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private ReportDefinition Build()
    {
        if (string.IsNullOrWhiteSpace(_name)) throw new ArgumentException("Enter a report name.");
        if (_custom is not null) return _custom with { Name = _name.Trim() };
        var labels = _template == ReportTemplate.Labels;
        if (labels && (_columns is < 1 or > 50 || _gap < 0 || _vertical < 0))
            throw new ArgumentException("Configure label height and spacing.");
        var page = new PageSetup(_papers.First(p => p.Name == _paper),
            _landscape ? Orientation.Landscape : Orientation.Portrait,
            Thickness.Uniform(Unit.FromMm(10)), labels ? _columns : 1, Unit.FromMm(labels ? _gap : 0))
        {
            Labels = labels ? new LabelLayout(Unit.FromMm(_height), Unit.FromMm(_vertical)) : null
        };
        var blueprint = new ReportBlueprint(_name, _template, page, _source, _fields.Where(_selected.Contains).ToArray(),
            _template is ReportTemplate.Matrix or ReportTemplate.Grouped ? Optional(_group) : null,
            _template == ReportTemplate.Matrix ? Optional(_column) : null, Optional(_total), Optional(_filter),
            Optional(_sort), _descending, _relation, ColorHexUtil.WithRgb(Color.Black, _accent), _count);
        if (_wizard is not null) return _wizard.Create(blueprint, Schema);
        if (!NeedsData) return blueprint.Build([]);
        return blueprint.Build(Schema.DataSources) with { Parameters = Schema.Parameters };
    }

    private void Move(int index, int offset)
    {
        var target = index + offset;
        if (target < 0 || target >= _fields.Count) return;
        (_fields[index], _fields[target]) = (_fields[target], _fields[index]);
    }

    private void Back()
    {
        _request?.Cancel();
        _error = null;
        _issues = [];
        _preview?.Dispose();
        _preview = null;
        _draft = null;
        _step--;
    }

    private async Task NextAsync()
    {
        if (_request is not null) return;
        _error = null;
        try
        {
            if (_step == 1)
            {
                if (string.IsNullOrWhiteSpace(_name)) throw new ArgumentException("Enter a report name.");
                if (NeedsData && (_selected.Count == 0 || SelectedSource is null)) throw new ArgumentException("Choose valid fields.");
                _step++;
                return;
            }
            if (_step == 3 && _draft is not null) { await Create.InvokeAsync(_draft); return; }
            _draft = Build();
            _issues = new ReportAnalyzer().Analyze(_draft).ToArray();
            if (_issues.Any(i => i.Severity == IssueSeverity.Error)) return;
            using var request = new CancellationTokenSource();
            _request = request;
            var document = await Prepare(_draft, request.Token);
            if (request.IsCancellationRequested) { document.Dispose(); return; }
            _preview = document;
            _step = 3;
        }
        catch (OperationCanceledException) when (_request?.IsCancellationRequested == true) { }
        catch (Exception ex) { _error = ex.Message; }
        finally { _request = null; }
    }

    public void Dispose()
    {
        _request?.Cancel();
        _preview?.Dispose();
    }
}
