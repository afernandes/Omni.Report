using Microsoft.AspNetCore.Components.Forms;

namespace Reporting.Designer.Blazor.PropertyEditing.Sections;

public partial class ImagePropertySection
{
    private const long MaxBytes = 4 * 1024 * 1024;
    private string? _uploadError;

    private async Task OnImageSelected(InputFileChangeEventArgs e)
    {
        var target = Context.Element;
        _uploadError = null;
        if (e.FileCount == 0) return;
        if (e.File.Size > MaxBytes)
        {
            _uploadError = "Choose an image up to 4 MB.";
            return;
        }
        try
        {
            using var ms = new MemoryStream();
            await using var src = e.File.OpenReadStream(maxAllowedSize: MaxBytes);
            await src.CopyToAsync(ms);
            target.InlineImageData = ms.ToArray();
        }
        catch (IOException)
        {
            _uploadError = "Could not read the selected image.";
        }
    }
}
