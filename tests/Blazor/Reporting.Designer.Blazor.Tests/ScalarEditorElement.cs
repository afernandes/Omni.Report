using System.ComponentModel;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Tests;

internal sealed record ScalarEditorElement : ReportElement
{
    public decimal Amount { get; init; }
    public DateTimeOffset? Timestamp { get; init; }

    [Browsable(false)]
    public string? InternalCode { get; init; }
}
