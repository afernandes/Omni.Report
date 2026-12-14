using System.Collections.ObjectModel;
using System.Collections.Specialized;
namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Owns the report and all document-specific editing state.</summary>
public sealed class DocumentTab : Notifying, IDisposable
{
    public DocumentTab(string fileName, ReportDefinitionViewModel report)
    {
        _fileName = fileName;
        _report = report;
        _report.Changed += OnReportChanged;
        DataSources.CollectionChanged += OnCatalogChanged;
        Relations.CollectionChanged += OnCatalogChanged;
        Parameters.CollectionChanged += OnCatalogChanged;
        Variables.CollectionChanged += OnCatalogChanged;
        History.Changed += RaiseChanged;
    }
    internal bool CodeVisited { get; set; }
    internal bool CodeView { get; set; }
    internal int ScriptIndex { get; set; }
    internal int ScriptLine { get; set; } = 1;
    internal int ScriptColumn { get; set; } = 1;

    private string _fileName;
    internal string? StorageName { get; set; }
    public string FileName { get => _fileName; set => Set(ref _fileName, value); }
    private ReportDefinitionViewModel _report;
    public ReportDefinitionViewModel Report
    {
        get => _report;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(_report, value)) return;
            _report.Changed -= OnReportChanged;
            StorageName = null;
            _report = value;
            _report.Changed += OnReportChanged;
            IsDirty = true;
            RaiseChanged();
        }
    }
    public CommandHistory History { get; } = new();
    public ObservableCollection<DesignerDataSource> DataSources { get; } = [];
    public ObservableCollection<DesignerRelation> Relations { get; } = [];
    public ObservableCollection<DesignerParameter> Parameters { get; } = [];
    public ObservableCollection<DesignerVariable> Variables { get; } = [];
    public Reporting.DataSources.DataSourceRegistry? PreviewDataRegistry { get; set; }
    public Dictionary<string, string?> ParameterValues { get; } = new(StringComparer.Ordinal);
    private bool _isDirty;
    public bool IsDirty { get => _isDirty; internal set => Set(ref _isDirty, value); }
    public string Icon => FileName.Contains("Cupom", StringComparison.OrdinalIgnoreCase) ? "receipt"
        : FileName.Contains("DRE", StringComparison.OrdinalIgnoreCase) ? "bar-chart-3" : "file-text";

    internal ReportDefinition BuildDefinition() => Report.Build(DataSources, Relations, Parameters, Variables);

    internal void RestoreCatalogs(ReportDefinition definition, Reporting.DataSources.DataSourceRegistry? preview)
    {
        DataSources.Clear();
        foreach (var source in definition.DataSources)
            DataSources.Add(DesignerDataSource.FromDefinition(source));
        if (DataSources.Count == 0)
            DataSources.Add(DesignerDataSource.SampleVendas);

        Relations.Clear();
        foreach (var relation in ReportDefinitionViewModel.ExtractRelations(definition))
            Relations.Add(relation);

        Parameters.Clear();
        foreach (var parameter in definition.Parameters)
            Parameters.Add(DesignerParameter.From(parameter));

        Variables.Clear();
        foreach (var variable in definition.Variables)
            Variables.Add(DesignerVariable.From(variable));

        PreviewDataRegistry = preview;
        IsDirty = false;
    }

    private readonly HashSet<Notifying> _catalogItems = new(ReferenceEqualityComparer.Instance);
    private void OnReportChanged() { IsDirty = true; RaiseChanged(); }
    private void InvalidateParameterValues(NotifyCollectionChangedEventArgs change)
    {
        if (change.Action == NotifyCollectionChangedAction.Reset)
        {
            ParameterValues.Clear();
            return;
        }

        var affected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var items in new[] { change.OldItems, change.NewItems })
        {
            if (items is null) continue;
            foreach (DesignerParameter item in items) affected.Add(item.Name);
        }
        int count;
        do
        {
            count = affected.Count;
            foreach (var parameter in Parameters)
            {
                if ((parameter.AvailableValuesDependsOn is { } parent && affected.Contains(parent))
                    || Reporting.Parameters.ParameterReferences.Names(parameter.DefaultValueExpression).Any(affected.Contains))
                {
                    affected.Add(parameter.Name);
                }
            }
        } while (count != affected.Count);
        foreach (var name in affected) ParameterValues.Remove(name);
    }

    private void OnCatalogChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (ReferenceEquals(sender, Parameters) && ParameterValues.Count > 0) InvalidateParameterValues(e);
        foreach (var item in _catalogItems) item.Changed -= OnReportChanged;
        _catalogItems.Clear();
        foreach (var item in DataSources.Cast<Notifying>().Concat(Relations).Concat(Parameters).Concat(Variables))
        {
            if (_catalogItems.Add(item)) item.Changed += OnReportChanged;
        }
        OnReportChanged();
    }
    public void Dispose()
    {
        _report.Changed -= OnReportChanged;
        History.Changed -= RaiseChanged;
        DataSources.CollectionChanged -= OnCatalogChanged;
        Relations.CollectionChanged -= OnCatalogChanged;
        Parameters.CollectionChanged -= OnCatalogChanged;
        Variables.CollectionChanged -= OnCatalogChanged;
        foreach (var item in _catalogItems) item.Changed -= OnReportChanged;
        _catalogItems.Clear();
        History.Clear();
        PreviewDataRegistry = null;
        ParameterValues.Clear();
    }
}
