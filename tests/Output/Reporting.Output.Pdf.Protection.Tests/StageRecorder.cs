namespace Reporting.Output.Pdf.Protection.Tests;

internal sealed class StageRecorder(Action<PdfProtectionStage>? onStage = null) : IProgress<PdfProtectionStage>
{
    public List<PdfProtectionStage> Stages { get; } = [];

    public void Report(PdfProtectionStage value)
    {
        Stages.Add(value);
        onStage?.Invoke(value);
    }
}
