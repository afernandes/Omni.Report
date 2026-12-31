using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    private async Task<ExpressionTestResult> TestBarcodeAsync(int index, CancellationToken token)
    {
        var draft = _componentEdit?.Draft ?? throw new InvalidOperationException();
        var copy = ReportDefinitionViewModel.FromDefinition(PreviewDefinition());
        var target = copy.AllElements().Single(e => e.Id == draft.Id);
        target.LoadFrom(draft.ToElement());
        var definition = copy.Build(State.DataSources, State.Relations, State.Parameters, State.Variables);
        var registry = BuildRuntimeRegistry();
        if (SourceFor(State.SelectedElement, false) is { Length: > 0 } source && !registry.TryGet(source, out _))
        {
            return new ExpressionTestResult([], null, true, false);
        }
        using var scripts = OpenScriptRun(definition, token);
        var request = new PaginationRequest
        {
            Language = PreviewContentLanguage,
            DigitalLink = Services.GetService(typeof(Reporting.Barcode.Gs1.Gs1DigitalLink)) as Reporting.Barcode.Gs1.Gs1DigitalLink,
            Definition = definition,
            DataSources = registry,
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
        return await paginator.TestBarcodeAsync(request, target.Id, index, token);
    }
}
