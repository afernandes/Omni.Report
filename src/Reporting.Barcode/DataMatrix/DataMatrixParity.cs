namespace Reporting.Barcode;

/// <summary>ECC200 Reed-Solomon blocks over GF(256), primitive polynomial 0x12D, first root 1.</summary>
internal static class DataMatrixParity
{
    private static readonly byte[] Powers = new byte[510];
    private static readonly byte[] Logs = new byte[256];

    static DataMatrixParity()
    {
        int value = 1;
        for (int i = 0; i < 255; i++)
        {
            Powers[i] = Powers[i + 255] = (byte)value;
            Logs[value] = (byte)i;
            value <<= 1;
            if (value >= 256) value ^= 0x12D;
        }
    }

    private static byte Product(byte a, byte b) =>
        a == 0 || b == 0 ? (byte)0 : Powers[Logs[a] + Logs[b]];

    internal static void Append(Span<byte> words, DataMatrixSymbol symbol)
    {
        int count = (symbol.TotalWords - symbol.Capacity) / symbol.Blocks;
        Span<byte> generator = stackalloc byte[count + 1];
        generator.Clear();
        generator[0] = 1;
        for (int degree = 1; degree <= count; degree++)
        {
            for (int i = degree; i > 0; i--)
                generator[i] ^= Product(generator[i - 1], Powers[degree]);
        }

        Span<byte> remainder = stackalloc byte[count];
        for (int block = 0; block < symbol.Blocks; block++)
        {
            // Stepping by block count also handles the two shorter blocks of 144 x 144.
            remainder.Clear();
            for (int i = block; i < symbol.Capacity; i += symbol.Blocks)
            {
                byte lead = (byte)(words[i] ^ remainder[0]);
                for (int j = 0; j < count - 1; j++)
                    remainder[j] = (byte)(remainder[j + 1] ^ Product(generator[j + 1], lead));
                remainder[^1] = Product(generator[count], lead);
            }
            for (int j = 0; j < count; j++)
                words[symbol.Capacity + j * symbol.Blocks + block] = remainder[j];
        }
    }
}
