using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Reporting.Authoring;
using SkiaSharp;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class WizardIdentity
{
    [Parameter, EditorRequired] public WizardBusinessOptions Options { get; set; } = default!;
    [Parameter] public EventCallback Changed { get; set; }

    private string? _error;
    private string? _preview;

    protected override void OnInitialized()
    {
        if (Options.Logo.Length > 0) _preview = LogoUrl(Options.Logo);
    }

    private static string LogoUrl(byte[] bytes) =>
        $"data:image/{(bytes[0] == 137 ? "png" : "jpeg")};base64,{Convert.ToBase64String(bytes)}";

    private Task NotifyAsync() => Changed.InvokeAsync();

    private async Task UploadAsync(InputFileChangeEventArgs args)
    {
        const int limit = 4 * 1024 * 1024;
        _error = null;
        if (args.File.Size > limit)
        {
            _error = "The logo must be at most 4 MB.";
            return;
        }
        Options.Uploading = true;
        try
        {
            await Changed.InvokeAsync();
            await using var stream = args.File.OpenReadStream(limit);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            using var data = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(data);
            if (codec?.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg)
                || (long)codec.Info.Width * codec.Info.Height > 16000000)
            {
                _error = "Choose a valid PNG or JPEG image up to 16 megapixels.";
                return;
            }
            Options.Logo = bytes;
            _preview = LogoUrl(bytes);
        }
        catch (IOException) { _error = "Could not read the logo."; }
        finally
        {
            Options.Uploading = false;
            await Changed.InvokeAsync();
        }
    }

    private async Task RemoveAsync()
    {
        _error = null;
        _preview = null;
        Options.Logo = [];
        await Changed.InvokeAsync();
    }
}
