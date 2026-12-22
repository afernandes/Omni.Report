using System.IO.Compression;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Tests;
using Xunit;

namespace Reporting.Document.Tests;

public sealed class RepDocPageSourceTests
{
    private static RenderedReport Report(int count = 3) => new("Orders", new(Enumerable.Range(1, count)
        .Select(i => new RenderedPage(i, PhysicalPageSetup.A4Portrait, new([new DrawTextPrimitive
        {
            Text = $"Order {i}",
            Style = TextStyle.Default,
            BookmarkId = i == 1 ? "bm-orders" : null
        }])))));

    private static MemoryStream Save(int count = 3)
    {
        var stream = new MemoryStream();
        RenderedReportFile.Save(Report(count), stream);
        stream.Position = 0;
        return stream;
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(1048576, true)]
    public void OpenPages_RepeatedContent_RespectsBudgetAndPreservesNumbers(int budget, bool reuse)
    {
        var first = Report().Pages[0];
        var last = first with { PageNumber = 1024 };
        using var input = new MemoryStream();
        RenderedReportFile.Save(new RenderedReport("Repeated", new([first, last])), input);
        input.Position = 0;
        using var package = RenderedReportFile.OpenPackage(input, new() { MaxPageCacheBytes = budget });
        using var pages = package.OpenPages([1, 0, 1]);
        var actual = pages.ToArray();
        Assert.Equal([last, first, last], actual);
        Assert.Equal(reuse, ReferenceEquals(actual[0].Primitives[0], actual[1].Primitives[0]));
        using var independent = package.OpenPages();
        Assert.NotSame(actual[0].Primitives[0], independent[0].Primitives[0]);
    }

    [Fact]
    public void OpenPages_DifferentContent_ReusesOnlyMatchingPages()
    {
        using var input = Save();
        using var package = RenderedReportFile.OpenPackage(input);
        using var pages = package.OpenPages();
        var firstPass = pages.ToArray();
        Assert.Equal(Report().Pages.ToArray(), firstPass);
        for (int i = 0; i < pages.Count; i++)
        {
            Assert.Same(firstPass[i].Primitives[0], pages[i].Primitives[0]);
        }
    }

    [Theory]
    [InlineData("width")]
    [InlineData("additionalRectangles")]
    public void OpenPages_IdenticalBodyWithInvalidDescriptor_RejectsSecondEntry(string property)
    {
        using var input = Save(2);
        using var changed = PackageMutation.Rewrite(input, entries =>
        {
            entries["pages/000001.json"] = entries["pages/000000.json"].DeepClone();
            entries["index.json"][1]![property] = 1;
        });
        using var package = RenderedReportFile.OpenPackage(changed);
        using var pages = package.OpenPages();
        Assert.Equal(1, pages[0].PageNumber);
        Assert.Throws<InvalidDataException>(() => pages[1]);
    }

    [Fact]
    public void OpenPages_RepeatedBodyWithStaleHash_VerifiesEveryEntry()
    {
        using var input = Save(3);
        using var damaged = PackageMutation.Rewrite(input, entries =>
            entries["pages/000002.json"]["primitives"]![0]!["text"] = "Order 2", updateHashes: false);
        using var package = RenderedReportFile.OpenPackage(damaged);
        using var pages = package.OpenPages([1, 2]);
        Assert.Equal(2, pages[0].PageNumber);
        Assert.Throws<InvalidDataException>(() => pages[1]);
    }

    [Fact]
    public void OpenPages_CancelledAfterFirstRead_RejectsRepeatedAccess()
    {
        using var input = Save();
        using var package = RenderedReportFile.OpenPackage(input);
        using var cancellation = new CancellationTokenSource();
        using var pages = package.OpenPages(cancellationToken: cancellation.Token);
        Assert.Equal(1, pages[0].PageNumber);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => pages[0]);
    }

    [Fact]
    public void GetPage_LastOf2273_DoesNotReadEarlierPagePayloads()
    {
        using var input = Save(2273);
        var bytes = input.ToArray();
        int lastName = bytes.AsSpan().IndexOf("pages/002272.json"u8);
        Assert.True(lastName > 0);
        using var tracked = new TrackedPackageStream(bytes);
        using var package = RenderedReportFile.OpenPackage(tracked);
        Assert.Equal(2273, package.PageCount);
        Assert.Equal("orders", Assert.Single(package.Sections).Label);
        Assert.Equal(2273, package.GetPage(2272).PageNumber);
        Assert.True(tracked.EarliestRead >= lastName - 30, $"Unexpected read at {tracked.EarliestRead}.");
        Assert.True(tracked.BytesRead < bytes.Length);
    }

    [Fact]
    public async Task OpenPages_ConcurrentSelections_RetainStorageAndReleaseIndependently()
    {
        using var stream = Save();
        using var source = RenderedReportFile.OpenPackage(stream);
        using var a = source.OpenPages([2, 0, 2]);
        using var b = source.OpenPages([1, 0]);
        source.Dispose();
        Assert.Throws<ObjectDisposedException>(() => source.GetPage(0));
        Assert.Throws<ObjectDisposedException>(() => source.OpenPages());
        var results = await Task.WhenAll(new[] { a, b }.Select(p => Task.Run(() => p.Select(x => x.PageNumber).ToArray())));
        Assert.Equal([3, 1, 3], results[0]);
        Assert.Equal([2, 1], results[1]);
        a.Dispose();
        a.Dispose();
        Assert.Throws<ObjectDisposedException>(() => a[0]);
        Assert.Equal(2, b[0].PageNumber);
        b.Dispose();
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void Validate_UnrequestedDamagedPage_OpensHealthySelectionButFailsFullScan()
    {
        using var original = Save();
        using var changed = PackageMutation.Rewrite(original,
            entries => entries["pages/000001.json"]["pageNumber"] = 9, updateHashes: false);
        using var source = RenderedReportFile.OpenPackage(changed);
        source.Validate([2, 0]);
        Assert.Throws<InvalidDataException>(() => source.Validate());
        Assert.Throws<InvalidDataException>(() => source.GetPage(1));
        Assert.Throws<InvalidDataException>(() => source.Materialize());
    }

    [Fact]
    public void OpenPackage_NonSeekableOrEmbeddedInput_LeavesOriginalStreamOpen()
    {
        using var original = Save();
        using var sequential = new TrackedPackageStream(original.ToArray(), false);
        using var package = RenderedReportFile.OpenPackage(sequential);
        Assert.Equal(Report(), package.Materialize());
        Assert.True(sequential.CanRead);
        using var prefixed = new MemoryStream();
        prefixed.WriteByte(1);
        RenderedReportFile.SavePackage(package, prefixed);
        prefixed.Position = 1;
        Assert.Equal(Report(), RenderedReportFile.Load(prefixed));
        Assert.True(prefixed.CanRead);
    }

    [Fact]
    public void OpenPackage_SeparateBudgets_RejectsOverLimitInputAndAllowsLazyAccess()
    {
        using var input = Save();
        var limits = new RepDocLimits { MaxMaterializedBytes = 10 };
        using var source = RenderedReportFile.OpenPackage(input, limits);
        Assert.Equal(2, source.GetPage(1).PageNumber);
        Assert.Throws<InvalidDataException>(() => source.Materialize());
        foreach (var budget in new[]
        {
            limits with { MaxPages = 2 }, limits with { MaxPageBytes = 5 },
            limits with { MaxMetadataBytes = 10 }, limits with { MaxExpandedBytes = 100 },
            limits with { MaxBytes = 100 }
        })
        {
            using var copy = new MemoryStream(input.ToArray());
            Assert.Throws<InvalidDataException>(() => RenderedReportFile.OpenPackage(copy, budget));
            Assert.Throws<InvalidDataException>(() => RenderedReportFile.SavePackage(Report(), Stream.Null, budget));
        }
    }

    [Fact]
    public void OpenPages_CancellationAndInvalidIndexes_InterruptSelectionAndWriting()
    {
        using var stream = Save();
        using var source = RenderedReportFile.OpenPackage(stream);
        Assert.Throws<ArgumentOutOfRangeException>(() => source.OpenPages([-1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.GetPage(3));
        using var cancellation = new CancellationTokenSource();
        using var pages = source.OpenPages(cancellationToken: cancellation.Token);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => pages[0]);
        Assert.Throws<OperationCanceledException>(() => source.Validate(cancellationToken: cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            RenderedReportFile.SavePackage(source, Stream.Null, cancellationToken: cancellation.Token));
    }

    [Theory]
    [InlineData("../manifest.json")]
    [InlineData("manifest.json")]
    [InlineData("pages/000009.json")]
    public void OpenPackage_UnexpectedOrDuplicateName_RejectsDirectory(string name)
    {
        using var input = Save();
        using (var zip = new ZipArchive(input, ZipArchiveMode.Update, leaveOpen: true))
        {
            zip.GetEntry("pages/000002.json")!.Delete();
            using var part = zip.CreateEntry(name).Open();
            part.Write("{}"u8);
        }
        input.Position = 0;
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.OpenPackage(input));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void OpenPackage_LegacyJson_RejectsUnsupportedFormat(int version)
    {
        using var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            $$"""{"format":"Omni.Report.Document","version":{{version}},"name":"Old","pageCount":0,"pages":[],"diagnostics":[]}"""));
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.OpenPackage(input));
    }

    [Fact]
    public void Validate_RehashedInconsistentSection_FailsOnlyWhenComparingTheWholeMap()
    {
        using var original = Save();
        using var changed = PackageMutation.Rewrite(original, entries =>
            entries["sections.json"][0]!["label"] = "Missing bookmark");
        using var package = RenderedReportFile.OpenPackage(changed);
        package.Validate([0]);
        Assert.Throws<InvalidDataException>(() => package.Validate());
        Assert.Throws<InvalidDataException>(() => package.Materialize());
    }

    [Fact]
    public void OpenPackage_AlteredIndex_RejectsInvalidMetadataBeforePageAccess()
    {
        using var original = Save();
        using var changed = PackageMutation.Rewrite(original, entries =>
            entries["index.json"][0]!["width"] = 42, updateHashes: false);
        Assert.Throws<InvalidDataException>(() => RenderedReportFile.OpenPackage(changed));
    }

    [Fact]
    public async Task OpenUploadAsync_BoundedCopy_RemainsAvailableAfterUploadCloses()
    {
        using var stream = Save();
        var budget = new RepDocLimits { MaxBytes = (int)stream.Length, MaxMaterializedBytes = 1 };
        using var package = await RenderedReportFile.OpenUploadAsync(stream, budget);
        Assert.True(stream.CanRead);
        stream.Dispose();
        Assert.Equal(3, package.GetPage(2).PageNumber);
        Assert.False(package.CanMaterialize(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => package.CanMaterialize(2, 2));
        using var oversized = Save();
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            RenderedReportFile.OpenUploadAsync(oversized, budget with { MaxBytes = 10 }));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            RenderedReportFile.OpenUploadAsync(oversized, cancellationToken: canceled.Token));
    }

    [Fact]
    public void OpenPackage_EmptyDocument_RoundTripsWithoutInventingPages()
    {
        using var input = Save(0);
        using var source = RenderedReportFile.OpenPackage(input);
        Assert.Empty(source.Sections);
        Assert.Equal(Report(0), source.Materialize());
    }
}
