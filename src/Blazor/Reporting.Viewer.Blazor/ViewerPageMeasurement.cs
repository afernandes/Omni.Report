using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Reporting.Viewer.Blazor;

internal static class ViewerPageMeasurement
{
    internal static async ValueTask<double> GetZoomPercentAsync(IJSRuntime js, ElementReference page, int baseWidth)
    {
        await using var module = await js.InvokeAsync<IJSObjectReference>(
            "import", "./_content/Reporting.Viewer.Blazor/ReportViewer.razor.js");
        return await module.InvokeAsync<double>("getZoomPercent", page, baseWidth);
    }
}
