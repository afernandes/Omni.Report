namespace Reporting.Barcode.Gs1;

/// <summary>Offline preflight for the supported GS1 application identifiers.</summary>
public static class Gs1Validator
{
    private const string Punctuation = "!\"%&'()*+,-./:;<=>?_";

    public static Gs1Data Parse(string? input, Gs1Target target = Gs1Target.DataMatrix,
        Gs1Profile profile = Gs1Profile.None, int? referenceYear = null)
    {
        if (string.IsNullOrEmpty(input) || input.Length > 256) return InvalidSyntax();
        var fields = new List<Gs1Value>();
        int offset = 0;
        while (offset < input.Length)
        {
            int end = input.IndexOf(')', offset);
            if (input[offset] != '(' || end - offset is < 3 or > 5) return InvalidSyntax();
            string ai = input[(offset + 1)..end];
            if (!ai.All(char.IsAsciiDigit)) return InvalidSyntax();
            int next = input.IndexOf('(', end + 1);
            offset = next < 0 ? input.Length : next;
            string value = input[(end + 1)..offset];
            if (value.Contains(')')) return InvalidSyntax();
            fields.Add(new(ai, value));
        }
        return Validate(fields, target, profile, referenceYear);
    }

    private static Gs1Data InvalidSyntax() => Gs1Data.Failure(new Gs1Issue("GS101", null, -1,
        "Use (AI)value notation. Enter parentheses in structured fields only."));

    public static string NormalizeGtin(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length is not (8 or 12 or 13 or 14) || !value.All(char.IsAsciiDigit) || !CheckDigit(value))
            throw new FormatException("A valid GTIN is required.");
        return value.PadLeft(14, '0');
    }

    public static bool Supports(Gs1Target target, Gs1Profile profile) => Enum.IsDefined(target) && profile switch
    {
        Gs1Profile.None => true,
        Gs1Profile.GeneralDistribution => target is Gs1Target.DataMatrix or Gs1Target.Code128,
        Gs1Profile.RetailPointOfSale => target != Gs1Target.Code128,
        _ => false
    };

    /// <summary>Filters supported identifiers for a carrier and application before data entry.</summary>
    public static bool SupportsIdentifier(string ai, Gs1Target target, Gs1Profile profile) =>
        Supports(target, profile) && Gs1Catalog.Find(ai) is not null &&
        (ai != "00" || (target is Gs1Target.DataMatrix or Gs1Target.Code128 && profile != Gs1Profile.RetailPointOfSale));

    public static Gs1Data Validate(IEnumerable<Gs1Value> values, Gs1Target target = Gs1Target.DataMatrix,
        Gs1Profile profile = Gs1Profile.None, int? referenceYear = null)
    {
        ArgumentNullException.ThrowIfNull(values);
        int year = referenceYear ?? DateTimeOffset.UtcNow.Year;
        if (year is < 50 or > 9949) throw new ArgumentOutOfRangeException(nameof(referenceYear));
        if (!Supports(target, profile))
            return Gs1Data.Failure(new Gs1Issue("GS102", null, -1, "Unsupported carrier and application profile."));
        bool link = target is Gs1Target.DigitalLinkDataMatrix or Gs1Target.DigitalLinkQr;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var fields = new List<Gs1Value>();
        var tokens = new List<Gs1Token>();
        if (!link) tokens.Add(Gs1Token.Fnc1);
        bool separator = false;
        foreach (var field in values)
        {
            int index = fields.Count;
            if (field?.Ai is not { Length: >= 2 and <= 4 } ai || !ai.All(char.IsAsciiDigit))
                return InvalidSyntax();
            Gs1Data Error(string code, string message) => Gs1Data.Failure(new Gs1Issue(code, ai, index, message));
            if (Gs1Catalog.Find(ai) is not { } spec)
                return Gs1Catalog.IsKnown(ai) ? Error("GS103", "Unsupported application identifier.")
                    : Error("GS104", "Unknown application identifier.");
            if (!seen.Add(ai)) return Error("GS105", "Duplicate application identifier.");
            if (!SupportsIdentifier(ai, target, profile))
                return Error("GS106", "SSCC is not supported in this profile or syntax.");
            bool date = ai is "11" or "15" or "17";
            string? value = date ? DateValue(field.Value, year) : field.Value as string;
            if (string.IsNullOrEmpty(value) || value.Length > spec.MaximumLength ||
                (spec.PredefinedLength && value.Length != spec.MaximumLength))
                return Error("GS107", "Missing value, unsupported type or invalid length.");
            if (spec.PredefinedLength ? !value.All(char.IsAsciiDigit)
                : value.Any(ch => !char.IsAsciiLetterOrDigit(ch) && !Punctuation.Contains(ch)))
                return Error("GS108", "Invalid character.");
            if (date && !ValidDate(value, year)) return Error("GS109", "Invalid calendar date.");
            if (ai is "00" or "01" && !CheckDigit(value)) return Error("GS110", "Invalid check digit.");
            if (link && value is "." or "..") return Error("GS122", "A Digital Link qualifier cannot be a dot segment.");
            fields.Add(new(ai, value));
            if (!link)
            {
                if (separator) tokens.Add(Gs1Token.Fnc1);
                tokens.Add(Gs1Token.Text(ai + value));
                separator = !spec.PredefinedLength;
            }
        }
        if (fields.Count == 0) return InvalidSyntax();
        if (!seen.Contains("01") && fields.FindIndex(f => Gs1Catalog.Find(f.Ai)!.RequiresGtin) is >= 0 and var missing)
            return Gs1Data.Failure(new Gs1Issue("GS111", fields[missing].Ai, missing, "GTIN (01) is required."));
        return new(fields.ToArray(), tokens.ToArray(), [], target, profile);
    }

    private static bool CheckDigit(string digits)
    {
        int sum = 0;
        for (int i = 0; i < digits.Length; i++)
            sum += (digits[^(i + 1)] - '0') * (i % 2 == 0 ? 1 : 3);
        return sum % 10 == 0;
    }

    private static string? DateValue(object? value, int year)
    {
        if (value is string text) return text;
        DateOnly date = value switch
        {
            DateOnly day => day,
            DateTime time => DateOnly.FromDateTime(time),
            DateTimeOffset offset => DateOnly.FromDateTime(offset.DateTime),
            _ => default
        };
        return date.Year < year - 49 || date.Year > year + 50 ? null :
            date.ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool ValidDate(string digits, int year)
    {
        int Pair(int pos) => (digits[pos] - '0') * 10 + digits[pos + 1] - '0';
        int first = year - 49;
        int fullYear = first + (Pair(0) - first % 100 + 100) % 100;
        int month = Pair(2);
        return month is >= 1 and <= 12 && Pair(4) <= DateTime.DaysInMonth(fullYear, month);
    }
}
