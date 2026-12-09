using System.Collections.Concurrent;
using System.Diagnostics.Tracing;

namespace Reporting.Expressions.Roslyn.Tests;

internal sealed class RoslynActivationListener : EventListener
{
    internal ConcurrentQueue<EventWrittenEventArgs> Events { get; } = new();

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name == "OmniReport-Roslyn")
        {
            EnableEvents(eventSource, EventLevel.Warning);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData) => Events.Enqueue(eventData);
}
