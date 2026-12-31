using Reporting.Elements;

namespace Reporting.Components;

/// <summary>Opt-in for custom controls. Resolve only display literals on an immutable copy.</summary>
public interface ILocalizableReportComponent
{
    /// <summary>Pass stable property paths and original display text to the callback.</summary>
    ReportElement Localize(Func<string, string, string> resolve);
}
