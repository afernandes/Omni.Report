namespace Reporting.Barcode.Gs1;

/// <summary>Offline snapshot. Known identifiers outside the supported subset are rejected explicitly.</summary>
public static class Gs1Catalog
{
    public const string Version = "2026-01-27";

    public static IReadOnlyList<Gs1Identifier> Supported { get; } = Array.AsReadOnly<Gs1Identifier>(
    [
        new("00", "SSCC", 18, true, false),
        new("01", "GTIN", 14, true, false),
        new("10", "Batch or lot", 20, false, true),
        new("11", "Production date", 6, true, true),
        new("15", "Best before date", 6, true, true),
        new("17", "Expiration date", 6, true, true),
        new("21", "Serial number", 20, false, true)
    ]);

    private static readonly HashSet<string> Known = LoadIdentifiers();

    public static bool IsKnown(string ai) => Known.Contains(ai);

    public static Gs1Identifier? Find(string ai) => Supported.FirstOrDefault(item => item.Ai == ai);

    private static HashSet<string> LoadIdentifiers()
    {
        using var reader = new StreamReader(typeof(Gs1Catalog).Assembly.GetManifestResourceStream("Gs1Identifiers")!);
        var codes = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var limits = line.Split('-');
            if (limits.Length == 1)
            {
                codes.Add(line);
                continue;
            }
            int first = int.Parse(limits[0], System.Globalization.CultureInfo.InvariantCulture);
            int last = int.Parse(limits[1], System.Globalization.CultureInfo.InvariantCulture);
            for (int value = first; value <= last; value++)
                codes.Add(value.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(limits[0].Length, '0'));
        }
        return codes;
    }
}
