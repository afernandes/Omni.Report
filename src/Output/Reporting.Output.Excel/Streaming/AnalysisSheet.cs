using System.Globalization;
using System.Text;
using System.Xml;
using ClosedXML.Excel;
using Reporting.Layout.Tabular;

namespace Reporting.Output.Excel;

internal sealed class AnalysisSheet : IDisposable
{
    private const string Namespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private readonly XmlWriter _xml;
    private readonly AnalysisStyles _styles;
    private readonly string[] _letters;
    private int _row = 1;
    private readonly int[] _precisionLoss;
    private readonly bool _autoFilter;
    private readonly ExportWarningHandler? _warning;

    internal AnalysisSheet(Stream stream, AnalysisTable schema, AnalysisStyles styles, ExcelExportOptions options)
    {
        _styles = styles;
        _warning = options.OnWarning;
        _autoFilter = options.AutoFilter;
        _precisionLoss = new int[schema.Headers.Count];
        _letters = Enumerable.Range(1, schema.Headers.Count).Select(i => XLHelper.GetColumnLetterFromNumber(i)).ToArray();
        _xml = XmlWriter.Create(stream,
            new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = true, NewLineHandling = NewLineHandling.Entitize });
        try
        {
            Begin("worksheet");
            if (options.FreezeHeader)
            {
                Begin("sheetViews");
                Begin("sheetView");
                Attribute("workbookViewId", "0");
                Begin("pane");
                Attribute("ySplit", "1");
                Attribute("topLeftCell", "A2");
                Attribute("activePane", "bottomLeft");
                Attribute("state", "frozen");
                End();
                End();
                End();
            }
            Begin("cols");
            Begin("col");
            Attribute("min", "1");
            Attribute("max", XmlConvert.ToString(_letters.Length));
            Attribute("width", "22");
            Attribute("customWidth", "1");
            End();
            End();
            Begin("sheetData");
            Begin("row");
            Attribute("r", "1");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _letters.Length; i++)
            {
                var title = schema.Headers[i].Trim();
                ArgumentException.ThrowIfNullOrWhiteSpace(title);
                var unique = title;
                for (int suffix = 2; !names.Add(unique); suffix++) unique = $"{title} ({suffix})";
                Cell(i, "1", 1);
                Text(unique);
                End();
            }
            End();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void Write(IReadOnlyList<object?> row, CancellationToken token)
    {
        if (_row >= 1048576) throw new InvalidOperationException("Too many rows for an Excel worksheet.");
        var index = XmlConvert.ToString(++_row);
        Begin("row");
        Attribute("r", index);
        for (int i = 0; i < row.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            if (row[i] is not { } item) continue;
            if (item is string text)
            {
                Cell(i, index, 0);
                Text(text);
                End();
                continue;
            }
            var value = ExcelCellWriter.Scalar(item);
            uint style = value.Type switch
            {
                XLDataType.Number => _styles.Numbers[i],
                XLDataType.DateTime => _styles.Dates[i],
                _ => 0
            };
            Cell(i, index, style);
            switch (value.Type)
            {
                case XLDataType.Text:
                    if (item is long or ulong or decimal) _precisionLoss[i]++;
                    Text(value.GetText());
                    break;
                case XLDataType.Boolean:
                    Attribute("t", "b");
                    Value(value.GetBoolean() ? "1" : "0");
                    break;
                case XLDataType.DateTime:
                    var date = value.GetDateTime();
                    var serial = date.ToOADate();
                    Value(XmlConvert.ToString(date < new DateTime(1900, 3, 1) ? serial - 1 : serial));
                    break;
                default:
                    Value(item is decimal amount ? amount.ToString(CultureInfo.InvariantCulture) :
                        XmlConvert.ToString(value.GetNumber()));
                    break;
            }
            End();
        }
        End();
    }

    internal void Finish()
    {
        End();
        if (_autoFilter)
        {
            Begin("autoFilter");
            Attribute("ref", $"A1:{_letters[^1]}{_row}");
            End();
        }
        End();
        if (_warning is null) return;
        for (int i = 0; i < _precisionLoss.Length; i++)
        {
            if (_precisionLoss[i] > 0)
            {
                _warning(new ExportWarning("number-preserved-as-text",
                    $"Values in column {_letters[i]} were stored as text to preserve numeric precision.", _precisionLoss[i]));
            }
        }
    }

    private void Cell(int column, string row, uint style)
    {
        Begin("c");
        Attribute("r", _letters[column] + row);
        if (style != 0) Attribute("s", XmlConvert.ToString(style));
    }

    private void Text(string text)
    {
        if (text.Length > 32767) throw new InvalidOperationException("Excel cell text exceeds 32767 characters.");
        Attribute("t", "inlineStr");
        Begin("is");
        Begin("t");
        _xml.WriteAttributeString("xml", "space", null, "preserve");
        _xml.WriteString(text.Contains("_x", StringComparison.Ordinal)
            ? System.Text.RegularExpressions.Regex.Replace(text, "_(?=x[0-9a-fA-F]{4}_)", "_x005F_") : text);
        End();
        End();
    }

    private void Value(string text) => _xml.WriteElementString("v", Namespace, text);
    private void Begin(string name) => _xml.WriteStartElement(name, Namespace);
    private void End() => _xml.WriteEndElement();
    private void Attribute(string name, string value) => _xml.WriteAttributeString(name, value);
    public void Dispose() => _xml.Dispose();
}
