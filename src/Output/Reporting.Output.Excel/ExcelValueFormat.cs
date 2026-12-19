using System.Globalization;
using ClosedXML.Excel;

namespace Reporting.Output.Excel;

/// <summary>Translates supported .NET scalar formats into invariant SpreadsheetML format codes.</summary>
internal static class ExcelValueFormat
{
    public static string? Translate(string format, string? cultureName, XLDataType type)
    {
        var culture = cultureName is null ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(cultureName);
        if (type == XLDataType.DateTime) return DateFormat(format, culture.DateTimeFormat);
        if (format.Length > 255) return null;
        if (format.All(c => c is '0' or '#' or ',' or '.' or '%' or ' ') && format.Contains('0'))
        {
            return format;
        }

        var info = culture.NumberFormat;
        char kind = char.ToUpperInvariant(format[0]);
        int digits = kind switch
        {
            'C' => info.CurrencyDecimalDigits,
            'P' => info.PercentDecimalDigits,
            'N' or 'F' => info.NumberDecimalDigits,
            'D' => 1,
            _ => -1
        };
        if (digits < 0) return null;
        if (format.Length > 1 && (!int.TryParse(format.AsSpan(1), NumberStyles.None,
            CultureInfo.InvariantCulture, out digits) || digits > 30))
        {
            return null;
        }
        if (kind == 'D') return new string('0', Math.Max(1, digits));

        string number = kind == 'F' ? "0" : "#,##0";
        if (digits > 0) number += "." + new string('0', digits);
        if (kind == 'P')
        {
            return info.PercentPositivePattern switch
            {
                0 => number + " %",
                2 => "%" + number,
                3 => "% " + number,
                _ => number + "%"
            };
        }
        if (kind != 'C') return number;

        var symbol = info.CurrencySymbol;
        if (symbol.Length > 32 || symbol.Contains('"') || symbol.Any(char.IsControl)) return number;
        var literal = "\"" + symbol + "\"";
        return info.CurrencyPositivePattern switch
        {
            1 => number + literal,
            2 => literal + " " + number,
            3 => number + " " + literal,
            _ => literal + number
        };
    }

    private static string? DateFormat(string format, DateTimeFormatInfo info)
    {
        var pattern = format switch
        {
            "d" => info.ShortDatePattern,
            "D" => info.LongDatePattern,
            "t" => info.ShortTimePattern,
            "T" => info.LongTimePattern,
            "g" => info.ShortDatePattern + " " + info.ShortTimePattern,
            "G" => info.ShortDatePattern + " " + info.LongTimePattern,
            _ => format
        };
        if (pattern.Length > 100 || !pattern.All(c => "yMdHhmst /:.-".Contains(c))) return null;
        return pattern.Replace("tt", "AM/PM", StringComparison.Ordinal)
            .Replace('H', 'h').Replace("MM", "mm", StringComparison.Ordinal);
    }
}
