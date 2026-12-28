using Reporting.Elements;

namespace Reporting.Designer.Blazor.ComponentEditing;

/// <summary>Check literal settings without rejecting fallback values overridden by bindings.</summary>
internal static class Pdf417EditorValidation
{
    public static string? Check(BarcodeElement code, bool resolved = false)
    {
        bool Known(string path) => resolved || !code.PropertyExpressions.ContainsKey(path);
        if (code.Symbology != BarcodeSymbology.Pdf417 || !Known(nameof(code.Symbology)))
            return null;

        bool columns = Known(nameof(code.Pdf417Columns));
        bool rows = Known(nameof(code.Pdf417Rows));
        if ((columns && code.Pdf417Columns is < 0 or > 30) || (rows && code.Pdf417Rows is < 0 or 1 or 2 or > 90))
            return "Select automatic sizing or 1–30 columns and 3–90 rows.";
        if (columns && rows && code.Pdf417Columns * code.Pdf417Rows > 928)
            return "The grid cannot exceed 928 codewords.";
        if (Known(nameof(code.Pdf417RowHeight)) && code.Pdf417RowHeight < 3)
            return "Use at least three modules per row.";
        if (Known(nameof(code.QuietZoneModules)) && code.QuietZoneModules < 2)
            return "Allow at least two blank modules on every side.";
        if (Known(nameof(code.Pdf417ErrorCorrection)) && code.Pdf417ErrorCorrection is < -1 or > 8)
            return "Choose automatic correction or a level from 0 to 8.";
        if (Known(nameof(code.InputMode)) && Known(nameof(code.Pdf417Compaction)) &&
            code.InputMode == BarcodeInputMode.Base64 && code.Pdf417Compaction is not (BarcodeCompaction.Auto or BarcodeCompaction.Byte))
        {
            return "Binary input requires automatic or byte compaction.";
        }
        return null;
    }
}
