using Xunit;

namespace Reporting.Output.Pdf.Protection.Tests;

public sealed class PdfProtectionPromptTests
{
    [Fact]
    public async Task PrepareAsync_RequiredPrompt_ProtectsImplicitRequest()
    {
        using var provider = new PdfProtectionProvider();
        var policy = new TestProtectionPolicy(request => request.ProtectionRequested
            ? PdfProtectionDecision.Protect(TestProtectionPolicy.Reader, TestProtectionPolicy.Owner)
            : null)
        { Prompt = new(true) };
        var renderer = new SkiaPdfExporter();
        var exporter = renderer.WithProtection(provider, policy);
        var result = await exporter.PrepareAsync(renderer, "Receipt", 1, null, null, default);
        Assert.NotSame(renderer, result);
    }

    [Fact]
    public async Task PrepareAsync_OptionalPrompt_PreservesUnprotectedDownload()
    {
        using var provider = new PdfProtectionProvider();
        var policy = new TestProtectionPolicy(_ => PdfProtectionDecision.Optional()) { Prompt = new(false) };
        var renderer = new SkiaPdfExporter();
        var exporter = renderer.WithProtection(provider, policy);
        Assert.Same(renderer, await exporter.PrepareAsync(renderer, "Receipt", 1, null, null, default));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            exporter.PrepareAsync(renderer, "Receipt", 1, null, new(), default).AsTask());
    }

    [Fact]
    public async Task ExportAsync_LockedPermissions_RejectsOverridesBeforeRendering()
    {
        using var provider = new PdfProtectionProvider();
        var policy = new TestProtectionPolicy { Prompt = new(true, false) };
        var renderer = new SkiaPdfExporter();
        var exporter = renderer.WithProtection(provider, policy);
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            exporter.PrepareAsync(renderer, "Receipt", 1, null, new() { AllowModify = true }, default).AsTask());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            exporter.DrawAsync("Receipt", output, _ => throw new InvalidOperationException(),
                pdf => pdf.Protection(p => p.AllowCopy(true))));
        Assert.Equal(0, output.Length);
    }
}
