using Reporting.Styling;

namespace Reporting.Fonts;

/// <summary>Resolves logical font requests without depending on a graphics backend.</summary>
public interface IReportFontResolver
{
    /// <summary>Registered faces in the current catalog.</summary>
    IReadOnlyList<ReportFontFace> Faces { get; }
    /// <summary>Reject family or variant substitution when rendering.</summary>
    bool Strict { get; }
    /// <summary>Tests family availability without loading every system variant.</summary>
    bool IsAvailable(string family);
    /// <summary>Inspect the result without enforcing strict mode.</summary>
    ReportFontResolution Resolve(Font font);
}
