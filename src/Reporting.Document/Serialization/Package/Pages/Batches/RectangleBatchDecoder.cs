using System.Text.Json;
using Reporting.Geometry;
using Reporting.Layout.Primitives;

namespace Reporting.Layout.Internal;

internal static class RectangleBatchDecoder
{
    internal static void Read(ref Utf8JsonReader reader, List<LayoutPrimitive> items, RepDocLimits limits,
        ref int remaining, CancellationToken token)
    {
        if (remaining == 0 || !reader.Read() || reader.TokenType != JsonTokenType.StartObject ||
            JsonSerializer.Deserialize<LayoutPrimitive>(ref reader, PackageJson.Options) is not DrawRectanglePrimitive first)
        {
            throw new InvalidDataException("Expected a rectangle batch header.");
        }
        RectangleBatch.Validate(first.Bounds);
        items.Add(first);
        int length = 1;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            token.ThrowIfCancellationRequested();
            if (length >= limits.MaxRectanglesPerBatch || items.Count >= limits.MaxPrimitivesPerPage || remaining == 0)
                throw new InvalidDataException("Rectangle batch exceeds the declared or configured limit.");

            var bounds = new Rectangle(new Unit(reader.GetInt32()), Next(ref reader), Next(ref reader), Next(ref reader));
            RectangleBatch.Validate(bounds);
            items.Add(first with { Bounds = bounds });
            length++;
            remaining--;
        }
        if (length < 2 || reader.TokenType != JsonTokenType.EndArray)
            throw new InvalidDataException("Incomplete rectangle batch.");
    }

    private static Unit Next(ref Utf8JsonReader reader) =>
        reader.Read() ? new Unit(reader.GetInt32()) : throw new InvalidDataException("Incomplete rectangle coordinates.");
}
