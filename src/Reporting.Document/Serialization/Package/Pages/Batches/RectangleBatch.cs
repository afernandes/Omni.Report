using Reporting.Geometry;

namespace Reporting.Layout.Internal;

internal static class RectangleBatch
{
    internal static void Validate(Rectangle bounds)
    {
        // Negative origins are legal for clipped drawings. Edges must still fit a Unit.
        if (bounds.Width.Mils < 0 || bounds.Height.Mils < 0 ||
            (long)bounds.X.Mils + bounds.Width.Mils > int.MaxValue ||
            (long)bounds.Y.Mils + bounds.Height.Mils > int.MaxValue)
        {
            throw new InvalidDataException("Invalid rectangle geometry.");
        }
    }
}
