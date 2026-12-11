using System.Reflection;

namespace Reporting.Components;

/// <summary>A component explicitly made available to this host.</summary>
public sealed class ReportComponentRegistration
{
    internal ReportComponentRegistration(Type modelType, Func<ReportComponentElement> factory)
    {
        ModelType = modelType;
        Metadata = modelType.GetCustomAttribute<ReportComponentAttribute>() ??
            throw new ArgumentException($"Component '{modelType.Name}' must declare ReportComponentAttribute.");
        Create = factory;
    }

    /// <summary>The concrete report element type.</summary>
    public Type ModelType { get; }
    /// <summary>The persistent identity and toolbox presentation.</summary>
    public ReportComponentAttribute Metadata { get; }
    /// <summary>Creates a fresh element with its declared defaults.</summary>
    public Func<ReportComponentElement> Create { get; }
}
