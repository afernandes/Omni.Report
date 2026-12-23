using System.Globalization;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>Fictitious identifiers for printing tests only. No commercial allocation is implied.</summary>
public sealed record Gs1LabelRow(string Reference, string Sscc, string Gtin, string Lot, string Serial, string Production, string Expiry)
{
    public string Ean => Gtin[1..];

    public static Gs1LabelRow Create(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        var serial = number.ToString("D6", CultureInfo.InvariantCulture);
        var body = "1061414" + number.ToString("D10", CultureInfo.InvariantCulture);
        int sum = 0;
        for (int i = 0; i < body.Length; i++)
        {
            sum += (body[i] - '0') * (i % 2 == 0 ? 3 : 1);
        }
        var sscc = body + (char)('0' + (10 - sum % 10) % 10);
        return new("REF " + serial, sscc, "09520123456788", "L" + serial, serial, "260101", "271231");
    }
}
