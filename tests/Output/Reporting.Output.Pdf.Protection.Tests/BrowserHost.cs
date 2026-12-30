using Microsoft.Extensions.DependencyInjection;

namespace Reporting.Output.Pdf.Protection.Tests;

internal static class BrowserHost
{
    public static void Register(IServiceCollection services)
    {
        services.AddPdfProtection<TestProtectionPolicy>(new PdfProtectionOptions()
            .WithDefaults(p => p.Printing(PdfPrintingPermission.LowResolution)));
        var mode = Environment.GetEnvironmentVariable("OMNI_TEST_PDF_PROMPT");
        if (mode is "optional" or "required" or "locked")
        {
            services.AddScoped<IPdfProtectionPolicy>(_ => new TestProtectionPolicy(request =>
                request.ProtectionRequested ? PdfProtectionDecision.Protect(TestProtectionPolicy.Reader,
                    TestProtectionPolicy.Owner) : PdfProtectionDecision.Optional())
            {
                Prompt = new(mode != "optional", mode != "locked")
            });
        }
    }
}
