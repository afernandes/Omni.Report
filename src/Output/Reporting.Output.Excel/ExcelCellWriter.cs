using System.Globalization;
using ClosedXML.Excel;
using Reporting.Layout.Primitives;

namespace Reporting.Output.Excel;

internal static class ExcelCellWriter
{
    private const long MaxInteger = 999_999_999_999_999;

    public static void Write(IXLCell cell, DrawTextPrimitive? source, string text, bool emitFormulas)
    {
        if (emitFormulas && source?.SpreadsheetFormula is { Length: > 0 } formula)
        {
            cell.FormulaA1 = formula;
        }
        else if (source is { Lines.Count: > 0, SemanticValue: null })
        {
            // CreateRichText would duplicate an existing value as the first run.
            return;
        }
        else
        {
            cell.Value = Scalar(source?.SemanticValue ?? text);
        }

        ApplyFormat(cell, source?.ValueFormat, source?.ValueCultureName);
    }

    private static void ApplyFormat(IXLCell cell, string? format, string? culture)
    {
        if (string.IsNullOrEmpty(format)) return;
        var type = cell.HasFormula ? XLDataType.Number : cell.DataType;
        if (type is XLDataType.Number or XLDataType.DateTime &&
            ExcelValueFormat.Translate(format, culture, type) is { } code)
        {
            cell.Style.NumberFormat.Format = code;
        }
    }

    internal static XLCellValue Scalar(object value) => value switch
    {
        string text => text,
        bool flag => flag,
        DateTime date => date,
        byte or sbyte or short or ushort or int or uint => Convert.ToInt64(value, CultureInfo.InvariantCulture),
        long signed when signed is >= -MaxInteger and <= MaxInteger => signed,
        ulong unsigned when unsigned <= MaxInteger => (long)unsigned,
        double real when double.IsFinite(real) => real,
        float single when float.IsFinite(single) => single,
        decimal amount when FitsSpreadsheet(amount) => amount,
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    // Beyond Excel's 15 significant digits, preserve the exact decimal as invariant text.
    private static bool FitsSpreadsheet(decimal amount)
    {
        var representation = ((double)amount).ToString("G15", CultureInfo.InvariantCulture);
        return decimal.TryParse(representation, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            && parsed == amount;
    }
}
