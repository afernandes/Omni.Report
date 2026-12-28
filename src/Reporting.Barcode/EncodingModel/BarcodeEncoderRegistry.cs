namespace Reporting.Barcode;

/// <summary>Immutable encoder selection. Registered encoders must be safe to share between calls.</summary>
public sealed class BarcodeEncoderRegistry
{
    private readonly Dictionary<string, IBarcodeEncoder> _encoders;

    public static BarcodeEncoderRegistry Default { get; } = new(
        Enum.GetValues<BarcodeSymbology>().Select(s => (IBarcodeEncoder)new LinearBarcodeEncoder(s))
            .Append(new QrBarcodeEncoder()).Append(new DataMatrixBarcodeEncoder())
            .Append(new Pdf417BarcodeEncoder()));

    public BarcodeEncoderRegistry(IEnumerable<IBarcodeEncoder> encoders)
    {
        ArgumentNullException.ThrowIfNull(encoders);
        _encoders = new(StringComparer.OrdinalIgnoreCase);
        foreach (var encoder in encoders)
        {
            ArgumentNullException.ThrowIfNull(encoder);
            ArgumentException.ThrowIfNullOrWhiteSpace(encoder.Name);
            _encoders.Add(encoder.Name, encoder);
        }
    }

    /// <summary>Returns a separate registry with a new or replacement encoder.</summary>
    public BarcodeEncoderRegistry With(IBarcodeEncoder encoder)
    {
        ArgumentNullException.ThrowIfNull(encoder);
        return new(_encoders.Values.Where(e => !_encoders.Comparer.Equals(e.Name, encoder.Name)).Append(encoder));
    }

    public BarcodeEncodingResult Encode(string name, string? value)
    {
        if (!_encoders.TryGetValue(name, out var encoder))
            return new("BAR008", "The barcode encoder is unavailable.");
        return TryEncode(encoder, value);
    }

    /// <summary>Uses a configured encoder for this value without copying the registry.</summary>
    public static BarcodeEncodingResult TryEncode(IBarcodeEncoder encoder, string? value)
    {
        ArgumentNullException.ThrowIfNull(encoder);
        if (string.IsNullOrEmpty(value))
            return new("BAR001", "The barcode value is empty.");
        try
        {
            var symbol = encoder.Encode(value);
            if (symbol.Bars.Count == 0) return new("BAR002", "The encoder produced an empty barcode.");
            return new(symbol, encoder.Family);
        }
        catch (BarcodeCapacityException)
        {
            return new("BAR003", "The barcode exceeds the selected capacity.");
        }
        catch (ArgumentException)
        {
            return new("BAR002", "The barcode value or configuration is invalid.");
        }
    }
}
