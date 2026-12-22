using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Reporting.Layout;
using Reporting.Viewer.Blazor;

var builder = WebApplication.CreateBuilder();
builder.Services.AddRazorComponents();
builder.Services.AddOmniReportViewer();
await using var app = builder.Build();
await using var scope = app.Services.CreateAsyncScope();
var services = scope.ServiceProvider;
using var package = RenderedReportFile.OpenPackage(args[0], new RepDocLimits { MaxMaterializedBytes = 1 });
await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
var markup = await renderer.Dispatcher.InvokeAsync(async () =>
{
    var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
    {
        [nameof(ReportViewer.PreparedReport)] = package,
        [nameof(ReportViewer.Options)] = new ReportViewerOptions { ShowOutputPageSelector = true }
    });
    var component = await renderer.RenderComponentAsync<ReportViewer>(parameters);
    return component.ToHtmlString();
});
var bars = package.GetPage(1).Primitives.OfType<Reporting.Layout.Primitives.DrawRectanglePrimitive>().ToArray();
if (bars.Length != 12 || bars[0].Bounds.X >= bars[^1].Bounds.X)
{
    throw new InvalidDataException("Viewer lost the ordered rectangle batch.");
}
var nested = package.GetPage(1).Primitives.OfType<Reporting.Layout.Primitives.DrawTextPrimitive>()
    .Single(text => text.Text == "Container 102");
if (nested.Style.Angle != 270 || nested.AdditionalClips.Count != 1 || !markup.Contains("Container 101"))
{
    throw new InvalidDataException("Viewer lost the nested frame.");
}
var orientations = package.GetPage(1).Primitives.OfType<Reporting.Layout.Primitives.DrawTextPrimitive>()
    .Where(text => text.Text.StartsWith("Axis ", StringComparison.Ordinal)).Select(text => text.Style.Angle);
var diagonal = package.GetPage(1).Primitives.OfType<Reporting.Layout.Primitives.DrawTextPrimitive>()
    .Single(text => text.Text == "Diagonal");
if (diagonal.Style.Angle != 35.5 || !markup.Contains("Diagonal"))
{
    throw new InvalidDataException("Viewer lost the diagonal text.");
}
if (!orientations.SequenceEqual(new double[] { 0, 90, 180, 270 }) || !markup.Contains("Axis 270"))
{
    throw new InvalidDataException("Viewer lost the recorded text orientation or the selectable caption.");
}
if (!markup.Contains("page-svg") || !markup.Contains("101") || !markup.Contains("output-mode") ||
    new ReportPageImageCache(package)[1].Length == 0)
{
    throw new InvalidDataException("Viewer did not render the indexed document.");
}
