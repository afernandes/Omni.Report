using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Designer.Blazor.Features.Tablix.Data;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private ElementViewModel? _matrixOwner;

    private void OpenMatrix()
    {
        if (ActiveGrid is { } grid) _matrixOwner = grid.Owner;
    }

    private void ApplyMatrix(TablixElement result)
    {
        if (ActiveGrid is not { } grid || grid.Owner != _matrixOwner || grid.Owner.IsLocked) return;
        var before = (TablixElement)grid.Owner.ToElement();
        if (before != result) State.History.Push(new ElementSnapshotCommand(grid.Owner, before, result));
        _matrixOwner = null;
        grid.Clear();
        grid.Refresh();
        grid.Expanded = true;
        GridChanged();
    }

    private async Task<RenderedReport> PreviewMatrixAsync(TablixElement table, int master, CancellationToken token)
    {
        var original = State.BuildDefinition();
        var registry = BuildRuntimeRegistry();
        var sources = new DataSourceRegistry();
        var relation = table.ResolveMasterRelation(original);
        if (table.MasterRelation is not null && relation is null)
            throw new InvalidOperationException("Invalid master relation.");
        if (!registry.TryGet(table.DataSetName!, out var source))
            throw new InvalidOperationException("The matrix source is unavailable.");
        sources.Register(new MatrixSampleSource(source, 0, MatrixSampleSource.Limit));
        MatrixSampleSource? parent = null;
        if (relation is not null)
        {
            if (!registry.TryGet(relation.ParentSource, out var parentSource) ||
                ReferenceEquals(parentSource, source) || master is < 1 or > MatrixSampleSource.Limit)
            {
                throw new InvalidOperationException("The master source is unavailable.");
            }
            parent = new MatrixSampleSource(parentSource, master - 1, 1);
            sources.Register(parent);
        }

        // A single table on a wide sheet keeps the sampled intersections together.
        int measures = table.GetMeasureCells().Count;
        if (measures > 16 || table.RowGroups.Count > 8 || table.ColumnGroups.Count > 8)
            throw new InvalidOperationException("The matrix exceeds the preview budget.");
        var width = Unit.FromMm(30 * (table.RowGroups.Count + 100 * measures));
        var matrix = table with
        {
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, width, Unit.FromMm(7)),
            MinColumnWidth = Unit.Zero,
            KeepTogether = true,
            PropertyExpressions = default
        };
        var definition = original with
        {
            PageSetup = new PageSetup(new PaperSize("Sample", width, Unit.FromMm(5000))),
            Detail = new DetailBand(Unit.FromMm(7), EquatableArray.Create<ReportElement>(matrix),
                DataSetName: relation?.ParentSource),
            PageHeader = null,
            PageFooter = null,
            ReportHeader = null,
            ReportFooter = null,
            Groups = default
        };
        using var scripts = OpenScriptRun(definition, token);
        var request = new PaginationRequest
        {
            Language = PreviewContentLanguage,
            Definition = definition,
            DataSources = sources,
            Functions = ActiveFunctions,
            ScriptRun = scripts,
            ReportScriptResolver = ScriptResolver(definition, scripts),
            Parameters = CoerceParameterValues(),
            Limits = PreviewLimits with
            {
                MaxSourceRows = Math.Min(PreviewLimits.MaxSourceRows ?? 102, 102),
                MaxIterationRows = Math.Min(PreviewLimits.MaxIterationRows ?? 102, 102),
                MaxPages = Math.Min(PreviewLimits.MaxPages ?? 4, 4),
                MaxPrimitives = Math.Min(PreviewLimits.MaxPrimitives ?? 25000, 25000)
            }
        };
        var result = await new ReportPaginator().PaginateAsync(request, token);
        if (parent?.RowsRead == 0) throw new ArgumentOutOfRangeException(nameof(master));
        return result;
    }
}
