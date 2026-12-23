namespace Reporting.Barcode.Gs1;

/// <summary>Encodes validated element strings. The profile applies to the final printed dimensions.</summary>
public static class Gs1Encoder
{
    public static BarcodeEncodingResult Encode(Gs1Data data, DataMatrixOptions? options = null,
        Gs1DigitalLink? digitalLink = null, QrErrorCorrection correction = QrErrorCorrection.Medium)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Issues.FirstOrDefault() is { } issue) return new(issue.Code, issue.Message);
        if (data.Target is Gs1Target.DigitalLinkQr or Gs1Target.DigitalLinkDataMatrix)
        {
            if (digitalLink is null) return new("GS112", "The host must configure a Digital Link base address.");
            string uri = digitalLink.Build(data);
            IBarcodeEncoder encoder = data.Target == Gs1Target.DigitalLinkQr
                ? new QrBarcodeEncoder(correction) : new DataMatrixBarcodeEncoder(options ?? new());
            var encoded = BarcodeEncoderRegistry.TryEncode(encoder, uri);
            return encoded.Geometry is { } geometry ? new(geometry, BarcodeFamily.Matrix, uri) : encoded;
        }
        try
        {
            return data.Target == Gs1Target.Code128
                ? new(Gs1Code128.Encode(data.Tokens), BarcodeFamily.Linear)
                : new(DataMatrixEncoder.EncodeGs1(data.Tokens, options ?? new()), BarcodeFamily.Matrix);
        }
        catch (BarcodeCapacityException)
        {
            return data.Target == Gs1Target.Code128
                ? new("GS115", "GS1-128 allows up to 48 data characters including separators.")
                : new("BAR003", "The value exceeds capacity. Choose a larger symbol or automatic sizing.");
        }
        catch (ArgumentException)
        {
            return new("BAR002", "Check the matrix dimensions and quiet zone.");
        }
    }

    /// <summary>Checks the actual symbol area excluding the caption. Width and height follow the paper axes.</summary>
    public static Gs1Issue? CheckPrint(Gs1Data data, BarcodePrintAnalysis analysis, double angle = 0)
    {
        data.EnsureValid();
        bool rotated = angle is 90 or 270;
        var x = analysis.ModuleMillimeters;
        if (data.Target == Gs1Target.Code128)
        {
            double width = rotated ? analysis.HeightMillimeters : analysis.WidthMillimeters;
            double height = rotated ? analysis.WidthMillimeters : analysis.HeightMillimeters;
            if (width > 165.10) return new("GS116", null, -1, "GS1-128 including quiet zones must not exceed 165.10 mm.");
            if (analysis.QuietZoneModules < 10) return new("GS117", null, -1, "GS1-128 requires ten blank modules on both sides.");
            if (data.Profile == Gs1Profile.GeneralDistribution)
            {
                if (height < 31.75) return new("GS118", null, -1, "Distribution requires bars at least 31.75 mm high.");
                if (x is < 0.495 or > 1.016) return new("GS119", null, -1, "Distribution GS1-128 requires modules from 0.495 to 1.016 mm.");
            }
        }
        else
        {
            if (data.Target == Gs1Target.DigitalLinkQr && analysis.QuietZoneModules < 4)
                return new("GS123", null, -1, "QR Code requires four blank modules on every side.");
            if (analysis.LowMargin) return new("GS117", null, -1, "Allow at least one blank module on every side.");
            if (data.Profile == Gs1Profile.RetailPointOfSale && x is < 0.396 or > 0.743)
                return new("GS120", null, -1, "Retail 2D symbols require modules from 0.396 to 0.743 mm.");
            if (data.Profile == Gs1Profile.GeneralDistribution && x is < 0.743 or > 0.990)
                return new("GS121", null, -1, "Distribution GS1 DataMatrix requires modules from 0.743 to 0.990 mm.");
        }
        return null;
    }
}
