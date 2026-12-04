using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Serialization.Internal;
using Reporting.Styling;

namespace Reporting.Serialization;

public sealed partial class RdlImporter
{
    private (bool RowTotals, bool ColumnTotals) ReadMatrixMeasures(XElement item, string name, XElement? rowMembers,
        XElement? columnMembers, List<TablixCell> cells)
    {
        var rows = El(El(item, "TablixBody"), "TablixRows")?.Elements()
            .Where(e => e.Name.LocalName == "TablixRow").Select(RowCells).ToList() ?? [];
        var rowLeaves = MatrixLeaves(rowMembers).ToArray();
        var colLeaves = MatrixLeaves(columnMembers).ToArray();
        if (HasParallelGroups(rowMembers) || HasParallelGroups(columnMembers))
            Warn("parallel dynamic group branches cannot be represented by a single nested group path");
        var detailRows = rowLeaves.Select((leaf, i) => (leaf, i)).Where(x => x.leaf.Detail).Select(x => x.i).ToArray();
        var detailCols = colLeaves.Select((leaf, i) => (leaf, i)).Where(x => x.leaf.Detail).Select(x => x.i).ToArray();
        bool rowTotals = HasSubtotalMember(rowMembers) || rowLeaves.Any(l => l.Total);
        bool colTotals = HasSubtotalMember(columnMembers) || colLeaves.Any(l => l.Total);
        var firstRow = rows.ElementAtOrDefault(detailRows.FirstOrDefault()) ?? [];
        if (detailRows.Length > 1) Warn("multiple detail rows are stacked; only the first row is supported");
        if (rows.SelectMany(row => row).Any(c => c.Descendants().Any(e =>
                e.Name.LocalName is "ColSpan" or "RowSpan" && e.Value != "1")))
        {
            Warn("merged body cells cannot be represented as horizontal measures");
        }

        foreach (var col in detailCols)
        {
            var cell = firstRow.ElementAtOrDefault(col);
            var textbox = FirstTextbox(cell);
            if (textbox is not null && TextboxValue(textbox) is { Length: > 0 } value)
            {
                Add(textbox, value, colLeaves[col].Title);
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
            if (textbox is not null) Add(textbox, TextboxValue(textbox)!, null);
        }
        if (rows.Count > rowLeaves.Length || rows.Any(row => row.Count > colLeaves.Length))
        {
            Warn("body cells outside the declared hierarchy cannot be assigned to measures");
        }

        // A static sibling outside the dynamic path can be a total. Verify its values by ordinal against
        // the detail template; two identical expressions INSIDE the dynamic path are independent measures.
        for (int i = 0; i < rows.Count && i < rowLeaves.Length; i++)
        {
            if (rowLeaves[i].Detail) continue;
            if (rows[i].Select(Raw).SequenceEqual(firstRow.Select(Raw)) && rowLeaves[i].Branch is not null)
                rowTotals = true;
            else if (!rowLeaves[i].Total)
                Warn($"static row {i + 1} cannot be represented as a measure row");
            else if (!rows[i].Select(Raw).SequenceEqual(firstRow.Select(Raw)))
                Warn($"row total {i + 1} uses custom expressions; totals are recalculated");
        }
        // Only a complete block of repeated measures can be inferred as a total in an unmarked RDL.
        // A static column repeating just one measure of a pair does not imply a second total column.
        var staticBlocks = colLeaves.Select((leaf, index) => (leaf, index))
            .Where(entry => !entry.leaf.Detail && entry.index < firstRow.Count)
            .GroupBy(entry => entry.leaf.Branch);
        foreach (var block in staticBlocks)
        {
            var entries = block.ToArray();
            bool matches = entries.Length == detailCols.Length && entries.Select(e => Raw(firstRow[e.index]))
                .SequenceEqual(detailCols.Select(i => i < firstRow.Count ? Raw(firstRow[i]) : null));
            if (entries.All(entry => entry.leaf.Total))
            {
                if (!matches) Warn($"column total at {entries[0].index + 1} uses custom expressions; totals are recalculated");
            }
            else if (matches && block.Key is not null)
            {
                colTotals = true;
            }
            else
            {
                Warn($"static column {entries[0].index + 1} cannot be represented as a measure");
            }
        }
        return (rowTotals, colTotals);

        static string? Raw(XElement cell) => TextboxValue(FirstTextbox(cell));
        void Warn(string issue) => _warnings.Add($"Matrix '{name}': {issue}.");

        void Add(XElement textbox, string value, string? title)
        {
            var text = (TextBoxElement)ApplyCommon(new TextBoxElement { Expression = RdlExpression.Convert(value) }, textbox);
            var runs = textbox.Descendants().Where(e => e.Name.LocalName == "TextRun").ToArray();
            if (runs.Length > 1) Warn("a rich-text measure has multiple runs; only the first value is supported");
            if (runs.FirstOrDefault() is { } run && ReadStyle(run) is { } runStyle)
            {
                text = text with { Style = text.Style with
                {
                    Format = runStyle.Format ?? text.Style.Format,
                    Font = runStyle.Font ?? text.Style.Font,
                    ForeColor = runStyle.ForeColor ?? text.Style.ForeColor,
                } };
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
                    Warn("a measure has invalid conditional formatting");
                }
            }
            if (title?.StartsWith('=') == true)
            {
                Warn("a dynamic measure title cannot be represented as a literal");
                title = null;
            }
            cells.Add(new TablixCell(1, columnIndex, text) { MeasureTitle = title });
        }
    }

    private static IEnumerable<(bool Detail, bool Total, XElement? Branch, string? Title)> MatrixLeaves(
        XElement? members, bool dynamicPath = false, bool total = false, XElement? staticBranch = null)
    {
        var siblings = members?.Elements().Where(e => e.Name.LocalName == "TablixMember").ToArray() ?? [];
        bool hasDynamic = siblings.Any(IsDynamic);
        foreach (var member in siblings)
        {
            bool dynamic = IsDynamic(member);
            var group = El(member, "Group");
            bool isTotal = total || Val(member, "DataElementName") == RdlWriter.MatrixTotalMember
                || (group is not null && !dynamic && string.IsNullOrEmpty((string?)group.Attribute("Name")));
            var branch = staticBranch ?? (!dynamic && hasDynamic ? member : null);
            bool isDetail = (dynamic || dynamicPath) && branch is null && !isTotal;
            if (El(member, "TablixMembers") is { } children)
            {
                foreach (var leaf in MatrixLeaves(children, isDetail, isTotal, branch)) yield return leaf;
            }
            else
            {
                string? title = dynamic ? null : TextboxValue(FirstTextbox(El(member, "TablixHeader")));
                yield return (isDetail, isTotal, branch, title);
            }
        }
    }

    private static bool IsDynamic(XElement member) =>
        !string.IsNullOrEmpty(Val(El(El(member, "Group"), "GroupExpressions"), "GroupExpression"));

    private static bool HasParallelGroups(XElement? members) =>
        members?.DescendantsAndSelf().Where(e => e.Name.LocalName == "TablixMembers")
            .Any(level => level.Elements().Count(IsDynamic) > 1) == true;
}
