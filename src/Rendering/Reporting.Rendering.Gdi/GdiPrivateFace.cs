using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Reporting.Fonts;

namespace Reporting.Rendering.Gdi;

/// <summary>GDI+ needs the font memory to outlive every font created from the collection.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal sealed class GdiPrivateFace
{
    private readonly PrivateFontCollection _collection = new();
    private readonly GCHandle _handle;
    private readonly FontFamily _family;

    internal GdiPrivateFace(ReportFontFace face)
    {
        _handle = GCHandle.Alloc(face.Data.ToArray(), GCHandleType.Pinned);
        _collection.AddMemoryFont(_handle.AddrOfPinnedObject(), face.Data.Length);
        _family = _collection.Families.Single();
    }

    internal Font Create(float size, FontStyle style, GraphicsUnit unit)
    {
        lock (_collection) return new Font(_family, size, style, unit);
    }

    ~GdiPrivateFace()
    {
        _family?.Dispose();
        _collection?.Dispose();
        if (_handle.IsAllocated) _handle.Free();
    }
}
