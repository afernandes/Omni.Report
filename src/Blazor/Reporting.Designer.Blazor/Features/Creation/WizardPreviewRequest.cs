using Reporting.DataSources;

namespace Reporting.Designer.Blazor.Features.Creation;

/// <summary>Transient preview inputs. Parameter values and sampling are never written to the definition.</summary>
public sealed record WizardPreviewRequest(ReportDefinition Definition, PreviewDataSession Session,
    IReadOnlyDictionary<string, string?> Values, IReadOnlyList<string> RequiredSources);
