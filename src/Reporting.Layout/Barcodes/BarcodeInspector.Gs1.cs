using Reporting.Barcode;
using Reporting.Barcode.Gs1;
using Reporting.Geometry;
using Reporting.Rendering;
using Reporting.Elements;

namespace Reporting.Layout;

public static partial class BarcodeInspector
{
    /// <summary>Encodes structured values directly, including literal parentheses in variable fields.</summary>
    public static BarcodeEncodingResult EncodeGs1(BarcodeElement element, Gs1Data data, Gs1DigitalLink? digitalLink = null)
    {
        if (data.IsValid && (element.Gs1 is not { } settings ||
            Target(element.Symbology, settings.Format) != data.Target || Profile(settings.Profile) != data.Profile))
        {
            return new("GS102", "Unsupported carrier and application profile.");
        }
        return Gs1Encoder.Encode(data, MatrixOptions(element), digitalLink, MapEcc(element.QrEcc));
    }

    /// <summary>Creates the same physical layout for inspection, pagination and direct drawing.</summary>
    public static BarcodeLayout CreateLayout(BarcodeEncodingResult result, Rectangle bounds, double angle, bool showText)
    {
        var symbol = result.Geometry ?? throw new InvalidDataException(result.ErrorMessage);
        return result.Family == BarcodeFamily.Linear
            ? new BarcodeLayout(bounds, angle, false, showText)
            : BarcodeLayout.Proportional(bounds, angle, symbol.ViewBoxWidth, symbol.ViewBoxHeight, showText);
    }

    /// <summary>Measures the final symbol after reserving space for the caption.</summary>
    public static BarcodePrintAnalysis Measure(BarcodeEncodingResult result, BarcodeLayout layout, int dpi, double angle)
    {
        var box = layout.SymbolBounds;
        return BarcodePrintAnalysis.Measure(result.Geometry!, result.Family!.Value,
            box.Width.ToMm(), box.Height.ToMm(), dpi, angle);
    }

    /// <summary>Checks a GS1 configuration against the selected physical carrier.</summary>
    public static bool SupportsGs1(Elements.BarcodeSymbology carrier, Gs1Definition definition)
        => Gs1Validator.Supports(Target(carrier, definition.Format), Profile(definition.Profile));

    /// <summary>Checks whether the selected GS1 configuration accepts an application identifier.</summary>
    public static bool SupportsIdentifier(Elements.BarcodeSymbology carrier, Gs1Definition definition, string ai) =>
        Gs1Validator.SupportsIdentifier(ai, Target(carrier, definition.Format), Profile(definition.Profile));

    private static Gs1Target Target(Elements.BarcodeSymbology carrier, Gs1Format format) => (carrier, format) switch
    {
        (Elements.BarcodeSymbology.Code128, Gs1Format.ElementString) => Gs1Target.Code128,
        (Elements.BarcodeSymbology.DataMatrix, Gs1Format.ElementString) => Gs1Target.DataMatrix,
        (Elements.BarcodeSymbology.DataMatrix, Gs1Format.DigitalLink) => Gs1Target.DigitalLinkDataMatrix,
        (Elements.BarcodeSymbology.QrCode, Gs1Format.DigitalLink) => Gs1Target.DigitalLinkQr,
        _ => (Gs1Target)(-1)
    };

    private static Gs1Profile Profile(BarcodeApplicationProfile profile) => profile switch
    {
        BarcodeApplicationProfile.None => Gs1Profile.None,
        BarcodeApplicationProfile.GeneralDistribution => Gs1Profile.GeneralDistribution,
        BarcodeApplicationProfile.RetailPointOfSale => Gs1Profile.RetailPointOfSale,
        _ => (Gs1Profile)(-1)
    };

    /// <summary>Resolves only explicitly bound values. Returned strings are never evaluated again.</summary>
    public static Gs1Data InspectGs1(BarcodeElement element, Func<string, object?>? evaluate = null, int? referenceYear = null)
    {
        if (element.Gs1 is not { } definition || !SupportsGs1(element.Symbology, definition))
        {
            return Gs1Data.Failure(new("GS102", null, -1, "Unsupported carrier and application profile."));
        }
        var target = Target(element.Symbology, definition.Format);
        var profile = Profile(definition.Profile);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        int index = -1;
        string? ai = null;
        try
        {
            if (definition.Fields.Count == 0)
            {
                string input = element.Expression;
                if (!element.PropertyExpressions.ContainsKey(nameof(element.Expression)) && !input.StartsWith('('))
                {
                    if (!input.StartsWith("Fields.", StringComparison.OrdinalIgnoreCase)
                        && !input.StartsWith("Parameters.", StringComparison.OrdinalIgnoreCase))
                    {
                        return Gs1Validator.Parse(input, target, profile, referenceYear);
                    }
                    input = evaluate?.Invoke(input) as string ?? "";
                }
                return Gs1Validator.Parse(input, target, profile, referenceYear);
            }
            var values = new List<Gs1Value>();
            foreach (var field in definition.Fields)
            {
                index++;
                if (field is null || string.IsNullOrWhiteSpace(field.Id) || !ids.Add(field.Id) || index >= Gs1Catalog.Supported.Count)
                {
                    return Gs1Data.Failure(new("GS113", null, index, "Invalid GS1 field list."));
                }
                ai = Gs1Catalog.Find(field.Ai)?.Ai;
                values.Add(new(field.Ai, field.IsExpression ? evaluate?.Invoke(field.Value) : field.Value));
            }
            return Gs1Validator.Validate(values, target, profile, referenceYear);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return Gs1Data.Failure(new("GS114", ai, index, "Cannot resolve GS1 field."));
        }
    }
}
