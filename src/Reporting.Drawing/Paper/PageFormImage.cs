using System.Buffers.Binary;

namespace Reporting.Paper;

internal static class PageFormImage
{
    // Bound the decoded surface before passing the original bytes to a graphics backend.
    internal static void Validate(ReadOnlySpan<byte> data, int maxPixels)
    {
        if (data.Length > 16 * 1024 * 1024)
            throw new InvalidDataException("Page form image exceeds 16 MiB.");
        var (width, height) = Dimensions(data);
        if (width <= 0 || height <= 0 || (long)width * height > maxPixels)
            throw new InvalidDataException("Invalid or oversized page form image.");
    }

    private static (int Width, int Height) Dimensions(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 57 && data.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            BinaryPrimitives.ReadInt32BigEndian(data[8..]) == 13 &&
            data[12..16].SequenceEqual("IHDR"u8) && data[^8..^4].SequenceEqual("IEND"u8))
        {
            return (BinaryPrimitives.ReadInt32BigEndian(data[16..]), BinaryPrimitives.ReadInt32BigEndian(data[20..]));
        }

        if (data is not [0xff, 0xd8, .., 0xff, 0xd9]) return default;
        data = data[2..];
        while (data.Length >= 4 && data[0] == 0xff)
        {
            if (data[1] == 0xff)
            {
                data = data[1..];
                continue;
            }
            int length = BinaryPrimitives.ReadUInt16BigEndian(data[2..]);
            if (length < 2 || length + 2 > data.Length || data[1] is 0xda or 0xd9) break;
            if (length >= 8 && data[1] is 0xc0 or 0xc1 or 0xc2)
                return (BinaryPrimitives.ReadUInt16BigEndian(data[7..]), BinaryPrimitives.ReadUInt16BigEndian(data[5..]));
            data = data[(length + 2)..];
        }
        return default;
    }
}
