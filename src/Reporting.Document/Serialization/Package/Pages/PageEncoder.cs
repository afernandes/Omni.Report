using System.Buffers;
using System.Text.Json;
using Reporting.Layout.Primitives;

namespace Reporting.Layout.Internal;

internal static class PageEncoder
{
    internal static byte[] Encode(RenderedPage page, RepDocLimits limits, CancellationToken token, out int additional)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writer.WriteNumber("pageNumber", page.PageNumber);
        writer.WritePropertyName("pageSetup");
        JsonSerializer.Serialize(writer, page.PageSetup, PackageJson.Options);
        writer.WriteStartArray("primitives");
        additional = 0;
        for (int i = 0; i < page.Primitives.Count;)
        {
            token.ThrowIfCancellationRequested();
            var item = page.Primitives[i];
            int length = item is DrawRectanglePrimitive first
                ? RectangleBatchEncoder.Write(writer, page.Primitives, i, first, limits, token)
                : 0;
            if (length == 0)
            {
                JsonSerializer.Serialize(writer, item, PackageJson.Options);
                length = 1;
            }
            additional += length - 1;
            i += length;
            if (writer.BytesCommitted + writer.BytesPending > limits.MaxPageBytes)
                throw new InvalidDataException("Page exceeds the configured limit.");
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }
}
