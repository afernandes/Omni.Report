using Reporting.Bands;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Expressions;

namespace Reporting.Layout.Analysis;

/// <summary>Checks layout, references and expressions without preparing a report.</summary>
public sealed class ReportAnalyzer(Func<string, string>? translate = null) : IReportAnalyzer
{
    /// <inheritdoc />
    public IEnumerable<ReportIssue> Analyze(ReportDefinition report, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = report.PageSetup;
        var width = page.GetColumnWidth();
        if (width.Mils <= 0 || page.Columns < 1 || page.ColumnSpacing.Mils < 0 ||
            (!page.IsContinuous && page.ContentHeight.Mils <= 0))
        {
            yield return new("PAGE001", IssueSeverity.Error, "Page", "No usable printing area.", "Review margins and columns.");
        }

        var sources = report.DataSources.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var relations = report.DataSources.SelectMany(d => d.Relations).ToArray();
        foreach (var relation in relations)
        {
            if (!sources.Contains(relation.ParentSource) || !sources.Contains(relation.ChildSource))
            {
                yield return new("DATA001", IssueSeverity.Error, "Data", "Unknown source in relation.", "Review data sources.", Property: relation.Name);
            }
        }
        if (report.Detail.DataSetName is { Length: > 0 } source && !sources.Contains(source))
        {
            yield return new("DATA002", IssueSeverity.Warning, "Data", "Detail source is not declared.", "Review data sources.", Property: source);
        }
        foreach (var group in report.Parameters.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (group.Count() > 1 || string.IsNullOrWhiteSpace(group.Key))
            {
                yield return new("PARAM001", IssueSeverity.Error, "Parameters", "Missing or duplicate parameter name.", "Use a unique name.", Property: group.Key);
            }
        }
        var fonts = Fonts.ReportFonts.Current;
        var cycles = new List<string>();
        var named = Internal.StyleResolver.FlattenNamedStyles(report.NamedStyles, cycles.Add);
        foreach (var message in cycles)
        {
            const string label = "Named style cycle";
            var localized = translate is null ? message : translate(label) + message[label.Length..];
            yield return new("STYLE002", IssueSeverity.Error, "Resources", localized,
                "Remove a circular style reference.", Property: "Style.BasedOn");
        }
        foreach (var (name, declaration) in report.NamedStyles)
        {
            if (declaration.BasedOn is { } parent && !report.NamedStyles.ContainsKey(parent))
            {
                yield return new("STYLE001", IssueSeverity.Warning, "Resources",
                    (translate?.Invoke("Named style was not found.") ?? "Named style was not found.") + $" {name} → {parent}", "Choose an existing style.", Property: "Style.BasedOn");
            }
        }
        if (page.Watermark is { Enabled: true, Text: { Enabled: true } mark } &&
            FontProblem(mark.Font, null, "Watermark.Text.Font") is { } watermarkIssue)
        {
            yield return watermarkIssue;
        }

        ReportIssue? FontProblem(Styling.Font? font, string? id, string path)
        {
            if (font is null || fonts is null) return null;
            var result = fonts.Resolve(font);
            if (!result.Substituted) return null;
            var message = result.FamilyMissing ? "Font family unavailable." : "Font variant unavailable.";
            return new(result.FamilyMissing ? "FONT001" : "FONT002",
                fonts.Strict ? IssueSeverity.Error : IssueSeverity.Warning, "Resources",
                (translate?.Invoke(message) ?? message) + $" {font.Family} ({font.Style}) → {result.Family} ({result.Style})",
                "Register the font or choose another family.", id, path);
        }

        IEnumerable<ReportIssue> CheckRunFonts(TextBoxElement box, IReadOnlyList<TextRun> runs,
            Styling.Font basis, string prefix)
        {
            for (int i = 0; i < runs.Count; i++)
            {
                var run = runs[i];
                if (run.PropertyExpressions.ContainsKey("Style.Font.Family")) continue;
                var font = run.Style?.Font ?? basis;
                var effective = font.WithStyle((font.Style | run.AddStyle) & ~run.RemoveStyle);
                if (effective == basis) continue;
                if (FontProblem(effective, box.Id, $"{prefix}[{i}].Style.Font") is { } issue) yield return issue;
            }
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (items, area, inDetail) in Regions())
        {
            foreach (var issue in CheckElements(items, new LayoutArea(area, null), inDetail)) yield return issue;
        }
        foreach (var diagnostic in new LayoutExpressionValidator(report, new Dictionary<string, object?>(), new ExpressionCompiler()).Validate())
        {
            var owner = diagnostic.Property.Split('.')[0];
            yield return new(diagnostic.Code, IssueSeverity.Error, "Expressions", diagnostic.Format(translate),
                "Review the expression and its dependencies.", owners.GetValueOrDefault(owner), diagnostic.Property);
        }

        IEnumerable<(IEnumerable<ReportElement>, Unit, bool)> Regions()
        {
            foreach (var band in new[] { report.PageHeader, report.ReportHeader, report.ReportFooter, report.PageFooter })
                if (band is not null) yield return (band.Elements, page.ContentWidth, false);
            foreach (var group in report.Groups)
            {
                if (group.Header is not null) yield return (group.Header.Elements, width, false);
                if (group.Footer is not null) yield return (group.Footer.Elements, width, false);
            }
            yield return (report.Detail.Elements, width, true);
            foreach (var child in report.Detail.SubDetails)
            {
                if (child.Header is not null) yield return (child.Header.Elements, width, false);
                yield return (child.Elements, width, false);
                if (child.Footer is not null) yield return (child.Footer.Elements, width, false);
            }
        }

        IEnumerable<ReportIssue> CheckElements(IEnumerable<ReportElement> elements, LayoutArea area, bool inDetail, bool visibleParent = true)
        {
            var text = new List<Rectangle>();
            foreach (var item in elements.OrderBy(e => e.Bounds.Y.Mils))
            {
                cancellationToken.ThrowIfCancellationRequested();
                owners[item.Name ?? item.Id] = item.Id;
                if (!ids.Add(item.Id))
                {
                    yield return new("ID001", IssueSeverity.Error, "Components", "Duplicate component identifier.", "Use a unique name.", item.Id);
                }
                foreach (var rule in item.ConditionalFormats)
                {
                    if (rule.Style.BasedOn is { Length: > 0 } reference && !report.NamedStyles.ContainsKey(reference))
                    {
                        yield return new("STYLE001", IssueSeverity.Warning, "Resources", "Named style was not found.",
                            "Choose an existing style.", item.Id, "ConditionalFormats");
                    }
                }
                if (item.Style.BasedOn is { Length: > 0 } style && !report.NamedStyles.ContainsKey(style))
                {
                    yield return new("STYLE001", IssueSeverity.Warning, "Resources", "Named style was not found.", "Choose an existing style.", item.Id, "Style.BasedOn");
                }
                if (fonts is not null && !item.PropertyExpressions.Keys.Any(p => p is "Style.Font" or "Style.Font.Family"))
                {
                    var font = Internal.StyleResolver.WithNamedBase(item.Style, named).Font;
                    if (FontProblem(font, item.Id, "Style.Font") is { } issue) yield return issue;
                    if (item is TextBoxElement box)
                    {
                        var basis = font ?? Styling.Font.Default;
                        if (box.Paragraphs.Count == 0)
                        {
                            foreach (var problem in CheckRunFonts(box, box.TextRuns, basis, "TextRuns")) yield return problem;
                        }
                        for (int i = 0; i < box.Paragraphs.Count; i++)
                        {
                            foreach (var problem in CheckRunFonts(box, box.Paragraphs[i].Runs, basis, $"Paragraphs[{i}].Runs"))
                            {
                                yield return problem;
                            }
                        }
                    }
                }
                var bounds = item.Bounds;
                var visible = visibleParent && item.Visible && !item.PropertyExpressions.ContainsKey("Visible");
                if (visible && area.Overflow(item) is { } property)
                {
                    yield return new("AREA001", IssueSeverity.Warning, "Layout", "Component exceeds the design area.",
                        "Check the position and size in the local frame.", item.Id, property);
                }
                if (item is IElementContainer rectangle)
                {
                    foreach (var issue in CheckElements(rectangle.Children, LayoutArea.ForChildren(item), inDetail, visible)) yield return issue;
                }
                if (item is ImageElement image && image.Source switch
                {
                    ImageSourceKind.Inline => image.InlineData.Count == 0,
                    ImageSourceKind.Expression => string.IsNullOrWhiteSpace(image.Expression),
                    _ => string.IsNullOrWhiteSpace(image.Path)
                })
                {
                    yield return new("IMAGE001", IssueSeverity.Warning, "Resources", "Missing image source.", "Select an image.", item.Id);
                }
                if (item is TablixElement table)
                {
                    if (inDetail && table.MayRepeatDetailSource(report.Detail.DataSetName))
                    {
                        yield return new("TABLE004", IssueSeverity.Warning, "Tablix",
                            "The table may repeat the entire data source for each detail record.",
                            "Review the detail source or move the table to the report header.", item.Id, "DataSetName");
                    }
                    if (table.Cells.Count == 0 || (table.ColumnGroups.Count > 0 && table.GetMeasureCells().Count == 0))
                    {
                        yield return new("TABLE001", IssueSeverity.Error, "Tablix", "No cells or measures.", "Add a column or measure.", item.Id);
                    }
                    if (table.DataSetName is { Length: > 0 } data && !sources.Contains(data))
                    {
                        yield return new("TABLE002", IssueSeverity.Warning, "Tablix", "Unknown matrix source.", "Review data sources.", item.Id, "DataSetName");
                    }
                    if (table.MasterRelation is { Length: > 0 } name && !relations.Any(r => r.Name == name))
                    {
                        yield return new("TABLE003", IssueSeverity.Error, "Tablix", "Unknown master relation.", "Review data sources.", item.Id, "MasterRelation");
                    }
                }
                if (!visible || item is not (LabelElement or TextBoxElement) ||
                    item.PropertyExpressions.Keys.Any(key => key == "Bounds" || key.StartsWith("Bounds.", StringComparison.Ordinal)))
                {
                    continue;
                }
                text.RemoveAll(other => other.Bottom <= bounds.Y);
                if (text.Any(other => Math.Min(other.Right.Mils, bounds.Right.Mils) - Math.Max(other.X.Mils, bounds.X.Mils) > 4 &&
                    Math.Min(other.Bottom.Mils, bounds.Bottom.Mils) - Math.Max(other.Y.Mils, bounds.Y.Mils) > 4))
                {
                    yield return new("OVERLAP", IssueSeverity.Information, "Layout", "Text areas overlap.", "Check whether the overlap is intentional.", item.Id, "Bounds.X");
                }
                text.Add(bounds);
            }
        }
    }
}
