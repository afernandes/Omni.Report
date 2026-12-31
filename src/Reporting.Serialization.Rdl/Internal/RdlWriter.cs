using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Parameters;
using Reporting.Styling;

namespace Reporting.Serialization.Internal;

/// <summary>
/// Builds the RDL (<c>&lt;Report&gt;</c>) XML tree for a <see cref="ReportDefinition"/> — the structural
/// inverse of <see cref="RdlImporter"/>. Emits the official SSRS namespace
/// (<c>…/sqlserver/reporting/2016/01/reportdefinition</c>), the SAME one the importer reads, so a report can
/// round-trip <c>.rdl → import → edit → export → .rdl</c> and interoperate with SSRS / Report Builder.
/// <para>PR1: page skeleton. PR2: simple report items (Textbox/Label, Line, Rectangle + nested children,
/// Image) with their <c>&lt;Style&gt;</c>, mapping the static bands to <c>Body</c>/<c>PageHeader</c>/
/// <c>PageFooter</c>. Data regions (Tablix/Chart/Gauge from Detail + Groups), DataSets and parameters arrive
/// in later phases — they are recorded in the <c>warnings</c> list meanwhile (never a silent drop).</para>
/// </summary>
internal static partial class RdlWriter
{
    internal static readonly XNamespace Rdl =
        "http://schemas.microsoft.com/sqlserver/reporting/2016/01/reportdefinition";

    // The MS report-designer extension namespace, carrying rd:TypeName on DataSet fields (SSRS emits it).
    internal static readonly XNamespace RdlDesigner =
        "http://schemas.microsoft.com/SQLServer/reporting/reportdesigner";

    // Prefix for a report-item @Name synthesized when the model element has none (RDL requires @Name). The
    // importer strips it so synthetic names never leak into the model. Reserved — authors should not use it.
    internal const string SyntheticNamePrefix = "omni_auto_";

    // RDL <Visibility>: Hidden (OmniReport stores Visible, the inverse) and the drill-down ToggleItem — the exact
    // inverse of RdlImporter.ApplyCommon/ReadToggle. Under a ToggleItem, a constant Hidden means "starts collapsed"
    // (InitiallyHidden) and an expression Hidden is the conditional visibility, so Hidden carries the expression when
    // there is one and the initial state otherwise. What does not fit — a permanent Visible=false, or InitiallyHidden
    // next to an expression — travels as omni: custom properties (WriteCustomProperties).
    private static XElement? WriteVisibility(ReportElement el)
    {
        bool toggled = !string.IsNullOrEmpty(el.ToggleItemId);
        var visibleExpression = el.PropertyExpressions.GetValueOrDefault(nameof(ReportElement.Visible));
        string? expressionHidden = string.IsNullOrEmpty(visibleExpression)
            ? null
            : "=Not(" + RdlExpressionReverse.ToRdl(visibleExpression)[1..] + ")"; // drop the leading '='
        string? hidden = toggled ? expressionHidden ?? (el.InitiallyHidden ? "true" : null)
            : expressionHidden ?? (!el.Visible ? "true" : null);
        if (hidden is null && !toggled)
        {
            return null;
        }
        var visibility = new XElement(Rdl + "Visibility");
        if (hidden is not null)
        {
            visibility.Add(new XElement(Rdl + "Hidden", hidden));
        }
        if (!string.IsNullOrEmpty(el.ToggleItemId))
        {
            visibility.Add(new XElement(Rdl + "ToggleItem", el.ToggleItemId));
        }
        return visibility;
    }

    public static XDocument Write(ReportDefinition def, List<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(def);
        ArgumentNullException.ThrowIfNull(warnings);
        var page = def.PageSetup;
        var report = new XElement(Rdl + "Report",
            new XAttribute(XNamespace.Xmlns + "rd", RdlDesigner));

        var vbModules = def.Scripts.Where(module => module.LanguageId == "VisualBasic" && module.Version == 1).ToArray();
        if (vbModules.Length > 0)
        {
            report.Add(new XElement(Rdl + "Code", string.Join("\n", vbModules.Select(module => module.Source))));
        }
        foreach (var module in def.Scripts.Except(vbModules))
        {
            warnings.Add($"RDL cannot represent script module '{module.Name}' ({module.LanguageId}, version {module.Version}).");
        }

        // The Body is RDL's flat design canvas. The importer turns free Body items into a ReportHeader band,
        // so the inverse writes ReportHeader (and any static ReportFooter) items back into Body.ReportItems.
        var bodyItems = new XElement(Rdl + "ReportItems");

        // A data-bound Detail with a repeating column-header PageHeader and no Groups is exactly what the
        // importer's TryFlatTablixBands produces by DECOMPOSING a single flat <Tablix> (column-header band +
        // detail band). The inverse reconstructs that one flat <Tablix> as the sole Body item, suppressing the
        // <PageHeader> section (the importer only re-decomposes when the page has no <PageHeader>).
        //
        // The shape must match UNAMBIGUOUSLY — only re-fold what the importer would have produced. A genuine
        // page header (free-positioned, non-Label, or unaligned to the data columns), a ColSpan/gappy layout,
        // or a filtered/sorted Detail are NOT flat tables; folding them would corrupt a legitimate report, so
        // they fall through to a warning instead.
        var flatTable = def.Detail is { DataSetName: not null, Elements.Count: > 0 }
            && def.Groups.Count == 0
            && (def.ReportHeader is null || def.ReportHeader.Elements.Count == 0)
            && (def.ReportFooter is null || def.ReportFooter.Elements.Count == 0)
            && def.Detail.FilterExpression is null
            && def.Detail.SortExpressions.Count == 0
            && IsReconstructableFlatTable(def.PageHeader, def.Detail);

        if (flatTable)
        {
            bodyItems.Add(WriteFlatTablix(def.PageHeader, def.Detail, warnings));
        }
        else
        {
            if (def.ReportHeader is { } rh)
            {
                WriteReportItems(bodyItems, rh.Elements, warnings);
            }
            if (def.ReportFooter is { Elements.Count: > 0 } rf)
            {
                WriteReportItems(bodyItems, rf.Elements, warnings);
                if (Descendants(rf.Elements).OfType<TablixElement>().Any() && def.Detail.Elements.Count > 0)
                {
                    warnings.Add("RDL_FOOTER_SCOPE: The report footer matrix becomes a static Body item. Its placement after the detail cannot be preserved.");
                }
            }
            if (def.Groups.Count > 0)
            {
                warnings.Add("Grupos (Groups) → <Tablix> hierarchy: exportação é uma fase posterior.");
            }
            if (def.Detail.Elements.Count > 0)
            {
                // A purely static detail → Body items. A data-bound detail that ISN'T a clean flat table (Groups,
                // a graphical page header, overlapping/zero-width cells, filters/sort) still has its elements
                // emitted as Body items so the DATA is never dropped — only the data-region binding (DataSetName)
                // and band type can't round-trip without the flat shape, which is warned. A genuine page header
                // is meanwhile preserved (the <PageHeader> section is not suppressed when flatTable is false).
                WriteReportItems(bodyItems, def.Detail.Elements.Select(e => BindDetailMatrix(e, def)), warnings);
                if (def.Detail.DataSetName is not null || def.Groups.Count > 0)
                {
                    warnings.Add($"RDL_DETAIL_SCOPE: DetailBand items are exported as static Body items. " +
                        $"Repetition by dataset '{def.Detail.DataSetName}' or group cannot be preserved.");
                }
            }
        }

        // The importer maps <Body><Height> onto the ReportHeader band's height, so the inverse writes that
        // band's height back (preserving the round-trip). Falls back to the printable area / a default.
        var bodyHeight = def.ReportHeader is { } rhBand && rhBand.Height.Mils > 0 ? rhBand.Height
            : page.ContentHeight.ToMm() > 0 ? page.ContentHeight : Unit.FromMm(100);
        // <ReportItems> requires ≥1 item — omit it entirely when the body is empty (the <Body> stays valid via
        // its <Height>); an empty <ReportItems> is XSD-invalid.
        var bodyEl = new XElement(Rdl + "Body", new XElement(Rdl + "Height", Size(bodyHeight)));
        if (bodyItems.HasElements)
        {
            bodyEl.Add(bodyItems);
        }

        var pageEl = new XElement(Rdl + "Page",
            // When the flat-table Tablix was reconstructed, its column headers ARE the PageHeader — don't also
            // emit a <PageHeader> section, or the importer won't re-decompose (it needs pageHasHeader==false).
            flatTable ? null : WriteBandSection(def.PageHeader, "PageHeader", warnings),
            new XElement(Rdl + "PageHeight", Size(page.PageHeight)),
            new XElement(Rdl + "PageWidth", Size(page.PageWidth)),
            new XElement(Rdl + "LeftMargin", Size(page.Margins.Left)),
            new XElement(Rdl + "RightMargin", Size(page.Margins.Right)),
            new XElement(Rdl + "TopMargin", Size(page.Margins.Top)),
            new XElement(Rdl + "BottomMargin", Size(page.Margins.Bottom)),
            WriteBandSection(def.PageFooter, "PageFooter", warnings));
        if (page.Columns > 1)
        {
            pageEl.Add(new XElement(Rdl + "Columns", page.Columns.ToString(CultureInfo.InvariantCulture)));
            pageEl.Add(new XElement(Rdl + "ColumnSpacing", Size(page.ColumnSpacing)));
        }

        // RDL 2016: <Report> no longer takes a direct <Body>; Body/Width/Page live inside
        // <ReportSections><ReportSection>. OmniReport's single-canvas model maps to exactly one section.
        report.Add(new XElement(Rdl + "ReportSections",
            new XElement(Rdl + "ReportSection",
                bodyEl,
                new XElement(Rdl + "Width", Size(page.ContentWidth)),
                pageEl)));

        WriteParameters(report, def, warnings);
        WriteDataSets(report, def, warnings);
        WriteVariables(report, def, warnings);

        RdlGlobalization.Write(report, def, warnings);
        AddIfPresent(report, def, "Description", "Description");
        AddIfPresent(report, def, "Author", "Author");

        ResolveToggleReferences(report, def);
        return new XDocument(new XDeclaration("1.0", "utf-8", null), report);
    }

    // ReportElement.ToggleItemId names the toggling TextBox either by its Bookmark (CodeFirst: ToggleItem(bookmark)) or,
    // for imported RDL, by its Name. RDL resolves <ToggleItem> by item Name only, so a bookmark reference is rewritten to
    // the exported Name of the text item carrying it. A value that already names an exported Textbox is left alone.
    private static void ResolveToggleReferences(XElement report, ReportDefinition def)
    {
        var toggles = report.Descendants(Rdl + "ToggleItem").ToList();
        if (toggles.Count == 0)
        {
            return;
        }
        var textboxNames = report.Descendants(Rdl + "Textbox")
            .Select(t => (string?)t.Attribute("Name"))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        var nameByBookmark = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in AllElements(def))
        {
            if (element is TextBoxElement or LabelElement && !string.IsNullOrEmpty(element.Bookmark))
            {
                nameByBookmark.TryAdd(element.Bookmark!, string.IsNullOrEmpty(element.Name)
                    ? SyntheticNamePrefix + element.Id
                    : element.Name);
            }
        }
        foreach (var toggle in toggles)
        {
            if (!textboxNames.Contains(toggle.Value) && nameByBookmark.TryGetValue(toggle.Value, out var name))
            {
                toggle.Value = name;
            }
        }
    }

    // Moving a detail matrix to the RDL Body removes its band context. Keep the known child dataset
    // even when the permissive projection has to drop the link to the current parent.
    private static ReportElement BindDetailMatrix(ReportElement element, ReportDefinition definition)
    {
        if (element is RectangleElement { Children.Count: > 0 } container)
        {
            return container with { Children = new(container.Children.Select(e => BindDetailMatrix(e, definition))) };
        }
        if (element is TablixElement { DataSetName: null, RowGroups.Count: > 0, ColumnGroups.Count: > 0 } matrix)
        {
            var source = string.IsNullOrWhiteSpace(matrix.MasterRelation)
                ? definition.Detail.DataSetName
                : matrix.ResolveMasterRelation(definition)?.ChildSource;
            return matrix with { DataSetName = source };
        }
        return element;
    }

    private static IEnumerable<ReportElement> AllElements(ReportDefinition def)
    {
        var bands = new List<IBand?> { def.ReportHeader, def.PageHeader, def.Detail, def.PageFooter, def.ReportFooter };
        bands.AddRange(def.Groups);
        return Descendants(bands.OfType<IBand>().SelectMany(b => b.Elements)
            .Concat(def.Detail.SubDetails.SelectMany(s => s.Elements)));
    }

    private static IEnumerable<ReportElement> Descendants(IEnumerable<ReportElement> elements)
    {
        var pending = new Stack<ReportElement>(elements);
        while (pending.TryPop(out var element))
        {
            yield return element;
            if (element is RectangleElement rect)
            {
                foreach (var child in rect.Children) pending.Push(child);
            }
            else if (element is TablixElement tablix)
            {
                foreach (var cell in tablix.Cells)
                {
                    if (cell.Content is not null) pending.Push(cell.Content);
                }
            }
        }
    }

    // ── ReportParameters ──────────────────────────────────────────────────────────

    private static void WriteParameters(XElement report, ReportDefinition def, List<string> warnings)
    {
        if (def.Parameters.Count == 0)
        {
            return;
        }
        var ps = new XElement(Rdl + "ReportParameters");
        foreach (var p in def.Parameters)
        {
            ps.Add(WriteParameter(p, warnings));
        }
        report.Add(ps);
    }

    private static XElement WriteParameter(ReportParameter p, List<string> warnings)
    {
        var el = new XElement(Rdl + "ReportParameter",
            new XAttribute("Name", p.Name),
            new XElement(Rdl + "DataType", ParameterDataType(p.ValueType, p.Name, warnings)));
        if (p.Prompt is not null)
        {
            el.Add(new XElement(Rdl + "Prompt", p.Prompt));
        }
        // RDL booleans default to false; emit only when set (cleaner XML, same re-import).
        if (p.Nullable) { el.Add(new XElement(Rdl + "Nullable", "true")); }
        if (p.AllowBlank) { el.Add(new XElement(Rdl + "AllowBlank", "true")); }
        if (p.Hidden) { el.Add(new XElement(Rdl + "Hidden", "true")); }
        if (p.AllowMultiple) { el.Add(new XElement(Rdl + "MultiValue", "true")); } // RDL MultiValue ↔ AllowMultiple
        if (p.DefaultValue is not null)
        {
            // DateTime must be ISO-8601 ("o") so it round-trips exactly (Convert.ToString drops sub-seconds and
            // emits a non-ISO form SSRS rejects); other scalars use the invariant general form.
            var raw = p.DefaultValue is DateTime dt
                ? dt.ToString("o", CultureInfo.InvariantCulture)
                : Convert.ToString(p.DefaultValue, CultureInfo.InvariantCulture) ?? string.Empty;
            if (raw.StartsWith('='))
            {
                warnings.Add($"ReportParameter '{p.Name}': DefaultValue '{raw}' começa com '=' — o RDL o trata como expressão e o reimport o descarta (perda no round-trip).");
            }
            el.Add(new XElement(Rdl + "DefaultValue",
                new XElement(Rdl + "Values", new XElement(Rdl + "Value", raw))));
        }
        else if (!string.IsNullOrEmpty(p.DefaultValueExpression))
        {
            // Expression default → RDL <Value> with the leading '=' form (the importer's Convert reverses it).
            el.Add(new XElement(Rdl + "DefaultValue",
                new XElement(Rdl + "Values", new XElement(Rdl + "Value", ValueOf(p.DefaultValueExpression)))));
        }
        var valid = WriteValidValues(p.AvailableValues, p.Name, warnings);
        if (valid is not null)
        {
            el.Add(valid);
        }
        // Required is DERIVED on import (!Nullable && no <DefaultValue>); RDL has no <Required>, so a model
        // whose Required disagrees with that derivation can't round-trip the flag — warn, don't drop silently.
        var derivedRequired = !p.Nullable && p.DefaultValue is null && p.DefaultValueExpression is null;
        if (p.Required != derivedRequired)
        {
            warnings.Add($"ReportParameter '{p.Name}': Required={p.Required} não é representável em RDL " +
                $"(é derivado de Nullable/DefaultValue) — reimporta como {derivedRequired}.");
        }
        return el;
    }

    private static XElement? WriteValidValues(ParameterAvailableValues? av, string name, List<string> warnings)
    {
        if (av is null)
        {
            return null;
        }
        if (av.IsQuery)
        {
            // RDL <ValidValues> is query XOR static; a model carrying both loses the static list here.
            if (av.Values.Count > 0)
            {
                warnings.Add($"ReportParameter '{name}': AvailableValues combina query e lista estática; o RDL <ValidValues> é exclusivo — a lista estática não é exportada.");
            }
            var dsRef = new XElement(Rdl + "DataSetReference",
                new XElement(Rdl + "DataSetName", av.DataSet),
                new XElement(Rdl + "ValueField", av.ValueField ?? string.Empty));
            if (av.LabelField is not null)
            {
                dsRef.Add(new XElement(Rdl + "LabelField", av.LabelField));
            }
            return new XElement(Rdl + "ValidValues", dsRef);
        }
        if (av.Values.Count > 0)
        {
            var values = new XElement(Rdl + "ParameterValues");
            foreach (var v in av.Values)
            {
                var item = new XElement(Rdl + "ParameterValue", new XElement(Rdl + "Value", v.Value));
                if (v.Label is not null)
                {
                    item.Add(new XElement(Rdl + "Label", v.Label));
                }
                values.Add(item);
            }
            return new XElement(Rdl + "ValidValues", values);
        }
        return null;
    }

    private static string ParameterDataType(Type t, string name, List<string> warnings)
    {
        if (t == typeof(int)) { return "Integer"; }
        if (t == typeof(double)) { return "Float"; }
        // RDL's <DataType> enum has no "Decimal" — Float is its closest representable type (the value itself
        // still round-trips exactly via the literal <Value>; only the declared type widens to double on reimport).
        if (t == typeof(decimal)) { return "Float"; }
        if (t == typeof(bool)) { return "Boolean"; }
        if (t == typeof(DateTime)) { return "DateTime"; }
        if (t != typeof(string))
        {
            warnings.Add($"ReportParameter '{name}': tipo {t.Name} não tem equivalente RDL — exportado como String (reimporta como string).");
        }
        return "String";
    }

    // ── DataSets (a DataSourceDefinition maps to one <DataSet>) ─────────────────────

    private static void WriteDataSets(XElement report, ReportDefinition def, List<string> warnings)
    {
        if (def.DataSources.Count == 0)
        {
            return;
        }
        var sets = new XElement(Rdl + "DataSets");
        foreach (var ds in def.DataSources)
        {
            sets.Add(WriteDataSet(def, ds, warnings));
        }
        report.Add(sets);
    }

    private static XElement WriteDataSet(ReportDefinition report, DataSourceDefinition ds, List<string> warnings)
    {
        var dataSet = new XElement(Rdl + "DataSet", new XAttribute("Name", ds.Name));

        // <Query> rebuilt from the reserved Parameters keys (_sql / _storedProc / param:*) — inverse of
        // ReadDataSet's encoding. Keys beginning with '_' (other than the two above) are designer connection
        // metadata, NOT query parameters — never emit them as <QueryParameter> (would corrupt the re-import).
        var query = new XElement(Rdl + "Query");
        if (ds.Parameters.TryGetValue("_sql", out var sql) && !string.IsNullOrEmpty(sql))
        {
            query.Add(new XElement(Rdl + "DataSourceName", ds.Name + "DataSource")); // synthetic; importer ignores
            if (ds.Parameters.TryGetValue("_storedProc", out var sp) &&
                string.Equals(sp, "true", StringComparison.OrdinalIgnoreCase))
            {
                query.Add(new XElement(Rdl + "CommandType", "StoredProcedure"));
            }
            query.Add(new XElement(Rdl + "CommandText", sql)); // raw SQL — NOT through RdlExpressionReverse
        }
        var queryParams = new XElement(Rdl + "QueryParameters");
        foreach (var kv in ds.Parameters)
        {
            if (!kv.Key.StartsWith("param:", StringComparison.Ordinal))
            {
                continue;
            }
            var sqlName = kv.Key["param:".Length..];
            var parts = kv.Value.Split('|', 2);             // encoding: "reportParameter|literal"
            var repParam = parts.Length > 0 ? parts[0] : string.Empty;
            var literal = parts.Length > 1 ? parts[1] : string.Empty;
            var value = !string.IsNullOrEmpty(repParam)
                ? RdlExpressionReverse.ToRdl("Parameters." + repParam) // → =Parameters!P.Value
                : literal;
            // A literal that itself starts with '=' would be re-read as an RDL expression (and silently turned
            // into a parameter binding or mangled) — warn rather than corrupt it on the round-trip.
            if (string.IsNullOrEmpty(repParam) && literal.StartsWith('='))
            {
                warnings.Add($"DataSet '{ds.Name}', parâmetro '{sqlName}': valor literal '{literal}' começa com '=' e o RDL o trataria como expressão — não round-trippa como literal.");
            }
            queryParams.Add(new XElement(Rdl + "QueryParameter", new XAttribute("Name", sqlName),
                new XElement(Rdl + "Value", value)));
        }
        // Designer connection metadata (provider/connection string/timeout) has no <DataSet> home and the
        // importer doesn't read <DataSources>; flag the loss rather than dropping it silently.
        if (ds.Parameters.ContainsKey("_kind") || ds.Parameters.ContainsKey("_connection") || ds.Parameters.ContainsKey("_timeout"))
        {
            warnings.Add($"DataSet '{ds.Name}': metadados de conexão do designer (provider/connection string/timeout) não são exportados para RDL — perda no round-trip.");
        }
        if (queryParams.HasElements)
        {
            query.Add(queryParams);
        }
        if (query.HasElements)
        {
            dataSet.Add(query);
        }

        // <Fields>: a DataField (no <Value>) carries <DataField> + optional rd:TypeName; a CalculatedField
        // carries <Value> (the importer distinguishes by the presence of <Value>).
        var fields = new XElement(Rdl + "Fields");
        foreach (var f in ds.Fields)
        {
            var field = new XElement(Rdl + "Field", new XAttribute("Name", f.Name),
                new XElement(Rdl + "DataField", f.Name)); // model has no physical column name → reuse Name
            var typeName = ClrTypeName(f.FieldType, $"DataSet '{ds.Name}', campo '{f.Name}'", warnings);
            if (typeName is not null)
            {
                field.Add(new XElement(RdlDesigner + "TypeName", typeName));
            }
            if (f.DisplayName is not null)
            {
                warnings.Add($"DataSet '{ds.Name}', campo '{f.Name}': DisplayName '{f.DisplayName}' não tem elemento RDL — perde no round-trip.");
            }
            fields.Add(field);
        }
        foreach (var c in ds.CalculatedFields)
        {
            // A calculated field carries <Value>; rd:TypeName round-trips its ResultType (read back below).
            var calc = new XElement(Rdl + "Field", new XAttribute("Name", c.Name),
                new XElement(Rdl + "Value", RdlExpressionReverse.ToRdl(c.Expression)));
            var resultType = ClrTypeName(c.ResultType, $"DataSet '{ds.Name}', campo calculado '{c.Name}'", warnings);
            if (resultType is not null)
            {
                calc.Add(new XElement(RdlDesigner + "TypeName", resultType));
            }
            fields.Add(calc);
        }
        if (fields.HasElements)
        {
            dataSet.Add(fields);
        }

        if (ds.SortExpressions.Count > 0)
        {
            var sorts = new XElement(Rdl + "SortExpressions");
            foreach (var s in ds.SortExpressions)
            {
                var sort = new XElement(Rdl + "SortExpression",
                    new XElement(Rdl + "Value", RdlExpressionReverse.ToRdl(s.Expression)));
                if (s.Direction == SortDirection.Descending)
                {
                    sort.Add(new XElement(Rdl + "Direction", "Descending")); // Ascending is the default
                }
                sorts.Add(sort);
            }
            dataSet.Add(sorts);
        }

        if (!string.IsNullOrEmpty(ds.FilterExpression))
        {
            if (RdlDataSetFilters.Restore(report, ds.Name, ds.FilterExpression) is { } filters)
                dataSet.Add(filters);
            else
                warnings.Add($"RDL_FILTER: DataSet '{ds.Name}': FilterExpression cannot be reconstructed as RDL Filters.");
        }
        // Master-detail (DataMember/Relations) maps to nested data regions in RDL, not onto a flat <DataSet>.
        if (ds.DataMember is not null || ds.Relations.Count > 0)
        {
            warnings.Add($"DataSet '{ds.Name}': DataMember/Relations (master-detail) não têm representação em <DataSet> RDL — perdem no round-trip.");
        }
        return dataSet;
    }

    // Inverse of RdlImporter.MapClrType — null (→ omit <TypeName>) for any type outside the mapped set,
    // warning so an unrepresentable field type isn't dropped silently.
    private static string? ClrTypeName(Type? t, string ctx, List<string> warnings)
    {
        if (t is null) { return null; }
        if (t == typeof(int)) { return "System.Int32"; }
        if (t == typeof(decimal)) { return "System.Decimal"; }
        if (t == typeof(double)) { return "System.Double"; }
        if (t == typeof(bool)) { return "System.Boolean"; }
        if (t == typeof(DateTime)) { return "System.DateTime"; }
        if (t == typeof(string)) { return "System.String"; }
        warnings.Add($"{ctx}: tipo {t.Name} não tem equivalente RDL — <TypeName> omitido (reimporta sem tipo).");
        return null;
    }

    // ── Variables (report-scope only — the importer re-reads no others) ─────────────

    private static void WriteVariables(XElement report, ReportDefinition def, List<string> warnings)
    {
        if (def.Variables.Count == 0)
        {
            return;
        }
        var vars = new XElement(Rdl + "Variables");
        foreach (var v in def.Variables)
        {
            if (v.Scope != VariableScope.Report)
            {
                warnings.Add($"Variable '{v.Name}' (escopo {v.Scope}): RDL só relê variáveis de escopo Report — perde no round-trip.");
                continue;
            }
            if (v.InitialValue is not null)
            {
                warnings.Add($"Variable '{v.Name}': InitialValue não tem campo nativo em <Variable> RDL — perde no round-trip.");
            }
            vars.Add(new XElement(Rdl + "Variable", new XAttribute("Name", v.Name),
                new XElement(Rdl + "Value", RdlExpressionReverse.ToRdl(v.Expression))));
        }
        if (vars.HasElements)
        {
            report.Add(vars);
        }
    }

    // <PageHeader>/<PageFooter> carry Height + PrintOnFirstPage/PrintOnLastPage + ReportItems.
    private static XElement? WriteBandSection(ReportBand? band, string element, List<string> warnings)
    {
        if (band is null || band.Elements.Count == 0)
        {
            return null;
        }
        var items = new XElement(Rdl + "ReportItems");
        WriteReportItems(items, band.Elements, warnings);
        var section = new XElement(Rdl + element,
            new XElement(Rdl + "Height", Size(band.Height)),
            new XElement(Rdl + "PrintOnFirstPage", Bool(band.PrintOnFirstPage)),
            new XElement(Rdl + "PrintOnLastPage", Bool(band.PrintOnLastPage)));
        // Omit <ReportItems> if every element was unsupported/dropped — an empty <ReportItems> is XSD-invalid
        // (the section still round-trips its Height).
        if (items.HasElements)
        {
            section.Add(items);
        }
        return section;
    }

    private static void WriteReportItems(XElement parent, IEnumerable<ReportElement> elements, List<string> warnings)
    {
        foreach (var el in elements)
        {
            var item = WriteItem(el, warnings);
            if (item is not null)
            {
                parent.Add(item);
            }
        }
    }

    // One <ReportItem> for a model element. Returns null (with a warning) for kinds not yet supported.
    private static XElement? WriteItem(ReportElement el, List<string> warnings)
    {
        XElement? item = el switch
        {
            LabelElement lbl => Textbox(TextRunValue(lbl.Text ?? string.Empty)),
            TextBoxElement tb => WriteTextBox(tb, warnings),
            BarcodeElement code when RdlBarcode.Supports(code) => WriteBarcodeSymbol(code, warnings),
            LineElement line => WriteLine(line),
            RectangleElement rect => WriteRectangle(rect, warnings),
            ImageElement img => WriteImage(img, warnings),
            TablixElement tablix => WriteTablix(tablix, warnings),
            ChartElement chart => WriteChart(chart, warnings),
            GaugeElement gauge => WriteGauge(gauge),
            SubreportElement sub => WriteSubreport(sub, warnings),
            _ => Unsupported(el, warnings),
        };
        if (item is null)
        {
            return null;
        }
        WriteCommon(item, el, warnings);
        return item;
    }

    private static XElement WriteBarcodeSymbol(BarcodeElement code, List<string> warnings)
    {
        if (code.Gs1?.Format == Gs1Format.DigitalLink)
        {
            warnings.Add("RDL_DIGITALLINK: External readers cannot resolve the host-owned Digital Link. OmniReport restores its fields.");
            return Textbox(TextRunValue("GS1 Digital Link"));
        }
        if (code.Symbology == BarcodeSymbology.Pdf417)
        {
            warnings.Add("RDL_PDF417: External readers display a placeholder. OmniReport restores the PDF417 symbol.");
            return Textbox(TextRunValue("PDF417"));
        }
        warnings.Add("RDL_DATAMATRIX: External readers display the value as text. OmniReport restores the symbol from custom properties.");
        return Textbox(TextRunValue(ValueOf(code.PropertyExpressions.GetValueOrDefault(nameof(code.Expression)) ?? code.Expression)));
    }

    private static XElement? Unsupported(ReportElement el, List<string> warnings)
    {
        warnings.Add($"{el.GetType().Name} '{el.Name ?? el.Id}': exportação RDL é uma fase posterior.");
        return null;
    }

    // ── Data-viz (Chart/Gauge/Subreport) — inverses of ChartItem/GaugeItem/SubreportItem ──
    // The importer reads a deliberately FLATTENED subset of each; these writers re-emit exactly that subset so
    // an imported .rdl round-trips by value. Model fields with no RDL counterpart (Chart Title/Legend/series
    // colour & Size/High/Low, Subreport InlineDefinition/DataExpression) are warned, never dropped silently.
    //
    // Value/expression fields use ValueRoundTrip (NOT plain ValueOf): the importer stores a literal RDL value
    // verbatim, but ValueOf would mark it as an expression ('='-prefix) and re-import would fold '&'/'Like' into
    // Concat/Like. ValueRoundTrip only uses ValueOf when it survives the importer's Convert; else emits literal.

    private static XElement WriteChart(ChartElement chart, List<string> warnings)
    {
        var seriesCollection = new XElement(Rdl + "ChartSeriesCollection");
        foreach (var s in chart.Series)
        {
            seriesCollection.Add(new XElement(Rdl + "ChartSeries", new XAttribute("Name", s.Name),
                new XElement(Rdl + "Type", ChartTypeName(chart.Kind)),
                // RDL 2016: <ChartDataPoints><ChartDataPoint><ChartDataPointValues><Y> (the 2010 <DataPoints>
                // /<DataPoint>/<DataValues>/<DataValue>/<Value> shape is invalid under the 2016 schema).
                new XElement(Rdl + "ChartDataPoints",
                    new XElement(Rdl + "ChartDataPoint",
                        new XElement(Rdl + "ChartDataPointValues",
                            new XElement(Rdl + "Y", ValueRoundTrip(s.ValueExpression)))))));
            if (string.IsNullOrEmpty(s.ValueExpression))
            {
                warnings.Add($"ChartSeries '{s.Name}': sem ValueExpression — o importer descarta séries sem valor (a série não round-trippa).");
            }
            if (s.Color is not null || s.SizeExpression is not null || s.HighExpression is not null || s.LowExpression is not null)
            {
                warnings.Add($"ChartSeries '{s.Name}': Color/Size/High/Low não têm representação RDL lida — perdem no round-trip.");
            }
        }
        if (chart.Series.Count == 0)
        {
            // No series → emit a value-less placeholder carrying only the Type so the chart Kind survives the
            // round-trip (the importer reads Kind from the first series' <Type> before dropping value-less series).
            seriesCollection.Add(new XElement(Rdl + "ChartSeries", new XAttribute("Name", "Series1"),
                new XElement(Rdl + "Type", ChartTypeName(chart.Kind))));
        }
        var chartEl = new XElement(Rdl + "Chart", new XElement(Rdl + "ChartData", seriesCollection));

        // The importer applies a single category (the first <GroupExpression>) to every series; emit the first
        // series' category and warn if the model carries divergent ones.
        var category = chart.Series.Count > 0 ? chart.Series[0].CategoryExpression : null;
        if (!string.IsNullOrEmpty(category))
        {
            chartEl.Add(new XElement(Rdl + "ChartCategoryHierarchy",
                new XElement(Rdl + "ChartMembers",
                    new XElement(Rdl + "ChartMember",
                        new XElement(Rdl + "Group", new XAttribute("Name", SyntheticNamePrefix + chart.Id),
                            new XElement(Rdl + "GroupExpressions",
                                new XElement(Rdl + "GroupExpression", ValueRoundTrip(category))))))));
        }
        if (chart.Series.Any(s => s.CategoryExpression != category))
        {
            warnings.Add($"Chart '{chart.Name ?? chart.Id}': séries com categorias divergentes — só a primeira é exportada (RDL tem uma só hierarquia de categoria).");
        }
        if (chart.Title is not null || !chart.ShowLegend)
        {
            warnings.Add($"Chart '{chart.Name ?? chart.Id}': Title/ShowLegend não são lidos pelo importer — perdem no round-trip.");
        }
        return chartEl;
    }

    // Inverse of RdlImporter.MapChartKind (N→1: re-imports to the same ChartKind).
    private static string ChartTypeName(ChartKind kind) => kind switch
    {
        ChartKind.Line => "Line",
        ChartKind.Area => "Area",
        ChartKind.Pie => "Shape",
        ChartKind.Scatter => "Scatter",
        ChartKind.Bubble => "Bubble",
        ChartKind.Radar => "Polar",
        ChartKind.Stock => "Stock",
        _ => "Column", // Bar
    };

    private static XElement WriteGauge(GaugeElement gauge)
    {
        var pointerName = gauge.Kind == GaugeKind.Linear ? "LinearPointer" : "RadialPointer";
        var scale = new XElement(Rdl + (gauge.Kind == GaugeKind.Linear ? "LinearScale" : "RadialScale"),
            new XElement(Rdl + "Maximum", new XElement(Rdl + "Value", ValueRoundTrip(gauge.MaximumExpression))),
            new XElement(Rdl + "Minimum", new XElement(Rdl + "Value", ValueRoundTrip(gauge.MinimumExpression))),
            new XElement(Rdl + "GaugePointers",
                new XElement(Rdl + pointerName,
                    new XElement(Rdl + "Value", ValueRoundTrip(gauge.ValueExpression)))));
        if (gauge.Ranges.Count > 0)
        {
            var ranges = new XElement(Rdl + "ScaleRanges");
            foreach (var r in gauge.Ranges)
            {
                ranges.Add(new XElement(Rdl + "ScaleRange",
                    new XElement(Rdl + "StartValue", new XElement(Rdl + "Value", ValueRoundTrip(r.StartExpression))),
                    new XElement(Rdl + "EndValue", new XElement(Rdl + "Value", ValueRoundTrip(r.EndExpression))),
                    new XElement(Rdl + "BackgroundColor", r.ColorHex)));
            }
            scale.Add(ranges);
        }
        var gaugeBody = new XElement(Rdl + (gauge.Kind == GaugeKind.Linear ? "LinearGauge" : "RadialGauge"),
            new XElement(Rdl + "GaugeScales", scale));
        return new XElement(Rdl + "GaugePanel", new XElement(Rdl + "GaugePanelItems", gaugeBody));
    }

    private static XElement WriteSubreport(SubreportElement sub, List<string> warnings)
    {
        var subEl = new XElement(Rdl + "Subreport");
        if (!string.IsNullOrEmpty(sub.ReportId))
        {
            subEl.Add(new XElement(Rdl + "ReportName", sub.ReportId)); // literal — the importer reads it raw
        }
        else if (sub.InlineDefinition is not null)
        {
            // RDL requires <ReportName> (minOccurs=1). For an inline subreport (no external ReportId) emit the
            // inline def's name as a placeholder so the file stays XSD-valid; the real definition rides in
            // omni:InlineDefinition, and ApplyCustomProperties clears this placeholder ReportId on import.
            subEl.Add(new XElement(Rdl + "ReportName", sub.InlineDefinition.Name));
        }
        if (sub.ParameterBindings.Count > 0)
        {
            var parameters = new XElement(Rdl + "Parameters");
            foreach (var kv in sub.ParameterBindings)
            {
                parameters.Add(new XElement(Rdl + "Parameter", new XAttribute("Name", kv.Key),
                    new XElement(Rdl + "Value", ValueRoundTrip(kv.Value))));
            }
            subEl.Add(parameters);
        }
        // InlineDefinition/DataExpression are preserved losslessly via WriteCustomProperties (called by WriteCommon).
        return subEl;
    }

    // An RDL value body for an OmniReport expression that ALWAYS round-trips: ValueOf (=…) is used only when it
    // survives the importer's Convert; otherwise the value is a literal that ValueOf would mangle (text with
    // '&'/'Like', a dotted token, …), so it's emitted raw (the importer's Convert leaves a non-'=' value verbatim).
    private static string ValueRoundTrip(string? expr)
    {
        if (string.IsNullOrEmpty(expr))
        {
            return string.Empty;
        }
        var asExpression = ValueOf(expr);
        return RdlExpression.Convert(asExpression) == expr ? asExpression : expr;
    }

    // ── Tablix (matrix/crosstab) — inverse of RdlImporter.TablixItem ───────────────
    // Inverse of RdlImporter.ReadPageBreak (the 2008+ <PageBreak><BreakLocation> form).
    private static XElement? WritePageBreak(PageBreak pageBreak) => pageBreak == PageBreak.None
        ? null
        : new XElement(Rdl + "PageBreak", new XElement(Rdl + "BreakLocation", pageBreak.ToString()));

    private static XElement Textbox(params object[] content)
        => new(Rdl + "Textbox", new XElement(Rdl + "Paragraphs",
            new XElement(Rdl + "Paragraph", new XElement(Rdl + "TextRuns", content))));

    private static XElement TextRunValue(string value)
        => new(Rdl + "TextRun", new XElement(Rdl + "Value", value));

    private static XElement WriteLine(LineElement line)
    {
        var pen = line.Pen;
        // The importer maps a Line's <Style><Border> (first visible side) to its Pen; write it back so a
        // non-default pen survives the round-trip.
        return new XElement(Rdl + "Line",
            new XElement(Rdl + "Style", new XElement(Rdl + "Border",
                new XElement(Rdl + "Color", pen.Color.ToHex()),
                new XElement(Rdl + "Style", BorderStyleName(pen.Style)),
                new XElement(Rdl + "Width", Size(pen.Thickness)))));
    }

    private static XElement WriteRectangle(RectangleElement rect, List<string> warnings)
    {
        var el = new XElement(Rdl + "Rectangle");
        if (rect.Children.Count > 0)
        {
            var items = new XElement(Rdl + "ReportItems");
            WriteReportItems(items, rect.Children, warnings); // children carry relative bounds, as RDL expects
            el.Add(items);
        }
        return el;
    }

    private static XElement WriteImage(ImageElement img, List<string> warnings)
    {
        var el = new XElement(Rdl + "Image");
        switch (img.Source)
        {
            case ImageSourceKind.Path:
                el.Add(new XElement(Rdl + "Source", "External"), new XElement(Rdl + "Value", img.Path ?? string.Empty));
                break;
            case ImageSourceKind.Expression:
                el.Add(new XElement(Rdl + "Source", "External"),
                    new XElement(Rdl + "Value", RdlExpressionReverse.ToRdl(img.Expression)));
                break;
            default: // Inline/Embedded bytes — <EmbeddedImages> wiring is a later phase.
                el.Add(new XElement(Rdl + "Source", "External"), new XElement(Rdl + "Value", string.Empty));
                warnings.Add($"Image '{img.Name ?? img.Id}': bytes embutidos → <EmbeddedImages> é uma fase posterior.");
                break;
        }
        el.Add(new XElement(Rdl + "Sizing", img.Sizing switch
        {
            ImageSizing.Stretch => "Fit",
            ImageSizing.Fit => "FitProportional",
            ImageSizing.Native => "Clip",
            _ => "AutoSize",
        }));
        return el;
    }

    // The RDL <Value> for an OmniReport text/expression: a pure expression becomes "=…"; otherwise literal.
    private static string ValueOf(string? expr)
    {
        if (string.IsNullOrEmpty(expr))
        {
            return string.Empty;
        }
        return RdlExpressionReverse.ToRdl(expr);
    }

    // ── Common attributes: Name, bounds, style, visibility, bookmark, action ──────

    private static void WriteTextDirection(ref XElement? style, ReportElement? element)
    {
        if (element is TextElement { Angle: 90 or 270 } text)
        {
            style ??= new XElement(Rdl + "Style");
            style.Add(new XElement(Rdl + "WritingMode", text.Angle == 90 ? "Vertical" : "Rotate270"));
        }
    }

    private static void WriteCommon(XElement item, ReportElement el, List<string> warnings)
    {
        // RDL requires @Name on every report item (XSD minOccurs + ReportItems!Name references). When the model
        // has no name, synthesize a stable unique one from the element Id; RdlImporter strips this synthetic
        // prefix back to null on import, so the round-trip stays clean.
        item.SetAttributeValue("Name", string.IsNullOrEmpty(el.Name) ? SyntheticNamePrefix + el.Id : el.Name);
        var style = StyleElement(el.Style, warnings);
        // Style sub-properties driven by an expression (conditional formatting) — inverse of ReadStyleExpressions.
        WriteStyleExpressions(ref style, el.PropertyExpressions);
        WriteTextDirection(ref style, el);
        if (style is not null)
        {
            item.Add(style);
        }
        // Position (RDL uses Top/Left). Lines and nested items keep their bounds; a Rectangle's children are
        // already relative in the model, matching RDL's relative nesting.
        item.Add(new XElement(Rdl + "Top", Size(el.Bounds.Y)),
                 new XElement(Rdl + "Left", Size(el.Bounds.X)),
                 new XElement(Rdl + "Height", Size(el.Bounds.Height)),
                 new XElement(Rdl + "Width", Size(el.Bounds.Width)));
        if (WriteVisibility(el) is { } visibility)
        {
            item.Add(visibility);
        }
        if (!string.IsNullOrEmpty(el.Bookmark))
        {
            item.Add(new XElement(Rdl + "Bookmark", RdlExpressionReverse.ToRdl(el.Bookmark)));
        }
        if (!string.IsNullOrEmpty(el.DocumentMapLabel))
        {
            item.Add(new XElement(Rdl + "DocumentMapLabel", RdlExpressionReverse.ToRdl(el.DocumentMapLabel)));
        }
        var action = WriteAction(el.Action);
        if (action is not null)
        {
            item.Add(action);
        }
        WriteCustomProperties(item, el);
    }

    // Model fields with no native slot in <Subreport>/<Tablix> are preserved LOSSLESSLY in RDL's own
    // <CustomProperties> (part of the XSD; ignored by Report Builder, so the file still opens in SSRS). Names are
    // 'omni:'-prefixed to avoid clashing with an author's own custom properties. RdlImporter.ReadElementCustomProperties
    // + ApplyCustomProperties are the exact inverse.
    private static void WriteCustomProperties(XElement item, ReportElement el)
    {
        var props = new List<(string Name, string Value)>();
        props.Add(("omni:ElementId", el.Id));
        foreach (var pair in el.Extensions)
        {
            props.Add(("omni:Extension:" + pair.Key, pair.Value));
        }
        if (!el.Visible && !string.IsNullOrEmpty(el.ToggleItemId))
        {
            props.Add(("omni:Visible", "false")); // see WriteVisibility: Hidden is taken by the initial toggle state
        }
        if (el.InitiallyHidden && !string.IsNullOrEmpty(el.ToggleItemId) && el.PropertyExpressions.ContainsKey(nameof(ReportElement.Visible)))
        {
            props.Add(("omni:InitiallyHidden", "true")); // see WriteVisibility: Hidden is taken by the expression
        }
        switch (el)
        {
            case BarcodeElement code when RdlBarcode.Supports(code):
                var key = code.Symbology == BarcodeSymbology.Pdf417 ? RdlBarcode.Pdf417Key :
                    code.Gs1?.Format == Gs1Format.DigitalLink ? RdlBarcode.LinkKey : RdlBarcode.Key;
                props.Add((key, RdlBarcode.Serialize(code)));
                break;
            case SubreportElement sub:
                if (!string.IsNullOrEmpty(sub.DataExpression))
                {
                    props.Add(("omni:DataExpression", sub.DataExpression));
                }
                if (sub.InlineDefinition is not null)
                {
                    props.Add(("omni:InlineDefinition", SerializeInline(sub.InlineDefinition)));
                }
                break;
            case ChartElement chart:
                if (chart.CategoryAxisTitle is { } category) props.Add(("omni:CategoryAxisTitle", category));
                if (chart.ValueAxisTitle is { } valueTitle) props.Add(("omni:ValueAxisTitle", valueTitle));
                break;
            case GaugeElement { Title: { } gaugeTitle }:
                props.Add(("omni:Title", gaugeTitle));
                break;
            case TablixElement tx:
                // Dynamic hierarchies have no structural slot for the alternate flat layout.
                if (tx.RowHeights.Count > 0 && (tx.RowGroups.Count > 0 || tx.ColumnGroups.Count > 0))
                {
                    props.Add(("omni:RowHeights", string.Join(",", tx.RowHeights.Select(h =>
                        h.ToString("R", CultureInfo.InvariantCulture)))));
                }
                if (tx.HasCustomFlatRows && (tx.RowGroups.Count > 0 || tx.ColumnGroups.Count > 0))
                {
                    props.Add(("omni:HeaderRowCount", tx.HeaderRowCount.ToString(CultureInfo.InvariantCulture)));
                    props.Add(("omni:DetailRowCount", tx.DetailRowCount.ToString(CultureInfo.InvariantCulture)));
                }
                if (tx.SubtotalLabel is not null)
                {
                    props.Add(("omni:SubtotalLabel", tx.SubtotalLabel));
                }
                if (tx.GrandTotalLabel is not null)
                {
                    props.Add(("omni:GrandTotalLabel", tx.GrandTotalLabel));
                }
                // Pagination flags (#197 row-level / #209 column tiling) — native-only, preserved losslessly so a
                // round-trip through .rdl keeps them (defaults omitted to keep the file clean).
                if (!tx.RepeatColumnHeaders)
                {
                    props.Add(("omni:RepeatColumnHeaders", "false")); // default true
                }
                if (tx.KeepTogether)
                {
                    props.Add(("omni:KeepTogether", "true")); // default false
                }
                if (tx.MinColumnWidth > Unit.Zero)
                {
                    props.Add(("omni:MinColumnWidth", Formats.FormatUnit(tx.MinColumnWidth))); // default 0
                }
                break;
        }
        if (props.Count == 0)
        {
            return;
        }
        item.Add(new XElement(Rdl + "CustomProperties",
            props.Select(p => new XElement(Rdl + "CustomProperty",
                new XElement(Rdl + "Name", p.Name),
                new XElement(Rdl + "Value", p.Value)))));
    }

    // An inline subreport definition is itself a full ReportDefinition; persist it as a compact repjson blob in the
    // CustomProperty value, round-tripped by the same model serializer (RepJsonSerializer) the importer reads with.
    private static string SerializeInline(ReportDefinition def)
    {
        using var ms = new System.IO.MemoryStream();
        new RepJsonSerializer().Save(def, ms);
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    private static XElement? WriteAction(ElementAction? action)
    {
        if (action is null)
        {
            return null;
        }
        return action.Kind switch
        {
            ActionKind.Hyperlink when !string.IsNullOrEmpty(action.Hyperlink) =>
                new XElement(Rdl + "Action", new XElement(Rdl + "Hyperlink", RdlExpressionReverse.ToRdl(action.Hyperlink))),
            ActionKind.BookmarkLink when !string.IsNullOrEmpty(action.BookmarkId) =>
                new XElement(Rdl + "Action", new XElement(Rdl + "BookmarkLink", RdlExpressionReverse.ToRdl(action.BookmarkId))),
            // Drillthrough (with parameters) is a later phase.
            _ => null,
        };
    }

    // ── Style ─────────────────────────────────────────────────────────────────────

    private static XElement? StyleElement(Style style, List<string> warnings)
    {
        if (style == Style.Default)
        {
            return null;
        }
        var s = new XElement(Rdl + "Style");
        if (style.Font is { } font)
        {
            if (!string.IsNullOrEmpty(font.Family) && font.Family != Font.Default.Family)
            {
                s.Add(new XElement(Rdl + "FontFamily", font.Family));
            }
            s.Add(new XElement(Rdl + "FontSize", font.Size.ToString("0.###", CultureInfo.InvariantCulture) + "pt"));
            if ((font.Style & FontStyle.Bold) != 0)
            {
                s.Add(new XElement(Rdl + "FontWeight", "Bold"));
            }
            if ((font.Style & FontStyle.Italic) != 0)
            {
                s.Add(new XElement(Rdl + "FontStyle", "Italic"));
            }
            if ((font.Style & FontStyle.Underline) != 0)
            {
                s.Add(new XElement(Rdl + "TextDecoration", "Underline"));
            }
            else if ((font.Style & FontStyle.Strikeout) != 0)
            {
                s.Add(new XElement(Rdl + "TextDecoration", "LineThrough"));
            }
        }
        if (style.ForeColor is { } fore)
        {
            s.Add(new XElement(Rdl + "Color", fore.ToHex()));
        }
        if (style.BackgroundColor is { } back)
        {
            s.Add(new XElement(Rdl + "BackgroundColor", back.ToHex()));
        }
        // RDL gradient: BackgroundColor (above) is the start; emit type + end colour only as a complete pair, so a
        // None gradient never carries a dangling end colour on RDL round-trip (the canonical .repx/.repjson keep both
        // independently for full losslessness).
        if (style.BackgroundGradient != BackgroundGradientType.None && style.BackgroundGradientEndColor is { } backEnd)
        {
            var direction = style.BackgroundGradient;
            if (direction is BackgroundGradientType.Angled or BackgroundGradientType.Reflected or BackgroundGradientType.Split)
            {
                var degrees = (style.BackgroundGradientAngle % 360 + 360) % 360;
                var reverse = degrees is >= 158 and < 338;
                direction = (degrees % 180) switch
                {
                    < 23 or >= 158 => BackgroundGradientType.LeftRight,
                    < 68 => BackgroundGradientType.DiagonalLeft,
                    < 113 => BackgroundGradientType.TopBottom,
                    _ => BackgroundGradientType.DiagonalRight
                };
                if (reverse && style.BackgroundColor is { } start)
                {
                    s.SetElementValue(Rdl + "BackgroundColor", backEnd.ToHex());
                    backEnd = start;
                }
                warnings.Add($"RDL_GRADIENT: {style.BackgroundGradient} at {degrees} degrees approximated by {direction}.");
            }
            s.Add(new XElement(Rdl + "BackgroundGradientType", direction.ToString()));
            s.Add(new XElement(Rdl + "BackgroundGradientEndColor", backEnd.ToHex()));
        }
        WriteBorder(s, style.Border);
        WritePadding(s, style.Padding);
        if (style.LocalHorizontalAlignment.HasValue)
        {
            s.Add(new XElement(Rdl + "TextAlign", style.HorizontalAlignment.ToString()));
        }
        if (style.LocalVerticalAlignment.HasValue)
        {
            s.Add(new XElement(Rdl + "VerticalAlign", style.VerticalAlignment.ToString()));
        }
        if (style.LocalWordWrap.HasValue)
        {
            s.Add(new XElement(Rdl + "WrapMode", style.WordWrap ? "WordWrap" : "NoWrap"));
        }
        if (!string.IsNullOrEmpty(style.Format))
        {
            s.Add(new XElement(Rdl + "Format", style.Format));
        }
        if (style.BackgroundImage is { } bg)
        {
            s.Add(new XElement(Rdl + "BackgroundImage",
                new XElement(Rdl + "Source", "External"),
                new XElement(Rdl + "Value", bg.IsExpression ? RdlExpressionReverse.ToRdl(bg.Expression) : bg.Path ?? string.Empty)));
        }
        return s.HasElements ? s : null;
    }

    private static void WriteBorder(XElement style, Border? border)
    {
        if (border is null)
        {
            return;
        }
        // Emit a default <Border> from the top side (the common case is a uniform border). Per-side overrides
        // are a refinement; the importer reads a default <Border> applying to all sides.
        var side = border.Top;
        if (!side.IsVisible)
        {
            return;
        }
        style.Add(new XElement(Rdl + "Border",
            new XElement(Rdl + "Color", side.Color.ToHex()),
            new XElement(Rdl + "Style", BorderStyleName(side.Style)),
            new XElement(Rdl + "Width", Size(side.Thickness))));
    }

    private static string BorderStyleName(BorderLineStyle style) => style switch
    {
        BorderLineStyle.None => "None",
        BorderLineStyle.Dotted => "Dotted",
        BorderLineStyle.Dashed => "Dashed",
        BorderLineStyle.Double => "Double",
        _ => "Solid",
    };

    private static void WritePadding(XElement style, Thickness? padding)
    {
        if (padding is not { } p || (p.Left == Unit.Zero && p.Top == Unit.Zero && p.Right == Unit.Zero && p.Bottom == Unit.Zero))
        {
            return;
        }
        style.Add(new XElement(Rdl + "PaddingLeft", Size(p.Left)),
                  new XElement(Rdl + "PaddingTop", Size(p.Top)),
                  new XElement(Rdl + "PaddingRight", Size(p.Right)),
                  new XElement(Rdl + "PaddingBottom", Size(p.Bottom)));
    }

    // Inverse of ReadStyleExpressions: a PropertyExpression on a known Style path → a <Style> sub-element
    // whose value is the reversed (=…) expression (conditional formatting round-trip).
    private static void WriteStyleExpressions(ref XElement? style, Reporting.Common.EquatableDictionary<string, string> bindings)
    {
        if (bindings.Count == 0)
        {
            return;
        }
        foreach (var (path, rdlProp) in StyleExpressionPaths)
        {
            if (bindings.TryGetValue(path, out var expr) && !string.IsNullOrEmpty(expr))
            {
                style ??= new XElement(Rdl + "Style");
                // Replace any literal value already written for this property with the expression.
                style.Element(Rdl + rdlProp)?.Remove();
                style.Add(new XElement(Rdl + rdlProp, RdlExpressionReverse.ToRdl(expr)));
            }
        }
    }

    private static readonly (string Path, string Rdl)[] StyleExpressionPaths =
    {
        ("Style.ForeColor", "Color"),
        ("Style.BackgroundColor", "BackgroundColor"),
        ("Style.Format", "Format"),
        ("Style.HorizontalAlignment", "TextAlign"),
        ("Style.VerticalAlignment", "VerticalAlign"),
        ("Style.Font.Family", "FontFamily"),
    };

    private static void AddIfPresent(XElement report, ReportDefinition def, string metaKey, string rdlElement)
    {
        if (def.Metadata.TryGetValue(metaKey, out var value) && !string.IsNullOrEmpty(value))
        {
            report.Add(new XElement(Rdl + rdlElement, value));
        }
    }

    /// <summary>An RDL size string (e.g. <c>"210mm"</c>) — RDL's <c>RdlSize</c> accepts mm/cm/in/pt/pc.
    /// Always invariant-formatted so the XML is culture-stable.</summary>
    internal static string Size(Unit u) =>
        u.ToMm().ToString("0.####", CultureInfo.InvariantCulture) + "mm";

    private static string Bool(bool b) => b ? "true" : "false";
}
