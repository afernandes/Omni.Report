using Reporting.Layout;

namespace Reporting.Designer.Blazor.Features.Output;

/// <summary>Identifies one dialog opening, even when the same preview is printed again.</summary>
internal sealed class PrintJob(PreparedReport document)
{
    public PreparedReport Document { get; } = document;
}
