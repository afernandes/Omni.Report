using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private int TotalElementCount => State.Report.Bands.Sum(b => b.Elements.Count);

    /// <summary>Counts how many elements have validation errors in their expression.
    /// Computed each render — costs O(elements × tokens) which is negligible in practice.</summary>
    private int TotalExpressionErrors => _problemsOpen ? _issues.Count(i => i.Severity == Layout.Analysis.IssueSeverity.Error) : ExpressionProblems().Count();

    /// <summary>Real paper + orientation label for the status bar (e.g. "A4 · Retrato"). The design
    /// canvas isn't paginated, so there is no honest page-count to show here — paper size is.</summary>
    private string PaperLabel
    {
        get
        {
            var ps = State.Report.PageSetup;
            var orient = ps.Orientation == Reporting.Paper.Orientation.Landscape ? "Landscape" : "Portrait";
            return $"{ps.Paper.Name} · {T(orient)}";
        }
    }

    /// <summary>Real connection kind of the first data source — shown instead of a blanket
    /// "conectado" (the designer doesn't verify live connections). Empty when there is no source.</summary>
    private string DataSourceKindLabel => State.DataSources.FirstOrDefault()?.Kind switch
    {
        DataConnectionKind.InMemory => T("in-memory"),
        DataConnectionKind kind => ((Services.GetService(typeof(IDesignerDataConnect)) as IDesignerDataConnect)?.Providers
            ?? DesignerProviderInfo.Defaults).FirstOrDefault(provider => provider.Kind == kind)?.DisplayName ?? string.Empty,
        _ => string.Empty,
    };

    private string CurrentBandLabel
    {
        get
        {
            if (State.SelectedElement is null)
            {
                return T("Detail");
            }
            var band = State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(State.SelectedElement));
            return band is null ? T("Detail") : GetBandLabel(band);
        }
    }
}
