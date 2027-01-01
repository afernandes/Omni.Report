using System.IO.Compression;
using Reporting.Layout;
using Reporting.Paper;
using Xunit;

namespace Reporting.Document.Tests;

public sealed class PageFormPackageTests
{
    private static readonly byte[] Artwork = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAYAAADED76LAAAAFElEQVR4nGP4z8DQgIwZ0MHIUAAASN4v4QczbScAAAAASUVORK5CYII=");

    private static RenderedReport CreateReport()
    {
        var setup = PhysicalPageSetup.A4Portrait with
        {
            Form = new PageForm(Artwork) { Destinations = PageFormDestination.Digital },
            Watermark = new PageWatermark { Image = new WatermarkImage(Artwork.ToArray()) }
        };
        return new RenderedReport("Sheets", new([
            new RenderedPage(1, PhysicalPageSetup.A4Portrait, default),
            new RenderedPage(2, setup, default),
            new RenderedPage(3, setup, default)
        ]));
    }

    [Fact]
    public void OpenPackage_MixedSheets_SharesOneResourceAcrossRolesAndSelections()
    {
        using var stream = new MemoryStream();
        RenderedReportFile.Save(CreateReport(), stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            Assert.Single(archive.Entries, entry => entry.FullName.StartsWith("wm/", StringComparison.Ordinal));
        }
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream);
        Assert.Equal(5, package.Version);
        Assert.True(package.HasPageForms);
        Assert.Null(package.GetPage(0).PageSetup.Form);
        using var selected = package.OpenPages([2, 1, 2]);
        foreach (var page in selected)
        {
            Assert.Equal(Artwork, page.PageSetup.Form!.Data.ToArray());
            Assert.Equal(page.PageSetup.Form.Data, page.PageSetup.Watermark!.Image!.Data);
        }
    }

    [Fact]
    public void OpenPackage_RestrictedFormBudgets_RejectsOnWriteAndOnIndexedRead()
    {
        var report = CreateReport();
        using var stream = new MemoryStream();
        var bytes = new RepDocLimits { MaxFormBytes = Artwork.Length - 1 };
        var pixels = new RepDocLimits { MaxFormPixels = 63 };
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.SavePackage(report, Stream.Null, bytes));
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.SavePackage(report, Stream.Null, pixels));
        RenderedReportFile.Save(report, stream);
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.OpenPackage(stream, bytes));
        stream.Position = 0;
        using var package = RenderedReportFile.OpenPackage(stream, pixels);
        Assert.Null(package.GetPage(0).PageSetup.Form);
        Assert.Throws<InvalidDataException>(() => package.GetPage(1));
    }
}
