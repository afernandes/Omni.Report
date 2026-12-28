using Microsoft.Extensions.DependencyInjection;

namespace Reporting.Output.Pdf.Signing;

public static class PdfSigningExtensions
{
    /// <summary>Registers an explicit scoped signing operation, separate from preview and print exporters.</summary>
    public static IServiceCollection AddPdfSigning<TAuthorizer>(this IServiceCollection services,
        Func<IServiceProvider, PdfSigningOptions> options)
        where TAuthorizer : class, IPdfSigningAuthorizer
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        services.AddScoped<TAuthorizer>();
        return services.AddScoped(provider => options(provider).WithDigitalSignature(provider.GetRequiredService<TAuthorizer>()));
    }

    /// <summary>Opt in to signed download commands on the server. The authorizer still decides every request.</summary>
    public static IServiceCollection AddSignedPdfDownloads(this IServiceCollection services) =>
        services.AddScoped<ISignedPdfDownloads, SignedPdfDownloads>();

    public static SignedPdfExporter WithDigitalSignature(this PdfOptionsBuilder builder, IPdfSigningAuthorizer authorizer)
        => new PdfSigningOptions { Pdf = builder.Build() }.WithDigitalSignature(authorizer);

    public static SignedPdfExporter WithDigitalSignature(this PdfSigningOptions options, IPdfSigningAuthorizer authorizer)
        => new(options, authorizer);
}
