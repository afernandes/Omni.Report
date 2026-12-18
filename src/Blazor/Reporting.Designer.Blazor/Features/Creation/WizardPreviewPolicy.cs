namespace Reporting.Designer.Blazor.Features.Creation;

/// <summary>Host controls for new report previews. Pagination limits still apply to both modes.</summary>
public sealed record WizardPreviewPolicy(int SampleRows = 100, bool AllowFullRun = false, bool AllowCreateWithoutData = true);
