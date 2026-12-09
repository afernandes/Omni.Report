using Microsoft.Extensions.DependencyInjection;
using Reporting.Output;

namespace Reporting.Hosting;

/// <summary>Tracks the concrete type and optional settings owned by one fluent registration.</summary>
internal sealed class OutputServiceDescriptor(IReportExporter exporter, ServiceDescriptor? options)
    : ServiceDescriptor(typeof(IReportExporter), exporter)
{
    internal ServiceDescriptor Concrete { get; } = Singleton(exporter.GetType(), exporter);
    internal ServiceDescriptor? Options { get; } = options;
}
