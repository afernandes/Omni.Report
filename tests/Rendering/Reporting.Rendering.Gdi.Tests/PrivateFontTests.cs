using System.Runtime.Versioning;
using Reporting.Fonts;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering.Gdi;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Gdi.Tests;

[SupportedOSPlatform("windows")]
public sealed class PrivateFontTests : IReportFontResolver
{
    private readonly ReportFontFace _face = new("Arial", FontStyle.Regular,
        File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf")), false);

    public bool Strict => true;
    public bool IsAvailable(string family) => family == _face.Family;
    public IReadOnlyList<ReportFontFace> Faces => [_face];
    public ReportFontResolution Resolve(Font font) => new(_face.Family, _face.Style, _face, false, false);

    [Fact]
    public void DrawText_PrivateFace_MeasuresAndPrintsToMemory()
    {
        using var scope = ReportFonts.Use(this);
        using var renderer = new GdiRenderingContext();
        var style = new TextStyle(new Font("Arial", 12), Color.Black);
        renderer.BeginPage(PageSetup.A4Portrait);
        Assert.True(renderer.MeasureText("Ação", style).Width.Mils > 0);
        renderer.DrawText("Ação", new Rectangle(1.Mm(), 1.Mm(), 40.Mm(), 10.Mm()), style);
        renderer.EndPage();
        var page = Assert.Single(renderer.Pages);
        Assert.Contains(Enumerable.Range(0, 60), y =>
            Enumerable.Range(0, 160).Any(x => page.GetPixel(x, y).R < 128));
    }
}
