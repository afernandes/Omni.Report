using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace Reporting.Viewer.Blazor.Tests;

public partial class ReportViewerTests
{
    [Fact]
    public async Task Export_HostAcceptsStream_SkipsBrowserAndByteArrayCallback()
    {
        using var received = new MemoryStream();
        Stream? borrowed = null;
        bool fallback = false;
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, BuildSampleReport())
            .Add(v => v.OnExportStream, async delivery =>
            {
                borrowed = delivery.Content;
                Assert.Equal("application/pdf", delivery.ContentType);
                Assert.EndsWith(".pdf", delivery.FileName);
                await borrowed.CopyToAsync(received, delivery.CancellationToken);
                delivery.HandledByHost = true;
            })
            .Add(v => v.OnExported, _ => { fallback = true; }));

        await cut.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        Assert.True(received.ToArray().AsSpan().StartsWith("%PDF-"u8));
        Assert.False(borrowed!.CanRead);
        Assert.False(fallback);
        Assert.Empty(JSInterop.Invocations["omniViewer.download"]);
        Assert.Empty(cut.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task Export_HostInspectsStream_RewindsBeforeBrowserAndRetainsLegacyBytes()
    {
        using var received = new MemoryStream();
        JSInterop.SetupVoid("omniViewer.download", call =>
        {
            var reference = Assert.IsType<DotNetStreamReference>(call.Arguments[2]);
            reference.Stream.CopyTo(received);
            return true;
        }).SetVoidResult();
        ReportExportEventArgs? result = null;
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, BuildSampleReport())
            .Add(v => v.OnExportStream, delivery => { delivery.Content.ReadByte(); })
            .Add(v => v.OnExported, args => { result = args; }));

        await cut.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        Assert.True(result!.BrowserDownloadStarted);
        Assert.True(result.Bytes.AsSpan().StartsWith("%PDF-"u8));
        Assert.Equal(received.ToArray(), result.Bytes);
    }

    [Fact]
    public async Task Export_CancelDuringHostDelivery_ReleasesFileAndRestoresToolbar()
    {
        var entered = new TaskCompletionSource<Stream>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, BuildSampleReport())
            .Add(v => v.OnExportStream, async delivery =>
            {
                entered.SetResult(delivery.Content);
                await Task.Delay(Timeout.Infinite, delivery.CancellationToken);
            }));
        var exporting = cut.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        var file = Assert.IsType<FileStream>(await entered.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        await cut.Find(".output-progress button").ClickAsync(new MouseEventArgs());
        await exporting.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(File.Exists(file.Name));
        Assert.Empty(JSInterop.Invocations["omniViewer.download"]);
        Assert.Empty(cut.FindAll(".output-progress, [role=alert]"));
        Assert.False(cut.Find("button[title='Export PDF']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Export_DisposedDuringDelivery_CancelsHostAndDiscardsTemporaryFile()
    {
        var entered = new TaskCompletionSource<Stream>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = Render<ReportViewer>(p => p
            .Add(v => v.Report, BuildSampleReport())
            .Add(v => v.OnExportStream, async delivery =>
            {
                entered.SetResult(delivery.Content);
                await Task.Delay(Timeout.Infinite, delivery.CancellationToken);
            }));
        var exporting = cut.Find("button[title='Export PDF']").ClickAsync(new MouseEventArgs());
        var file = Assert.IsType<FileStream>(await entered.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        await DisposeComponentsAsync();
        await exporting.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(File.Exists(file.Name));
        Assert.Empty(JSInterop.Invocations["omniViewer.download"]);
    }
}
