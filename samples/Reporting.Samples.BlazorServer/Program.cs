using Reporting.Designer.Blazor.ComponentEditing;
using Reporting.Samples.ExpiryBadge;
using Omni.Localization;
using Reporting.Localization;
using System.Globalization;
using Reporting.Designer.Blazor.DataConnect;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Samples.CodeFirst.Reports.OrderScripts;
using Reporting.Output;
using Reporting.Samples.BlazorServer.Components;
using Reporting.Viewer.Blazor;
using Reporting.Samples.PropertyEditors;

var builder = WebApplication.CreateBuilder(args);

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");

// Register the bundled vector map shapes so the "14 · Mapa" sample resolves ShapeSet("brazil")
// and shows the Brazil basemap in the designer preview.
Reporting.Maps.MapShapes.RegisterBuiltIns();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.Configure<ReportViewerOptions>(builder.Configuration.GetSection("ReportViewer"));
builder.Services.AddOmniReportViewer();
builder.Services.AddTransient<Reporting.Rendering.ITextMeasurer>(_ => new Reporting.Rendering.Skia.SkiaRenderingContext());
builder.Services.AddSingleton<Reporting.Expressions.Scripting.IReportScriptProvider>(
    new Reporting.Expressions.Lua.LuaScriptProvider(builder.Configuration["Reporting:Lua:LanguageServerPath"]));
// The local development sandbox opts in for each draft. Deployed hosts supply their own authorization policy.
builder.Services.AddSingleton<Reporting.Expressions.Scripting.IReportScriptExecutionHost>(_ =>
{
    var template = Sample28_OrderScripts.Build().Definition;
    var designer = new DesignerState();
    designer.LoadDefinition(template);
    return new OrderScriptExecutionHost(
        () => builder.Environment.IsDevelopment() && builder.Configuration.GetValue("Reporting:Lua:EnablePreview", true),
        template, designer.BuildDefinition());
});
var functions = new Reporting.Expressions.ExpressionFunctionRegistry()
    .Register("NetAmount", (decimal gross, decimal discount) => gross - discount,
        "Sales", "Returns the amount after discount.");
Sample41_LocalizedOrders.Register(functions);
builder.Services.AddSingleton(functions);

// Designer live-DB mode: registers IDesignerDataConnect + ISecretResolver so the
// data source editor's Test/Schema/Get-fields/Preview/SP-discovery actions can talk
// to real databases (SQLite, PostgreSQL, SQL Server, MySQL).
builder.Services.AddOmniReportDesignerDataConnect();
builder.Services.AddSingleton(new Reporting.Barcode.Gs1.Gs1DigitalLink("https://example.org"));
builder.Services.AddSingleton<Reporting.Samples.BlazorServer.SampleApi>();
builder.Services.AddScoped(services => Reporting.Samples.BlazorServer.SampleSources.Create(
    services.GetRequiredService<Reporting.Samples.BlazorServer.SampleApi>().Endpoint));

// Designer printing: registers BrowserPrintService (the universal path that works in
// Server, WebAssembly, MAUI). For Windows desktop hosts that want silent direct-to-spooler
// printing, chain `.WithNativePrinter<WindowsSpoolerPrinter>()`.
builder.Services.AddOmniReportDesignerPrinting();

// Replace the sample values with the current tenant's brand colors.
builder.Services.AddScoped(_ => new Reporting.Styling.ReportPalette(new Dictionary<string, Reporting.Styling.Color>
{
    ["Primary"] = Reporting.Styling.Color.FromHex("#1E3A5F"),
    ["Secondary"] = Reporting.Styling.Color.FromHex("#007D80"),
    ["Success"] = Reporting.Styling.Color.FromHex("#137547"),
    ["Warning"] = Reporting.Styling.Color.FromHex("#AD5100")
}));
builder.Services.AddDeliveryWindowEditors();
builder.Services.AddSingleton<Reporting.Authoring.IReportTemplateProvider, Reporting.Samples.OrderTemplates.PurchaseOrderTemplates>();
builder.Services.AddSingleton<Reporting.Authoring.IReportWizard, Reporting.Samples.OrderTemplates.SalesOrderWizard>();
builder.Services.AddOmniReportComponentEditors(editors =>
    editors.Register<ExpiryBadgeElement, ExpiryBadgeEditor>());
builder.Services.AddOmniTranslations<ReportResource>("pt-BR", new Dictionary<string, string>
{
    ["Expiry badge"] = "Selo de vencimento",
    ["Show caption"] = "Exibir legenda",
    ["ISO date"] = "Data ISO",
    ["Local short date"] = "Data curta local",
    ["Local long date"] = "Data longa local",
    ["Date format"] = "Formato da data",
});

// Exporters (package Output.All): registers PDF, XLSX, DOCX, HTML+SVG, SVG, CSV, JSON, XML and Markdown as
// IReportExporter instances. The Designer's menus and preview toolbar discover all registered formats; the Viewer's
// XLSX button uses the registered Excel exporter. To ship fewer formats, reference only the Output.* packages you
// use and register them with `services.AddSingleton<IReportExporter, ...>()` instead.
var pdfOptions = new Reporting.Output.Pdf.PdfExportOptions { AllowProfileSelection = true };
builder.Services.AddSingleton(pdfOptions);
builder.Services.AddSingleton<Reporting.Output.IReportExporter>(new Reporting.Output.Pdf.SkiaPdfExporter(pdfOptions));
builder.Services.AddOmniReportExporters();
builder.Services.AddSingleton<Reporting.Serialization.IRdlAdapter, Reporting.Serialization.RdlAdapter>();
builder.Services.AddSingleton<ITranslationWorkbook, Reporting.Output.Excel.ExcelTranslationWorkbook>();

// HttpClient for the WebService data source samples. We register a singleton because
// the providers themselves are short-lived (built per report run), and we want to
// reuse the underlying socket pool across requests. Production hosts will likely
// wire IHttpClientFactory + Polly retries; this is the minimum needed for the
// demo .omnireport files in /wwwroot/reports to function.
builder.Services.AddHttpClient();

#if PROTECTION_TEST_HOST
Reporting.Output.Pdf.Protection.Tests.BrowserHost.Register(builder.Services);
#endif

#if SIGNING_TEST_HOST
Reporting.Output.Pdf.Signing.Tests.BrowserHost.Register(builder.Services);
#endif
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    Reporting.Samples.BlazorServer.SampleApi.Map(app);
}
app.UseHttpsRedirection();
app.UseRequestLocalization(options => options.SetDefaultCulture("en")
    .AddSupportedCultures("en", "en-US", "pt-BR")
    .AddSupportedUICultures("en", "en-US", "pt-BR"));
app.UseAntiforgery();

// .NET 9+: MapStaticAssets serve os static assets — incluindo o bundle de CSS scoped do
// Blazor ({Assembly}.styles.css). Com apenas UseStaticFiles esse bundle auto-gerado NÃO é
// servido no .NET 10 (404), e as regras ::deep das .razor.css (ex.: o fundo roxo da banda
// Sub-Detail no Designer) somem. Referencie os assets no App.razor via @Assets[...].
app.MapStaticAssets();
app.MapRazorComponents<App>()
   .AddInteractiveServerRenderMode();

app.Run();
