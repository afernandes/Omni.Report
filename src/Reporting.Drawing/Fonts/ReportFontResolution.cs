using Reporting.Styling;

namespace Reporting.Fonts;

/// <summary>Physical family and variant chosen for a logical request.</summary>
public sealed record ReportFontResolution(string Family, FontStyle Style, ReportFontFace? Face,
    bool FamilyMissing, bool VariantMissing)
{
    /// <summary>Whether the requested face was unavailable.</summary>
    public bool Substituted => FamilyMissing || VariantMissing;
}
