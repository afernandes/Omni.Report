using System.Text;

namespace Reporting.Barcode;

/// <summary>Encodes full PDF417 with a blank border included in the vector geometry.</summary>
public static class Pdf417Encoder
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    public static BarcodeGeometry Encode(string value, Pdf417Options? options = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        options ??= new();
        options.Validate();
        if (value.Length > 2710) throw new BarcodeCapacityException();

        bool ascii = System.Text.Ascii.IsValid(value);
        if (options.TextEncoding == Pdf417TextEncoding.Ascii && !ascii ||
            options.TextEncoding == Pdf417TextEncoding.Latin1 && value.AsSpan().ContainsAnyExceptInRange('\0', '\u00ff'))
            throw new ArgumentException("The payload cannot be represented by the selected encoding.", nameof(value));

        var bytes = options.TextEncoding == Pdf417TextEncoding.Utf8 ? Utf8.GetBytes(value) : Encoding.Latin1.GetBytes(value);
        List<int> words = [];
        if (!ascii && options.TextEncoding == Pdf417TextEncoding.Utf8)
        {
            words.Add(927);
            words.Add(26);
        }
        switch (options.Compaction)
        {
            case Pdf417Compaction.Auto:
                int prefix = words.Count;
                Pdf417AutoCompactor.Append(bytes, words);
                int byteCost = 1 + bytes.Length / 6 * 5 + bytes.Length % 6;
                if (words.Count - prefix > byteCost)
                {
                    words.RemoveRange(prefix, words.Count - prefix);
                    Pdf417ByteCompactor.Append(bytes, words);
                }
                break;
            case Pdf417Compaction.Text:
                Pdf417TextCompactor.Append(bytes, words);
                break;
            case Pdf417Compaction.Numeric:
                Pdf417NumericCompactor.Append(bytes, words);
                break;
            case Pdf417Compaction.Byte:
                Pdf417ByteCompactor.Append(bytes, words);
                break;
        }
        return Pdf417SymbolWriter.Write(words, options);
    }

    /// <summary>Encodes arbitrary bytes without interpreting a character set or adding text ECI.</summary>
    public static BarcodeGeometry EncodeBytes(ReadOnlySpan<byte> value, Pdf417Options? options = null)
    {
        options ??= new();
        options.Validate();
        if (options.Compaction is not (Pdf417Compaction.Auto or Pdf417Compaction.Byte))
            throw new ArgumentException("Binary input requires Auto or Byte compaction.", nameof(options));
        if (value.IsEmpty) throw new ArgumentException("A binary payload is required.", nameof(value));
        if (value.Length > 1108) throw new BarcodeCapacityException();
        List<int> words = [];
        Pdf417ByteCompactor.Append(value, words);
        return Pdf417SymbolWriter.Write(words, options);
    }

    /// <summary>Accepts canonical padded Base64 without whitespace and encodes the decoded bytes.</summary>
    public static BarcodeGeometry EncodeBase64(string value, Pdf417Options? options = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        if (value.Length > 1480) throw new BarcodeCapacityException();
        Span<byte> buffer = stackalloc byte[1110];
        if (!Convert.TryFromBase64String(value, buffer, out int length) || Convert.ToBase64String(buffer[..length]) != value)
            throw new ArgumentException("Expected canonical Base64.", nameof(value));
        return EncodeBytes(buffer[..length], options);
    }
}
