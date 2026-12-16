using Reporting.Layout;

namespace Reporting.Viewer.Blazor;

/// <summary>One document, one renderer, accessed only on the viewer dispatcher.</summary>
internal sealed class ViewerThumbnailCache(Func<int, RenderedPage> read, IPagePreviewRenderer renderer)
{
    private const int Capacity = 24;
    private const int ByteLimit = 8 * 1024 * 1024;
    private const string Prefix = "data:image/png;base64,";
    private readonly Dictionary<int, string> _images = [];
    private readonly LinkedList<int> _recent = [];
    private int _bytes;

    internal void Remove(int index)
    {
        if (!_images.Remove(index, out var image)) return;
        _bytes -= image.Length;
        _recent.Remove(index);
    }

    internal string Get(int index)
    {
        if (_images.TryGetValue(index, out var image))
        {
            _recent.Remove(index);
            _recent.AddLast(index);
            return image;
        }

        var page = read(index);
        var setup = page.ResolvePageSetup();
        if (setup.PageWidth.Mils <= 0 || setup.PageHeight.Mils <= 0)
            throw new InvalidOperationException("Invalid thumbnail page size.");

        // Fit the longer side inside a 2x preview without allocating a full-size bitmap.
        float dpi = Math.Min(320000f / setup.PageWidth.Mils, 248000f / setup.PageHeight.Mils);
        var png = renderer.RenderPng(page, dpi).Png;
        if (png.Length == 0 || Prefix.Length + ((long)png.Length + 2) / 3 * 4 > ByteLimit)
            throw new InvalidOperationException("Invalid thumbnail image size.");

        image = Prefix + Convert.ToBase64String(png);
        while (_images.Count >= Capacity || _bytes + image.Length > ByteLimit)
        {
            Remove(_recent.First!.Value);
        }
        _images.Add(index, image);
        _recent.AddLast(index);
        _bytes += image.Length;
        return image;
    }
}
