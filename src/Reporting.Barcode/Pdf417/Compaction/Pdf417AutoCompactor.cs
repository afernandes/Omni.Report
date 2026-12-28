namespace Reporting.Barcode;

internal static class Pdf417AutoCompactor
{
    internal static void Append(ReadOnlySpan<byte> bytes, List<int> words)
    {
        while (!bytes.IsEmpty)
        {
            int digits = DigitCount(bytes);
            if (digits >= 13)
            {
                Pdf417NumericCompactor.Append(bytes[..digits], words);
                bytes = bytes[digits..];
                continue;
            }

            int length = TextLength(bytes);
            if (length >= 5 || length == bytes.Length)
            {
                Pdf417TextCompactor.Append(bytes[..length], words);
            }
            else
            {
                // Keep short ASCII runs within a binary segment to avoid repeated mode switches.
                length = 1;
                while (length < bytes.Length && DigitCount(bytes[length..]) < 13 && TextLength(bytes[length..]) < 5)
                    length++;
                Pdf417ByteCompactor.Append(bytes[..length], words);
            }
            bytes = bytes[length..];
        }
    }

    private static int DigitCount(ReadOnlySpan<byte> bytes)
    {
        int i = 0;
        while (i < bytes.Length && char.IsAsciiDigit((char)bytes[i])) i++;
        return i;
    }

    private static int TextLength(ReadOnlySpan<byte> bytes)
    {
        int i = 0;
        while (i < bytes.Length && Pdf417TextCompactor.Supports(bytes[i]))
        {
            int digits = DigitCount(bytes[i..]);
            if (digits >= 13) break;
            i += Math.Max(1, digits);
        }
        return i;
    }
}
