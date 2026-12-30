namespace Reporting.Output.Pdf.Protection.Tests;

internal sealed class TestProtectionPolicy(Func<PdfProtectionRequest, PdfProtectionDecision?>? authorize = null)
    : IPdfProtectionPolicy
{
    public PdfProtectionPrompt? Prompt { get; init; }

    public const string Reader = "Sãles-東京-42";
    public const string Owner = "Test-Owner-42";

    public ValueTask<PdfProtectionDecision?> AuthorizeAsync(PdfProtectionRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(authorize is null ? PdfProtectionDecision.Protect(Reader, Owner) : authorize(request));
}
