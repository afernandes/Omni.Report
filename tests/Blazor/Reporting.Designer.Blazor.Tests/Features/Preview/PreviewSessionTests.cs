using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Features.Preview;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class PreviewSessionTests
{
    private static async Task<PreparedReport> PrepareAsync(string name)
    {
        var report = ReportBuilder.Create(name).Detail(b => b.Height(10)).Build();
        return await new ReportPaginator().PrepareAsync(new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GenerateAsync_OlderRequestFinishesLast_KeepsLatestResult(bool fail)
    {
        using var session = new PreviewSession(new DesignerState());
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = CancellationToken.None;
        var older = session.GenerateAsync(async cancellation =>
        {
            token = cancellation;
            await release.Task;
            if (fail) throw new InvalidOperationException("Late provider error");
            return (await PrepareAsync("Previous"), 3);
        });
        var latest = await session.GenerateAsync(async _ => (await PrepareAsync("Latest"), 2));
        Assert.True(token.IsCancellationRequested);
        release.SetResult();
        Assert.Null(await older);
        Assert.Same(latest, session.Document);
        Assert.Equal("Latest", session.Document!.Name);
        Assert.Equal(2, session.PixelRatio);
        Assert.False(session.IsPreparing);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reset_UncooperativeProvider_DisposesLateResult(bool dispose)
    {
        using var session = new PreviewSession(new DesignerState());
        var candidate = await PrepareAsync("Late");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = session.GenerateAsync(async _ =>
        {
            await release.Task;
            return (candidate, 2);
        });

        if (dispose) session.Dispose();
        else session.Reset();
        release.SetResult();

        Assert.Null(await pending);
        Assert.Throws<ObjectDisposedException>(() => candidate.StorageBytes);
        Assert.Null(session.Document);
        Assert.Empty(session.Pages);
        Assert.Empty(session.Diagnostics);
        Assert.Equal(1, session.PixelRatio);
    }

    [Fact]
    public async Task GenerateAsync_SecondPrompt_ResolvesFirstWithoutCancellingOtherDesigner()
    {
        using var first = new PreviewSession(new DesignerState());
        using var second = new PreviewSession(new DesignerState());
        async Task<PreparedReport?> PromptAsync(PreviewSession session) =>
            await session.GenerateAsync(async _ =>
            {
                if (await session.PromptAsync() is null) return null;
                return (await PrepareAsync("Confirmed"), 1);
            });

        var original = PromptAsync(first);
        var other = PromptAsync(second);
        var replacement = PromptAsync(first);
        Assert.Null(await original.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(first.IsPrompting);
        first.Dispose();
        Assert.Null(await replacement.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(second.IsPrompting);
        second.CompletePrompt(new Dictionary<string, string?>());
        Assert.NotNull(await other.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(second.IsPrompting);
    }

    [Fact]
    public async Task Reset_PendingPrompt_CancelsReadsBeforeReleasingWaiter()
    {
        using var session = new PreviewSession(new DesignerState());
        bool? completedAtCancellation = null;
        var pending = session.GenerateAsync(async token =>
        {
            var prompt = session.PromptAsync();
            using var registration = token.Register(() => completedAtCancellation = prompt.IsCompleted);
            await prompt;
            return null;
        });

        session.Reset();

        Assert.Null(await pending.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(completedAtCancellation);
    }

    [Fact]
    public async Task GenerateAsync_ProviderTimeout_PropagatesAndPreservesPreviousPreview()
    {
        using var session = new PreviewSession(new DesignerState());
        var previous = await session.GenerateAsync(async _ => (await PrepareAsync("Original"), 1));
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            session.GenerateAsync(_ => throw new OperationCanceledException("Source timeout")));
        Assert.Same(previous, session.Document);
        Assert.False(session.IsPreparing);

        var next = await session.GenerateAsync(async _ => (await PrepareAsync("Next"), 2));
        Assert.Throws<ObjectDisposedException>(() => previous!.StorageBytes);
        Assert.Same(next, session.Document);
        session.Reset();
        Assert.Throws<ObjectDisposedException>(() => next!.StorageBytes);
    }
}
