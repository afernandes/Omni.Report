using System.Text.Json;
using Reporting.Common;
using Reporting.Layout.Primitives;
using Reporting.Paper;

namespace Reporting.Layout.Internal;

internal static class PageDecoder
{
    internal static RenderedPage Decode(ReadOnlySpan<byte> bytes, int additional, RepDocLimits limits, CancellationToken token)
    {
        try
        {
            var reader = new Utf8JsonReader(bytes);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new JsonException();
            int? number = null;
            PhysicalPageSetup? setup = null;
            EquatableArray<LayoutPrimitive>? primitives = null;
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                token.ThrowIfCancellationRequested();
                string? key = reader.GetString();
                if (!reader.Read()) throw new JsonException();
                switch (key)
                {
                    case "pageNumber" when number is null:
                        number = reader.GetInt32();
                        break;
                    case "pageSetup" when setup is null:
                        setup = JsonSerializer.Deserialize<PhysicalPageSetup>(ref reader, PackageJson.Options)
                            ?? throw new JsonException();
                        break;
                    case "primitives" when primitives is null:
                        primitives = ReadPrimitives(ref reader, additional, limits, token);
                        break;
                    default:
                        throw new JsonException("Unexpected or duplicate page property.");
                }
            }
            if (reader.TokenType != JsonTokenType.EndObject || reader.Read() ||
                number is null || setup is null || primitives is null)
            {
                throw new JsonException();
            }
            return new RenderedPage(number.Value, setup, primitives.Value);
        }
        catch (Exception error) when (PackageJson.IsContentError(error))
        {
            throw new InvalidDataException("Invalid portable page.", error);
        }
    }

    private static EquatableArray<LayoutPrimitive> ReadPrimitives(ref Utf8JsonReader reader, int remaining,
        RepDocLimits limits, CancellationToken token)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException();
        // Never allocate from an untrusted descriptor. Grow only after validating each operation.
        var items = new List<LayoutPrimitive>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            token.ThrowIfCancellationRequested();
            if (items.Count >= limits.MaxPrimitivesPerPage)
                throw new InvalidDataException("Too many drawing operations.");

            if (reader.TokenType == JsonTokenType.StartArray)
            {
                RectangleBatchDecoder.Read(ref reader, items, limits, ref remaining, token);
                continue;
            }
            var item = JsonSerializer.Deserialize<LayoutPrimitive>(ref reader, PackageJson.Options)
                ?? throw new JsonException();
            if (item is DrawRectanglePrimitive rectangle) RectangleBatch.Validate(rectangle.Bounds);
            items.Add(item);
        }
        if (reader.TokenType != JsonTokenType.EndArray || remaining != 0)
            throw new InvalidDataException("Invalid drawing operation count.");
        return new(items);
    }
}
