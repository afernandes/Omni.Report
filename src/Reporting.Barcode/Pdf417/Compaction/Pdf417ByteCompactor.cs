namespace Reporting.Barcode;

internal static class Pdf417ByteCompactor
{
    internal static void Append(ReadOnlySpan<byte> bytes, List<int> words)
    {
        words.Add(bytes.Length % 6 == 0 ? 924 : 901);
        Span<int> group = stackalloc int[5];
        while (bytes.Length >= 6)
        {
            long number = 0;
            foreach (byte value in bytes[..6]) number = (number << 8) | value;
            for (int i = 4; i >= 0; i--)
            {
                group[i] = (int)(number % 900);
                number /= 900;
            }
            foreach (int word in group) words.Add(word);
            bytes = bytes[6..];
        }
        foreach (byte value in bytes) words.Add(value);
    }
}
