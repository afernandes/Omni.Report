using System.Text.Json;
using Reporting.Common;
using Reporting.Layout.Primitives;

namespace Reporting.Layout.Internal;

internal static class RectangleBatchEncoder
{
    // Compare the entire record except Bounds. New styling and navigation fields participate automatically.
    internal static int Write(Utf8JsonWriter writer, EquatableArray<LayoutPrimitive> items, int start,
        DrawRectanglePrimitive first, RepDocLimits limits, CancellationToken token)
    {
        RectangleBatch.Validate(first.Bounds);
        int length = 1;
        int maximum = Math.Min(items.Count - start, limits.MaxRectanglesPerBatch);
        while (length < maximum && items[start + length] is DrawRectanglePrimitive next &&
            first == (next with { Bounds = first.Bounds }))
        {
            token.ThrowIfCancellationRequested();
            var bounds = next.Bounds;
            RectangleBatch.Validate(bounds);
            if (length == 1)
            {
                writer.WriteStartArray();
                JsonSerializer.Serialize<LayoutPrimitive>(writer, first, PackageJson.Options);
            }
            writer.WriteNumberValue(bounds.X.Mils);
            writer.WriteNumberValue(bounds.Y.Mils);
            writer.WriteNumberValue(bounds.Width.Mils);
            writer.WriteNumberValue(bounds.Height.Mils);
            length++;
        }
        if (length == 1) return 0;
        writer.WriteEndArray();
        return length;
    }
}
