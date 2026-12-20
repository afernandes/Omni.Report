using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Reporting.Layout;
using Reporting.Viewer.Blazor;
using Reporting.Paper;
using Reporting.Styling;
using SkiaSharp;

namespace Reporting.Designer.Blazor.Components;

public partial class WatermarkEditor : IDisposable
{
    [Parameter, EditorRequired] public PageSetup Setup { get; set; } = PageSetup.A4Portrait;
    [Parameter] public bool Named { get; set; }
    [Parameter] public bool PreviewOnly { get; set; }
    [Parameter] public PageWatermark? Value { get; set; }
    [Parameter] public EventCallback<PageWatermark?> ValueChanged { get; set; }
    [Parameter] public EventCallback<bool> BusyChanged { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private bool _disposed;
    private string? _error;
    private string? _preview;
    private PageSetup? _previewSetup;

    protected override void OnParametersSet()
    {
        if (Setup == _previewSetup) return;
        _previewSetup = Setup;
        _preview = null;
        if (Value is null) return;
        // A roll has no final height while editing. Show a square sample of the roll.
        var page = Setup.IsContinuous ? Setup with { Paper = Setup.Paper with { Height = Setup.PageWidth } } : Setup;
        var renderer = Services.GetService(typeof(IPagePreviewRenderer)) as IPagePreviewRenderer ?? BrowserReportOutput.Default;
        var svg = renderer.RenderSvg(new RenderedPage(1, page, default)).SvgMarkup;
        _preview = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
    }

    public void Dispose() => _disposed = true;

    private Task Change(PageWatermark? value) => ValueChanged.InvokeAsync(value);
    private Task AddWatermark() => Change(new PageWatermark { Text = new WatermarkText("") });
    private Task SetText(WatermarkText? text) => Change(Value! with { Text = text });
    private Task SetImage(WatermarkImage? image) => Change(Value! with { Image = image });

    private Task UpdateText(Func<WatermarkText, WatermarkText> update)
        => Value?.Text is { } current ? SetText(update(current)) : Task.CompletedTask;

    private Task UpdateImage(Func<WatermarkImage, WatermarkImage> update)
        => Value?.Image is { } current ? SetImage(update(current)) : Task.CompletedTask;

    private Task SetFontStyle(FontStyle flag, bool enabled) => UpdateText(text => text with
    {
        Font = text.Font with { Style = enabled ? text.Font.Style | flag : text.Font.Style & ~flag }
    });

    private async Task UploadImage(InputFileChangeEventArgs args)
    {
        _error = null;
        await BusyChanged.InvokeAsync(true);
        try
        {
            await using var stream = args.File.OpenReadStream(4 * 1024 * 1024);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            using var data = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(data);
            if (codec?.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg))
            {
                _error = "Choose a valid PNG or JPEG image.";
                return;
            }
            if (!_disposed && Value is not null)
                await SetImage((Value.Image ?? new WatermarkImage(default)) with { Data = bytes });
        }
        catch (IOException)
        {
            _error = "Could not read the image. Choose a file up to 4 MB.";
        }
        finally
        {
            if (!_disposed) await BusyChanged.InvokeAsync(false);
        }
    }
}
