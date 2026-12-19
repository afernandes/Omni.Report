using Reporting.Layout.Tabular;

namespace Reporting.Output.Excel;

internal static class WorksheetLayout
{
    public static string NormalizeName(string name)
    {
        var chars = name.Trim().Trim('\'').Trim().ToCharArray();
        int length = Math.Min(31, chars.Length);
        if (length > 0 && char.IsHighSurrogate(chars[length - 1])) length--;
        for (int i = 0; i < length; i++)
        {
            if (char.IsControl(chars[i]) || chars[i] is ':' or '\\' or '/' or '?' or '*' or '[' or ']')
            {
                chars[i] = '_';
            }
        }
        var result = new string(chars, 0, length).TrimEnd(' ', '\'');
        if (result.Length == 0) return "Report";
        return result.Equals("History", StringComparison.OrdinalIgnoreCase) ? result + "_" : result;
    }

    public static int FrozenRows(ExcelExportOptions options, IReadOnlyList<GridRow> rows)
    {
        if (!options.FreezeHeader) return 0;
        if (options.FrozenRowCount is int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            return Math.Min(count, rows.Count);
        }

        int index = 0;
        while (index < rows.Count && rows[index] is { PageIndex: 0, Kind: RowKind.Title }) index++;
        int first = index;
        while (index < rows.Count && rows[index] is { PageIndex: 0, Kind: RowKind.Header }) index++;
        return index == first ? 0 : index;
    }
}
