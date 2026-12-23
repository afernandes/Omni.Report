using System.Text;

namespace Reporting.Barcode;

/// <summary>Encodes classic Data Matrix ECC200 as black module runs with a quiet zone.</summary>
public static class DataMatrixEncoder
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    /// <summary>Encodes digit pairs, ASCII and Latin-1 upper shifts. Non-ASCII UTF-8 includes ECI 26.</summary>
    public static BarcodeGeometry Encode(string value, DataMatrixOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        options ??= new();
        options.Validate();
        if (value.Length > 3116) throw new BarcodeCapacityException();

        bool eci = options.TextEncoding == DataMatrixTextEncoding.Utf8 && !value.All(char.IsAscii);
        byte[] bytes;
        if (eci)
        {
            bytes = Utf8.GetBytes(value);
        }
        else
        {
            int maximum = options.TextEncoding == DataMatrixTextEncoding.Ascii ? 127 : 255;
            if (value.Any(c => c > maximum))
                throw new ArgumentException("Character outside the selected encoding.", nameof(value));
            bytes = Encoding.Latin1.GetBytes(value);
        }

        var payload = new List<byte>(bytes.Length + 2);
        if (eci) payload.AddRange([241, 27]);
        int prefix = payload.Count;
        AppendAscii(payload, bytes);
        if (payload.Count > prefix + bytes.Length + (bytes.Length <= 249 ? 2 : 3))
        {
            payload.RemoveRange(prefix, payload.Count - prefix);
            AppendBinary(payload, bytes);
        }
        return Finish(payload, options);
    }

    internal static BarcodeGeometry EncodeGs1(IReadOnlyList<Gs1.Gs1Token> tokens, DataMatrixOptions options)
    {
        options.Validate();
        var words = new List<byte>();
        foreach (var token in tokens)
        {
            if (token.IsFnc1)
                words.Add(232);
            else
                AppendAscii(words, Encoding.ASCII.GetBytes(token.Data!));
        }
        return Finish(words, options);
    }

    private static void AppendAscii(List<byte> payload, ReadOnlySpan<byte> bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            int current = bytes[i];
            if (current is >= 48 and <= 57 && i + 1 < bytes.Length && bytes[i + 1] is >= 48 and <= 57)
                payload.Add((byte)(130 + (current - 48) * 10 + bytes[++i] - 48));
            else if (current < 128)
                payload.Add((byte)(current + 1));
            else
            {
                payload.Add(235);
                payload.Add((byte)(current - 127));
            }
        }
    }

    /// <summary>Encodes raw bytes in Base 256 without converting them to text.</summary>
    public static BarcodeGeometry EncodeBytes(ReadOnlySpan<byte> data, DataMatrixOptions? options = null)
    {
        if (data.IsEmpty) throw new ArgumentException("Empty barcode payload.", nameof(data));
        options ??= new();
        options.Validate();
        var payload = new List<byte>();
        AppendBinary(payload, data);
        return Finish(payload, options);
    }

    private static void AppendBinary(List<byte> payload, ReadOnlySpan<byte> data)
    {
        int remaining = 1558 - payload.Count;
        if (data.Length > remaining - 2) throw new BarcodeCapacityException();
        payload.Add(231);
        void Write(int value) => payload.Add((byte)((value + 1 + (149 * (payload.Count + 1)) % 255) % 256));

        if (data.Length == remaining - 2) Write(0);
        else if (data.Length <= 249) Write(data.Length);
        else
        {
            Write(249 + data.Length / 250);
            Write(data.Length % 250);
        }
        foreach (byte value in data) Write(value);
    }

    private static BarcodeGeometry Finish(List<byte> payload, DataMatrixOptions options)
    {
        var symbol = DataMatrixSymbol.Select(options, payload.Count);
        var words = new byte[symbol.TotalWords];
        payload.CopyTo(words);
        if (payload.Count < symbol.Capacity) words[payload.Count] = 129;
        for (int i = payload.Count + 1; i < symbol.Capacity; i++)
        {
            int pad = 130 + (149 * (i + 1)) % 253;
            words[i] = (byte)(pad <= 254 ? pad : pad - 254);
        }
        DataMatrixParity.Append(words, symbol);
        return new DataMatrixPlacement(symbol).Draw(words, options.QuietZoneModules) with
        {
            DataCodewords = payload.Count,
            Capacity = symbol.Capacity
        };
    }
}
