using System.Text.Json.Nodes;
using Reporting.Elements;
using Reporting.Geometry;

namespace Reporting.Serialization.Internal;

/// <summary>Restores only barcode settings, leaving the standard RDL geometry and style authoritative.</summary>
internal static class RdlDataMatrix
{
    internal const string LinkKey = "omni:DigitalLink";

    internal static bool Supports(BarcodeElement element) => element.Symbology == BarcodeSymbology.DataMatrix ||
        element is { Symbology: BarcodeSymbology.QrCode, Gs1.Format: Gs1Format.DigitalLink };

    internal const string Key = "omni:DataMatrix";

    internal static string Serialize(BarcodeElement code)
    {
        var bindings = new JsonObject();
        foreach (var (path, expression) in code.PropertyExpressions)
        {
            bindings[path] = expression;
        }
        return new JsonObject
        {
            ["gs1"] = code.Gs1 is { } gs1 ? JsonNode.Parse(Gs1Codec.Write(gs1)) : null,
            ["carrier"] = code.Symbology.ToString(),
            ["correction"] = code.QrEcc.ToString(),
            ["expression"] = code.Expression,
            ["angle"] = code.Angle,
            ["shape"] = code.MatrixShape.ToString(),
            ["columns"] = code.MatrixColumns,
            ["rows"] = code.MatrixRows,
            ["quietZone"] = code.QuietZoneModules,
            ["encoding"] = code.TextEncoding.ToString(),
            ["showText"] = code.ShowText,
            ["bindings"] = bindings
        }.ToJsonString();
    }

    internal static BarcodeElement Restore(string json, Rectangle bounds, IDictionary<string, string> bindings, bool link)
    {
        var settings = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidDataException("Missing Data Matrix settings.");
        if (settings["bindings"] is JsonObject values)
        {
            foreach (var (path, value) in values)
            {
                if (value is not null)
                {
                    bindings.TryAdd(path, value.GetValue<string>());
                }
            }
        }
        var definition = Gs1Codec.Read(settings["gs1"]?.ToJsonString());
        if (link && definition?.Format != Gs1Format.DigitalLink)
        {
            throw new InvalidDataException("Missing Digital Link data.");
        }
        return new BarcodeElement
        {
            Gs1 = definition,
            Bounds = bounds,
            Expression = (string?)settings["expression"] ?? string.Empty,
            Symbology = link ? (string?)settings["carrier"] switch
            {
                "QrCode" => BarcodeSymbology.QrCode,
                "DataMatrix" => BarcodeSymbology.DataMatrix,
                _ => throw new InvalidDataException("Invalid Digital Link carrier.")
            } : BarcodeSymbology.DataMatrix,
            QrEcc = Enum.Parse<QrEccLevel>((string?)settings["correction"] ?? "Medium"),
            Angle = (double?)settings["angle"] ?? 0,
            MatrixShape = Enum.Parse<BarcodeMatrixShape>((string?)settings["shape"] ?? "Auto"),
            MatrixColumns = (int?)settings["columns"] ?? 0,
            MatrixRows = (int?)settings["rows"] ?? 0,
            QuietZoneModules = (int?)settings["quietZone"] ?? 1,
            TextEncoding = Enum.Parse<BarcodeTextEncoding>((string?)settings["encoding"] ?? "Utf8"),
            ShowText = (bool?)settings["showText"] ?? false
        };
    }
}
