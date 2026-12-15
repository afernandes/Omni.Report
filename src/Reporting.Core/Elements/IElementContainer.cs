using Reporting.Common;

namespace Reporting.Elements;

/// <summary>Exposes nested items in drawing order, relative to the containing element.</summary>
public interface IElementContainer
{
    /// <summary>Child items in drawing order.</summary>
    EquatableArray<ReportElement> Children { get; }
}
