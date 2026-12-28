namespace Reporting.Barcode;

internal static class Pdf417ErrorCorrection
{
    private const int Modulus = 929;
    private static readonly int[][] Generators = Enumerable.Range(0, 9).Select(BuildGenerator).ToArray();

    // Coefficients in descending order, including the leading one.
    private static int[] BuildGenerator(int level)
    {
        int[] polynomial = new int[(2 << level) + 1];
        polynomial[0] = 1;
        int root = 1;
        for (int degree = 1; degree < polynomial.Length; degree++)
        {
            root = root * 3 % Modulus;
            for (int j = degree; j > 0; j--)
                polynomial[j] = (polynomial[j] + Modulus - root * polynomial[j - 1] % Modulus) % Modulus;
        }
        return polynomial;
    }

    internal static void Append(Span<int> words, Pdf417ErrorCorrectionLevel level)
    {
        var generator = Generators[(int)level];
        int dataLength = words.Length - generator.Length + 1;
        Span<int> remainder = stackalloc int[words.Length];
        words[..dataLength].CopyTo(remainder);
        remainder[dataLength..].Clear();
        for (int i = 0; i < dataLength; i++)
        {
            int factor = remainder[i];
            if (factor == 0) continue;
            for (int k = 1; k < generator.Length; k++)
                remainder[i + k] = (remainder[i + k] + Modulus - factor * generator[k] % Modulus) % Modulus;
        }
        for (int i = dataLength; i < words.Length; i++)
            words[i] = (Modulus - remainder[i]) % Modulus;
    }
}
