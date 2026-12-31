using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Serialization.Internal;
using Reporting.Styling;
using static Reporting.Serialization.Internal.RdlXml;

namespace Reporting.Serialization;

public sealed partial class RdlImporter
{
    private (bool RowTotals, bool ColumnTotals) ReadMatrixMeasures(XElement item, string name, XElement? rowMembers,
        XElement? columnMembers, List<TablixCell> cells)
    {
        var rows = El(El(item, "TablixBody"), "TablixRows")?.Elements()
            .Where(e => e.Name.LocalName == "TablixRow").Select(RowCells).ToList() ?? [];
        var rowAxis = new RdlMatrixAxis(rowMembers);
        var columnAxis = new RdlMatrixAxis(columnMembers);
        void Warn(string issue) => _warnings.Add($"Matrix '{name}': {issue}.");

        if (rowAxis.HasParallelBranches || columnAxis.HasParallelBranches)
        {
            Warn("parallel dynamic group branches cannot be represented by a single nested group path");
        }
        var firstRow = rows.ElementAtOrDefault(rowAxis.Details.FirstOrDefault()) ?? [];
        if (rowAxis.Details.Length > 1) Warn("multiple detail rows are stacked; only the first row is supported");
        if (rows.SelectMany(row => row).Any(c => c.Descendants().Any(e =>
                e.Name.LocalName is "ColSpan" or "RowSpan" && e.Value != "1")))
        {
            Warn("merged body cells cannot be represented as horizontal measures");
        }

        foreach (var col in columnAxis.Details)
        {
            var cell = firstRow.ElementAtOrDefault(col);
            var textbox = FirstTextbox(cell);
            if (textbox is not null && TextboxValue(textbox) is { Length: > 0 } value)
            {
                AddMeasure(item, cells, Warn, textbox, value, columnAxis.Leaves[col].Title);
            }
            else if (cell?.Descendants().Any(e => e.Name.LocalName == "CellContents" && e.HasElements) == true)
            {
                Warn($"detail column {col + 1} has no usable textbox value");
            }
        }
        if (!cells.Any(c => c.RowIndex == 1))
        {
            // Older or incomplete hierarchies sometimes put an empty placeholder before the only data cell.
            var textbox = rows.SelectMany(row => row).Select(FirstTextbox).FirstOrDefault(t => !string.IsNullOrEmpty(TextboxValue(t)));
            if (textbox is not null) AddMeasure(item, cells, Warn, textbox, TextboxValue(textbox)!, null);
        }
        if (rows.Count > rowAxis.Leaves.Length || rows.Any(row => row.Count > columnAxis.Leaves.Length))
        {
            Warn("body cells outside the declared hierarchy cannot be assigned to measures");
        }

        return RdlMatrixTotals.Infer(rowAxis, columnAxis, rows, firstRow, Warn);
    }

    private void AddMeasure(XElement item, List<TablixCell> cells, Action<string> warn,
        XElement textbox, string value, string? title)
    {
        var text = (TextBoxElement)ApplyCommon(new TextBoxElement { Expression = RdlExpression.Convert(value) }, textbox);
        var runs = textbox.Descendants().Where(e => e.Name.LocalName == "TextRun").ToArray();
        if (runs.Length > 1) warn("a rich-text measure has multiple runs; only the first value is supported");
        if (runs.FirstOrDefault() is { } run && ReadStyle(run) is { } runStyle)
        {
            text = text with
            {
                Style = text.Style with
                {
                    Format = runStyle.Format ?? text.Style.Format,
                    Font = runStyle.Font ?? text.Style.Font,
                    ForeColor = runStyle.ForeColor ?? text.Style.ForeColor,
                }
            };
        }
        var properties = ReadElementCustomProperties(textbox);
        if (properties.TryGetValue("omni:MeasureExpression", out var original))
        {
            var projection = RdlMatrixExpression.Project(original, Val(item, "DataSetName"));
            if (RdlExpression.Convert(RdlExpressionReverse.ToRdl(projection)) == text.Expression)
            {
                text = text with { Expression = original };
            }
        }
        if (properties.TryGetValue("omni:MeasureId", out var id) && !string.IsNullOrWhiteSpace(id))
            text = text with { Id = id };
        int columnIndex = cells.Count(c => c.RowIndex == 1) + 1;
        if (properties.ContainsKey("omni:ImplicitMeasureTitle") && title == (text.Name ?? $"Measure {columnIndex}"))
        {
            title = null;
        }
        if (properties.TryGetValue("omni:ConditionalFormats", out var json))
        {
            try
            {
                if (JsonNode.Parse(json) is not JsonArray array || array.Any(rule => rule is not JsonObject))
                    throw new FormatException("Expected an array of conditional formats.");
                var rules = array.Select(rule => RepJsonReader.ReadConditionalFormat(rule!));
                text = text with { ConditionalFormats = new EquatableArray<ConditionalFormat>(rules) };
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                warn("a measure has invalid conditional formatting");
            }
        }
        if (title?.StartsWith('=') == true)
        {
            warn("a dynamic measure title cannot be represented as a literal");
            title = null;
        }
        cells.Add(new TablixCell(1, columnIndex, text) { MeasureTitle = title });
    }
}
