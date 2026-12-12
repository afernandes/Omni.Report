using Reporting.Geometry;
using Reporting.Styling;
using System.Globalization;

namespace Reporting.Designer.Blazor.Features.Workspace;

public sealed record WorkspacePreferences
{
    public bool LeftCollapsed { get; init; }
    public bool RightCollapsed { get; init; }
    public bool ShowMargins { get; init; } = true;
    public bool ShowBoundaries { get; init; } = true;
    public bool ShowGuides { get; init; } = true;
    public bool ShowHidden { get; init; } = true;
    public bool ShowGrid { get; init; } = true;
    public bool Snap { get; init; } = true;
    public bool ShowRulers { get; init; } = true;
    public string PropertyUnit { get; init; } = "mm";
    public int Precision { get; init; } = 1;
    public string[] FavoritePaths { get; init; } = [];
    public string[] RecentFonts { get; init; } = [];
    public Color[] RecentColors { get; init; } = [];

    private double Millimeters => PropertyUnit switch { "cm" => 10, "in" => 25.4, _ => 1 };
    internal string Display(Unit value) => (value.ToMm() / Millimeters).ToString($"F{Precision}", CultureInfo.InvariantCulture);
    internal Unit Length(double value) => Geometry.Unit.FromMm(value * Millimeters);
    internal string Step => Math.Pow(10, -Precision).ToString(CultureInfo.InvariantCulture);

    public string Unit { get; init; } = "cm";
    public double GridMillimeters { get; init; } = 1;
    public int GuideTolerance { get; init; } = 5;

    internal WorkspacePreferences Normalize() => this with
    {
        Precision = Math.Clamp(Precision, 0, 4),
        PropertyUnit = PropertyUnit is "cm" or "in" ? PropertyUnit : "mm",
        FavoritePaths = FavoritePaths ?? [],
        RecentFonts = RecentFonts ?? [],
        RecentColors = RecentColors ?? [],
        GridMillimeters = double.IsFinite(GridMillimeters) ? Math.Clamp(GridMillimeters, 0.1, 50) : 1,
        GuideTolerance = Math.Clamp(GuideTolerance, 0, 20),
        Unit = Unit is "mm" or "in" or "cm" ? Unit : "cm"
    };
}
