using Microsoft.Extensions.DependencyInjection;

namespace Reporting.Output.Pdf.Signing.Tests;

internal static class BrowserHost
{
    public static void Register(IServiceCollection services)
    {
        var jar = Environment.GetEnvironmentVariable("OMNI_TEST_VERAPDF");
        var options = new PdfOptionsBuilder().Profile(PdfProfile.Standard, allowSelection: true);
        if (!string.IsNullOrWhiteSpace(jar))
            options.VerifyArchives(new VeraPdfValidator(jar, Path.GetTempPath()));
        services.AddPdfSigning<TestIdentity>(_ => new PdfSigningOptions { Pdf = options.Build() })
            .AddSignedPdfDownloads();
    }
}
