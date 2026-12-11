using Microsoft.AspNetCore.Components.Forms;

namespace Reporting.Designer.Blazor.PropertyEditing.Sections;

public partial class ImagePropertySection
{
    private async Task OnImageSelected(InputFileChangeEventArgs e)
    {
        var target = Context.Element;
        if (e.File is null)
        {
            return;
        }
        using var ms = new MemoryStream();
        await using var src = e.File.OpenReadStream(maxAllowedSize: 4 * 1024 * 1024);
        await src.CopyToAsync(ms);
        target.InlineImageData = ms.ToArray();
    }
}
