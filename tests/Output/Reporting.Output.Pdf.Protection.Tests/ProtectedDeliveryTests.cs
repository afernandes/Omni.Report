using Microsoft.Extensions.DependencyInjection;
using PdfSharp.Pdf.IO;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Protection.Tests;

public sealed class ProtectedDeliveryTests
{
    [Fact]
    public void AddPdfProtection_FluentDefaults_PreservesOrdinaryOutputAndScopedAuthorization()
    {
        var services = new ServiceCollection();
        var renderer = new SkiaPdfExporter();
        services.AddSingleton<IReportExporter>(renderer);
        var options = new PdfProtectionOptions { Defaults = new PdfPermissions { AllowCopy = true } };
        var configured = options.WithDefaults(p => p.Printing(PdfPrintingPermission.HighQuality).AllowCopy(false));
        services.AddPdfProtection<TestProtectionPolicy>(configured);
        Assert.True(options.Defaults.AllowCopy);
        Assert.False(configured.Defaults.AllowCopy);
        Assert.Equal(PdfPrintingPermission.HighQuality, configured.Defaults.Printing);
        Assert.Same(renderer, Assert.Single(services, item => item.ServiceType == typeof(IReportExporter)).ImplementationInstance);
        Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, item => item.ServiceType == typeof(PdfProtectionProvider)).Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, item => item.ServiceType == typeof(IPdfDownloadPolicy)).Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, item => item.ServiceType == typeof(ProtectedPdfExporter)).Lifetime);
    }

    [Fact]
    public async Task ExportAsync_FluentSelection_KeepsHostOptionsAndReportsOrderedStages()
    {
        var report = await new Sample40_Shipping().Build().PaginateAsync();
        using var provider = new PdfProtectionProvider();
        var stages = new StageRecorder();
        var exporter = new SkiaPdfExporter(new() { Author = "Warehouse" })
            .WithProtection(provider, new TestProtectionPolicy());
        using var output = new MemoryStream();
        await exporter.ExportAsync(report, output, pdf => pdf.Title("Selected").ProtectionProgress(stages),
            selection: new PageRange(2, 3));
        Assert.Equal(Enum.GetValues<PdfProtectionStage>(), stages.Stages);
        output.Position = 0;
        using var file = PdfReader.Open(output, TestProtectionPolicy.Reader, PdfDocumentOpenMode.Import);
        Assert.Equal(2, file.PageCount);
        Assert.Equal("Warehouse", file.Info.Author);
        Assert.Equal("Selected", file.Info.Title);
    }

    [Fact]
    public async Task PrepareAsync_EqualLengthSubstitution_RejectsWrongPageNumbersAndReuse()
    {
        var report = await new Sample40_Shipping().Build().PaginateAsync();
        using var provider = new PdfProtectionProvider();
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        var operation = await exporter.PrepareAsync(new SkiaPdfExporter(), report.Name,
            report.PageCount, new PageRange(2, 3), new PdfPermissions(), default);
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            operation.ExportAsync(report, output, new PageRange(1, 2)));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            operation.ExportAsync(report, output, new PageRange(2, 3)));
        Assert.Equal(0, output.Length);
    }

    [Theory]
    [InlineData(PdfProtectionStage.Waiting)]
    [InlineData(PdfProtectionStage.Rendering)]
    [InlineData(PdfProtectionStage.Protecting)]
    [InlineData(PdfProtectionStage.Verifying)]
    [InlineData(PdfProtectionStage.Delivering)]
    public async Task ExportAsync_CancelAtBoundary_SuppressesDelivery(PdfProtectionStage stop)
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var provider = new PdfProtectionProvider();
        using var source = new CancellationTokenSource();
        var stages = new StageRecorder(stage =>
        {
            if (stage == stop) source.Cancel();
        });
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        using var output = new MemoryStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            exporter.ExportAsync(report, output, pdf => pdf.ProtectionProgress(stages), source.Token));
        Assert.Equal(stop, stages.Stages.Last());
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task ExportAsync_TransferFailure_RollsBackAndReleasesSlot()
    {
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var provider = new PdfProtectionProvider(new() { MaxConcurrentJobs = 1 });
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        using var broken = new FailingDeliveryStream();
        await Assert.ThrowsAsync<IOException>(() => exporter.ExportAsync(report, broken));
        Assert.Equal(0, broken.Length);
        using var next = new MemoryStream();
        await exporter.ExportAsync(report, next).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(next.Length > 0);
    }

    [Fact]
    public async Task DrawAsync_QueuedCancellation_DoesNotDrawOrReleaseAnotherJob()
    {
        using var provider = new PdfProtectionProvider(new() { MaxConcurrentJobs = 1 });
        var exporter = new ProtectedPdfExporter(provider, new TestProtectionPolicy());
        using var output = new MemoryStream();
        using var queued = new MemoryStream();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        var grant = PdfProtectionDecision.Protect(TestProtectionPolicy.Reader, TestProtectionPolicy.Owner);
        var first = provider.WriteAsync(grant, new PdfPermissions(), async stream =>
        {
            started.SetResult();
            await resume.Task;
            await new SkiaPdfExporter().ExportAsync(report, stream);
        }, output, null, default);
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var cancellation = new CancellationTokenSource();
            var waiting = exporter.DrawAsync("Queued", queued, _ => throw new InvalidOperationException(),
                cancellationToken: cancellation.Token);
            Assert.False(waiting.IsCompleted);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            Assert.False(first.IsCompleted);
            Assert.Equal(0, queued.Length);
        }
        finally
        {
            resume.TrySetResult();
            await first;
        }
    }
}
