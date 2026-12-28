using System.Numerics;

namespace Reporting.Barcode;

internal static class Pdf417NumericCompactor
{
    internal static void Append(ReadOnlySpan<byte> digits, List<int> words)
    {
        words.Add(902);
        Span<int> buffer = stackalloc int[15];
        while (!digits.IsEmpty)
        {
            int length = Math.Min(44, digits.Length);
            BigInteger number = 1; // Sentinel preserves leading zeros in each group.
            foreach (byte digit in digits[..length])
            {
                if (!char.IsAsciiDigit((char)digit)) throw new ArgumentException("Numeric mode requires ASCII digits.");
                number = number * 10 + (digit - '0');
            }
            int start = buffer.Length;
            while (number > 0)
            {
                number = BigInteger.DivRem(number, 900, out var remainder);
                buffer[--start] = (int)remainder;
            }
            foreach (int word in buffer[start..]) words.Add(word);
            digits = digits[length..];
        }
    }
}
