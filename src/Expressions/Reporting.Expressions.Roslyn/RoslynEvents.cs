using System.Diagnostics.Tracing;

namespace Reporting.Expressions.Roslyn;

[EventSource(Name = "OmniReport-Roslyn")]
internal sealed class RoslynEvents : EventSource
{
    internal static readonly RoslynEvents Log = new();

    private RoslynEvents() { }

    [Event(1, Level = EventLevel.Warning,
        Message = "Embedded C# is enabled and runs with the host process permissions.")]
    public void EmbeddedCodeEnabled() => WriteEvent(1);
}
