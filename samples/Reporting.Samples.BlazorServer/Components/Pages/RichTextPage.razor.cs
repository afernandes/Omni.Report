using Microsoft.AspNetCore.Components;
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports.RichText;

namespace Reporting.Samples.BlazorServer.Components.Pages;

public partial class RichTextPage : IDisposable
{
    [Parameter] public string Example { get; set; } = string.Empty;

    private RichTextExample? _example;
    private PreparedReport? _document;
    private CancellationTokenSource? _loading;

    protected override async Task OnParametersSetAsync()
    {
        ClearDocument();
        _example = RichTextExample.All.FirstOrDefault(e => e.Slug == Example);
        if (_example is null) return;

        _loading = new CancellationTokenSource();
        var token = _loading.Token;
        try
        {
            var document = await RichTextPreview.PrepareAsync(_example.Build(), token);
            if (token.IsCancellationRequested) document.Dispose();
            else _document = document;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    public void Dispose() => ClearDocument();

    private void ClearDocument()
    {
        _loading?.Cancel();
        _loading?.Dispose();
        _loading = null;
        _document?.Dispose();
        _document = null;
    }
}
