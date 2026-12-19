using ClosedXML.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
using Reporting.Layout.Tabular;

namespace Reporting.Output.Excel;

internal sealed class AnalysisStyles
{
    private readonly Dictionary<string, uint> _ids = new(StringComparer.Ordinal);
    private readonly NumberingFormats _formats = new();
    private readonly CellFormats _cells = new(new CellFormat(), new CellFormat
    {
        FontId = 1,
        FillId = 2,
        ApplyFont = true,
        ApplyFill = true
    });

    internal AnalysisStyles(AnalysisTable schema)
    {
        Numbers = new uint[schema.Headers.Count];
        Dates = new uint[schema.Headers.Count];
        for (int i = 0; i < Numbers.Length; i++)
        {
            var format = schema.Formats[i];
            var number = string.IsNullOrEmpty(format) ? null :
                ExcelValueFormat.Translate(format, schema.CultureName, XLDataType.Number);
            var date = string.IsNullOrEmpty(format) ? null :
                ExcelValueFormat.Translate(format, schema.CultureName, XLDataType.DateTime);
            Numbers[i] = number is null ? 0 : Style(number);
            Dates[i] = Style(date ?? "yyyy-mm-dd hh:mm:ss");
        }
    }

    internal uint[] Numbers { get; }
    internal uint[] Dates { get; }

    private uint Style(string code)
    {
        if (_ids.TryGetValue(code, out var existing)) return existing;
        uint id = (uint)_ids.Count + 2;
        uint format = 162 + id;
        _formats.Append(new NumberingFormat { NumberFormatId = format, FormatCode = code });
        _cells.Append(new CellFormat { NumberFormatId = format, ApplyNumberFormat = true });
        _ids.Add(code, id);
        return id;
    }

    internal Stylesheet Build() => new(_formats,
        new DocumentFormat.OpenXml.Spreadsheet.Fonts(new Font(), new Font(new Bold())),
        new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }),
            new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
            new Fill(new PatternFill(new ForegroundColor { Rgb = "FFD3D3D3" }) { PatternType = PatternValues.Solid })),
        new Borders(new Border()), new CellStyleFormats(new CellFormat()), _cells,
        new CellStyles(new CellStyle { Name = "Normal", FormatId = 0, BuiltinId = 0 }));
}
