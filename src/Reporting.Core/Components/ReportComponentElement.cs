using System.Globalization;
using Reporting.Elements;

namespace Reporting.Components;

/// <summary>A host extension that projects its evaluated properties to a native visual.</summary>
public abstract record ReportComponentElement : ReportElement
{
    /// <summary>Returns native content from the current property values. This method must be deterministic
    /// and side-effect free, as measurement and drawing call it independently. The engine supplies the
    /// root bounds, style and interactions. Child elements retain their own local geometry and style.</summary>
    public abstract ReportElement CreateVisual(CultureInfo culture);
}
