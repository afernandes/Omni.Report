using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Styling;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public void Render_OverlappingRoundedClips_UsesBothMasksAndRestoresTheOuterScope()
    {
        using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
        var outer = new Rectangle(5.Mm(), 5.Mm(), 25.Mm(), 30.Mm());
        var inner = new Rectangle(8.Mm(), 6.Mm(), 10.Mm(), 16.Mm());
        recorder.BeginPage(PageSetup.A4Portrait);
        recorder.PushClip(outer, 4.Mm());
        recorder.PushClip(inner, 2.Mm());
        recorder.DrawRectangle(outer, null, new BrushStyle(Color.Blue));
        recorder.DrawPath(path => path.MoveTo(inner.Location)
            .CubicTo(outer.Location, new Point(inner.Right, outer.Y), new Point(inner.Right, inner.Bottom)),
            PenStyle.Default, null);
        recorder.PopClip();
        recorder.DrawRectangle(outer, null, new BrushStyle(Color.Red));
        recorder.PopClip();
        recorder.DrawEllipse(inner, null, BrushStyle.Black);
        var viewer = Render<ReportViewer>(p => p.Add(v => v.Report, recorder.ToRenderedReport()));

        var outerGroup = viewer.Find(".page-svg rect[fill='red']").ParentElement!;
        var innerGroup = viewer.Find(".page-svg rect[fill='blue']").ParentElement!;
        var outerMask = outerGroup.GetAttribute("clip-path");
        var innerMask = innerGroup.GetAttribute("clip-path");
        Assert.NotNull(outerMask);
        Assert.NotNull(innerMask);
        Assert.NotEqual(outerMask, innerMask);
        Assert.Equal(outerMask, innerGroup.ParentElement!.GetAttribute("clip-path"));
        var curve = viewer.Find(".page-svg g[clip-path] path[d*='C']");
        Assert.Equal(innerMask, curve.ParentElement!.GetAttribute("clip-path"));
        foreach (var reference in new[] { outerMask, innerMask })
        {
            var clipId = reference[5..^1];
            Assert.NotNull(viewer.Find($"[id='{clipId}'] rect[rx][ry]"));
        }
        Assert.Null(viewer.Find(".page-svg ellipse").Closest("g[clip-path]"));
    }

    [Fact]
    public async Task Export_RecordedCertificate_DisplaysAndExportsTheVectorOrnament()
    {
        using var metrics = new SkiaRenderingContext();
        var report = Sample05_CanvasLowLevel.Record(metrics);
        byte[]? exported = null;
        var viewer = Render<ReportViewer>(parameters => parameters.Add(v => v.Report, report)
            .Add(v => v.OnExported, args => { exported = args.Bytes; }));

        Assert.Contains(viewer.FindAll(".page-svg text"), node => node.TextContent == "CERTIFICADO");
        var strokes = viewer.FindAll(".page-svg path[stroke='#966C29']");
        Assert.Equal(2, strokes.Count(path => !path.GetAttribute("d")!.EndsWith('Z')));
        var diamond = Assert.Single(strokes, path => path.GetAttribute("d")!.EndsWith('Z'));
        var fill = viewer.Find(".page-svg path[fill='#966C29']");
        Assert.Equal(diamond.GetAttribute("d"), fill.GetAttribute("d"));

        await viewer.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        using var pdf = PdfDocument.Open(exported!);
        Assert.Equal(2, pdf.NumberOfPages);
        var certificate = pdf.GetPage(1);
        Assert.Contains("CERTIFICADO", certificate.Text);
        Assert.Contains("FATURA", pdf.GetPage(2).Text);

        // The ornament occupies the strip at y = 78 mm from the top of the A4 page.
        var ornament = certificate.Paths.Where(path => path.GetBoundingRectangle() is { } box
            && box.Left > 180 && box.Right < 415
            && box.Bottom > certificate.Height - 229 && box.Top < certificate.Height - 213).ToArray();
        Assert.Equal(2, ornament.Count(path => path.IsStroked && path.GetBoundingRectangle()!.Value.Height < 1));
        Assert.Contains(ornament, path => path.IsFilled && path.GetBoundingRectangle()!.Value.Height > 10);
        Assert.Contains(ornament, path => path.IsStroked && path.GetBoundingRectangle()!.Value.Height > 10);
    }
}
