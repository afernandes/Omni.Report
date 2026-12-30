using Reporting.Samples.CanvasViewer;
using Reporting.Samples.CanvasViewer.Components;
using Reporting.Viewer.Blazor;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddSingleton(new Reporting.Output.Pdf.PdfExportOptions { AllowProfileSelection = true });
builder.Services.AddOmniReportViewer();
builder.Services.AddTransient<PackingSlipReport>();
builder.Services.AddOptions<DocumentOpenOptions>()
    .BindConfiguration("CanvasViewer")
    .Validate(options => options.MaxBytes > 0, "CanvasViewer:MaxBytes must be positive.")
    .ValidateOnStart();

#if PROTECTION_TEST_HOST
Reporting.Output.Pdf.Protection.Tests.BrowserHost.Register(builder.Services);
#endif

#if SIGNING_TEST_HOST
Reporting.Output.Pdf.Signing.Tests.BrowserHost.Register(builder.Services);
#endif
var app = builder.Build();
app.UseRequestLocalization(options => options.SetDefaultCulture("en")
    .AddSupportedCultures("en", "en-US", "pt-BR")
    .AddSupportedUICultures("en", "en-US", "pt-BR"));
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
