using Reporting.Components;
using System.Globalization;
using System.Text.Json.Nodes;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Parameters;
using Reporting.Styling;
using static Reporting.Serialization.Internal.RepJsonArrays;

namespace Reporting.Serialization.Internal;

internal sealed class RepJsonReader(ReportComponentCatalog components)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public ReportDefinition Read(JsonObject root, out SchemaVersion version)
    {
        version = SchemaVersion.Parse((string?)root["schemaVersion"] ?? "1.0");
        if (version > SchemaVersion.Current || root.ContainsKey("format"))
        {
            throw new FormatException("Unsupported REPJSON version or document format.");
        }
        return ReadDefinition(root, version);
    }

    private ReportDefinition ReadDefinition(JsonObject root, SchemaVersion version)
    {
        var name = (string?)root["name"] ?? "Untitled";
        var pageSetup = ReadPageSetup(root["pageSetup"]?.AsObject()) ?? PageSetup.A4Portrait;

        var parameters = ReadArray(root, "parameters", n => ReadParameter(n.AsObject()));
        var dataSources = ReadArray(root, "dataSources", n => ReadDataSource(n.AsObject()));
        var variables = ReadArray(root, "variables", n => ReadVariable(n.AsObject()));
        var groups = ReadArray(root, "groups", n => ReadGroup(n.AsObject()));

        var reportHeader = root["reportHeader"] is JsonObject rh ? ReadReportBand(rh, BandKind.ReportHeader) : null;
        var pageHeader = root["pageHeader"] is JsonObject ph ? ReadReportBand(ph, BandKind.PageHeader) : null;
        var pageFooter = root["pageFooter"] is JsonObject pf ? ReadReportBand(pf, BandKind.PageFooter) : null;
        var reportFooter = root["reportFooter"] is JsonObject rf ? ReadReportBand(rf, BandKind.ReportFooter) : null;

        var detail = root["detail"] is JsonObject d ? ReadDetailBand(d) : DetailBand.Empty;
        var metadata = new Dictionary<string, string>();
        if (root["metadata"] is JsonObject meta)
        {
            foreach (var kv in meta)
            {
                metadata[kv.Key] = (string?)kv.Value ?? string.Empty;
            }
        }

        var namedStyles = new Dictionary<string, Style>();
        if (root["namedStyles"] is JsonObject ns)
        {
            foreach (var kv in ns)
            {
                namedStyles[kv.Key] = ReadStyle(kv.Value?.AsObject());
            }
        }

        return new ReportDefinition(name, pageSetup, detail)
        {
            SchemaVersion = version.ToString(),
            Parameters = new EquatableArray<ReportParameter>(parameters),
            DataSources = new EquatableArray<DataSourceDefinition>(dataSources),
            Variables = new EquatableArray<ReportVariable>(variables),
            ReportHeader = reportHeader,
            PageHeader = pageHeader,
            Groups = new EquatableArray<GroupBand>(groups),
            PageFooter = pageFooter,
            ReportFooter = reportFooter,
            Scripts = new EquatableArray<ReportScript>(ReadArray(root, "scripts", n =>
                new ReportScript((string?)n["name"] ?? throw new FormatException("Missing script module name."),
                    (string?)n["language"] ?? throw new FormatException("Missing script module language."),
                    (string?)n["source"] ?? string.Empty, (int?)n["version"] ?? 1))),
            Extensions = ExtensionPayload.Read(root),
            Analysis = root["analysis"] is { } projection ? AnalysisJson.Read(projection) : null,
            Metadata = new EquatableDictionary<string, string>(metadata),
            NamedStyles = new EquatableDictionary<string, Style>(namedStyles),
            Watermarks = WatermarkPolicyCodec.ReadJson(root["watermarks"]),
        };
    }

    private static PageSetup? ReadPageSetup(JsonObject? o)
    {
        if (o is null)
        {
            return null;
        }
        var paperObj = o["paper"]?.AsObject()
            ?? throw new FormatException("PageSetup missing 'paper'.");
        var paper = new PaperSize(
            (string?)paperObj["name"] ?? "A4",
            Formats.ParseUnit((string?)paperObj["width"]),
            Formats.ParseUnit((string?)paperObj["height"]));
        var orientation = Enum.Parse<Orientation>((string?)o["orientation"] ?? nameof(Orientation.Portrait));
        var margins = Formats.ParseThickness((string?)o["margins"]);
        var columns = (int?)o["columns"] ?? 1;
        var columnSpacing = Formats.ParseUnit((string?)o["columnSpacing"]);
        var setup = new PageSetup(paper, orientation, margins, columns, columnSpacing)
        {
            Labels = o["labels"] is JsonObject labels
                ? new LabelLayout(Formats.ParseUnit((string?)labels["height"]), Formats.ParseUnit((string?)labels["rowSpacing"])) : null,
            Form = o["form"] is { } form
                ? System.Text.Json.JsonSerializer.Deserialize(form, WatermarkJsonContext.Default.PageForm) : null,
            Watermark = o["watermark"] is { } mark
                ? System.Text.Json.JsonSerializer.Deserialize(mark, WatermarkJsonContext.Default.PageWatermark) : null
        };
        setup.Form?.Validate(setup);
        return setup;
    }

    private static ReportParameter ReadParameter(JsonObject o)
    {
        var name = (string?)o["name"] ?? throw new FormatException("Parameter missing 'name'.");
        var type = Formats.ParseType((string?)o["type"]);
        var prompt = (string?)o["prompt"];
        var required = (bool?)o["required"] ?? true;
        var allowMultiple = (bool?)o["allowMultiple"] ?? false;
        object? defaultValue = allowMultiple && o["defaultValues"] is JsonArray defaults
            ? Formats.ParseDefaults(defaults.Select(item => (string?)item ?? string.Empty), type)
            : (string?)o["defaultValue"] is { } dv
            ? Convert.ChangeType(dv, type, Inv)
            : null;
        ParameterAvailableValues? available = null;
        if (o["availableValues"] is JsonObject avo)
        {
            var values = avo["values"] is JsonArray va
                ? va.Where(n => n is JsonObject).Select(n => new ParameterValue(
                    (string?)n!["value"] ?? string.Empty, (string?)n["label"])).ToArray()
                : Array.Empty<ParameterValue>();
            available = new ParameterAvailableValues
            {
                Values = new EquatableArray<ParameterValue>(values),
                DataSet = (string?)avo["dataSet"],
                ValueField = (string?)avo["valueField"],
                LabelField = (string?)avo["labelField"],
                FilterField = (string?)avo["filterField"],
                DependsOn = (string?)avo["dependsOn"],
            };
        }
        return new ReportParameter(name, type, prompt, defaultValue, allowMultiple, required, available,
            Nullable: (bool?)o["nullable"] ?? false,
            AllowBlank: (bool?)o["allowBlank"] ?? false,
            Hidden: (bool?)o["hidden"] ?? false)
        {
            PromptKey = (string?)o["promptKey"],
            Description = (string?)o["description"],
            ValidationMessage = (string?)o["validationMessage"],
            DefaultValueExpression = (string?)o["defaultValueExpression"],
        };
    }

    private static ReportVariable ReadVariable(JsonObject o)
        => new((string?)o["name"] ?? "",
               (string?)o["expression"] ?? "",
               Enum.Parse<VariableScope>((string?)o["scope"] ?? nameof(VariableScope.Row)));

    // ── Shared sort / calculated-field helpers (mirror RepJsonWriter) ────────────

    private static EquatableArray<SortDescriptor> ReadSorts(JsonObject o)
        => new(ReadArray(o, "sortExpressions", n =>
        {
            var so = n.AsObject();
            return new SortDescriptor(
                (string?)so["expression"] ?? "",
                Enum.Parse<SortDirection>((string?)so["direction"] ?? nameof(SortDirection.Ascending)));
        }));

    private static CalculatedField ReadCalculatedField(JsonObject o)
        => new((string?)o["name"] ?? "",
               (string?)o["expression"] ?? "",
               (string?)o["type"] is { } t ? Formats.ParseType(t) : null);

    private static DataSourceDefinition ReadDataSource(JsonObject o)
    {
        var fields = ReadArray(o, "fields", n =>
        {
            var fo = n.AsObject();
            return new DataField(
                (string?)fo["name"] ?? "",
                (string?)fo["type"] is { } t ? Formats.ParseType(t) : null,
                (string?)fo["displayName"]);
        });
        var relations = ReadArray(o, "relations", n =>
        {
            var ro = n.AsObject();
            return new DataRelation(
                (string?)ro["name"] ?? "",
                (string?)ro["parentSource"] ?? "",
                (string?)ro["parentField"] ?? "",
                (string?)ro["childSource"] ?? "",
                (string?)ro["childField"] ?? "");
        });
        var parameters = new Dictionary<string, string>();
        if (o["parameters"] is JsonObject po)
        {
            foreach (var kv in po)
            {
                parameters[kv.Key] = (string?)kv.Value ?? string.Empty;
            }
        }
        return new DataSourceDefinition(
            (string?)o["name"] ?? "",
            (string?)o["dataMember"],
            new EquatableArray<DataField>(fields),
            new EquatableArray<DataRelation>(relations),
            new EquatableDictionary<string, string>(parameters),
            CalculatedFields: new EquatableArray<CalculatedField>(
                ReadArray(o, "calculatedFields", n => ReadCalculatedField(n.AsObject()))),
            FilterExpression: (string?)o["filterExpression"],
            SortExpressions: ReadSorts(o));
    }

    // ── Bands ───────────────────────────────────────────────────────────────────

    private ReportBand ReadReportBand(JsonObject o, BandKind kind)
        => new(kind,
               Formats.ParseUnit((string?)o["height"]),
               ReadElements(o["elements"]),
               Visible: (bool?)o["visible"] ?? true,
               PropertyExpressions: ReadPropertyExpressions(o),
               BackgroundColor: (string?)o["backgroundColor"] is { } background ? Formats.ParseColor(background) : null,
               ConditionalFormats: ReadRules(o),
               PrintOnFirstPage: (bool?)o["printOnFirstPage"] ?? true,
               PrintOnLastPage: (bool?)o["printOnLastPage"] ?? true,
               PageBreak: Enum.Parse<PageBreak>((string?)o["pageBreak"] ?? nameof(PageBreak.None)));

    private DetailBand ReadDetailBand(JsonObject o)
        => new(Formats.ParseUnit((string?)o["height"]),
               ReadElements(o["elements"]),
               Visible: (bool?)o["visible"] ?? true,
               PropertyExpressions: ReadPropertyExpressions(o),
               BackgroundColor: (string?)o["backgroundColor"] is { } background ? Formats.ParseColor(background) : null,
               ConditionalFormats: ReadRules(o),
               CanGrow: (bool?)o["canGrow"] ?? false,
               CanShrink: (bool?)o["canShrink"] ?? false,
               SubDetails: new EquatableArray<SubDetailBand>(
                   ReadArray(o, "subDetails", n => ReadSubDetail(n.AsObject()))),
               NoRowsMessage: (string?)o["noRowsMessage"],
               FilterExpression: (string?)o["filterExpression"],
               SortExpressions: ReadSorts(o),
               PageBreak: Enum.Parse<PageBreak>((string?)o["pageBreak"] ?? nameof(PageBreak.None)),
               DataSetName: (string?)o["dataSetName"]);

    private SubDetailBand ReadSubDetail(JsonObject o)
        => new(Name: (string?)o["name"] ?? "",
               DataMember: (string?)o["dataMember"] ?? "",
               Height: Formats.ParseUnit((string?)o["height"]),
               Elements: ReadElements(o["elements"]),
               Header: o["header"] is JsonObject h ? ReadReportBand(h, BandKind.GroupHeader) : null,
               Footer: o["footer"] is JsonObject f ? ReadReportBand(f, BandKind.GroupFooter) : null,
               Visible: (bool?)o["visible"] ?? true,
               PropertyExpressions: ReadPropertyExpressions(o),
               BackgroundColor: (string?)o["backgroundColor"] is { } background ? Formats.ParseColor(background) : null,
               ConditionalFormats: ReadRules(o),
               PrintIfEmpty: (bool?)o["printIfEmpty"] ?? false,
               NoRowsMessage: (string?)o["noRowsMessage"],
               FilterExpression: (string?)o["filterExpression"],
               SortExpressions: ReadSorts(o));

    private GroupBand ReadGroup(JsonObject o)
        => new((string?)o["name"] ?? "",
               (string?)o["groupExpression"] ?? "",
               o["header"] is JsonObject h ? ReadReportBand(h, BandKind.GroupHeader) : null,
               o["footer"] is JsonObject f ? ReadReportBand(f, BandKind.GroupFooter) : null,
               KeepTogether: (bool?)o["keepTogether"] ?? false,
               NewPageBefore: (bool?)o["newPageBefore"] ?? false,
               NewPageAfter: (bool?)o["newPageAfter"] ?? false,
               RepeatHeaderOnNewPage: (bool?)o["repeatHeaderOnNewPage"] ?? false,
               Visible: (bool?)o["visible"] ?? true,
               PropertyExpressions: ReadPropertyExpressions(o),
               PageBreak: Enum.Parse<PageBreak>((string?)o["pageBreak"] ?? nameof(PageBreak.None)),
               FilterExpression: (string?)o["filterExpression"],
               SortExpressions: ReadSorts(o),
               Variables: new EquatableArray<ReportVariable>(
                   ReadArray(o, "variables", n => ReadVariable(n.AsObject()))));

    private EquatableArray<ReportElement> ReadElements(JsonNode? node)
    {
        if (node is not JsonArray arr)
        {
            return EquatableArray<ReportElement>.Empty;
        }
        var list = new List<ReportElement>(arr.Count);
        foreach (var item in arr)
        {
            if (item is JsonObject obj)
            {
                list.Add(ReadElement(obj));
            }
        }
        return new EquatableArray<ReportElement>(list);
    }

    // ── Elements ────────────────────────────────────────────────────────────────

    private ReportElement ReadElement(JsonObject o)
    {
        var kind = (string?)o["kind"] ?? throw new FormatException("Element missing 'kind'.");
        var id = (string?)o["id"] ?? Guid.NewGuid().ToString("n");
        var name = (string?)o["name"];
        var bounds = Formats.ParseRectangle((string?)o["bounds"]);
        var visible = (bool?)o["visible"] ?? true;
        var style = ReadStyle(o["style"]?.AsObject());
        var conditionalFormats = ReadRules(o);

        // RDL-style extensions on the abstract base — optional; round-trip losslessly when absent.
        var bookmark = (string?)o["bookmark"];
        var documentMapLabel = (string?)o["documentMapLabel"];
        var toggleItemId = (string?)o["toggleItemId"];
        var initiallyHidden = (bool?)o["initiallyHidden"] ?? false;
        var action = o["action"] is JsonObject actObj ? ReadAction(actObj) : null;

        ReportElement element = kind switch
        {
            "Label" => new LabelElement { Angle = (double?)o["angle"] ?? 0, Text = (string?)o["text"] ?? "", Bounds = bounds },
            "TextBox" => new TextBoxElement
            {
                Angle = (double?)o["angle"] ?? 0,
                Expression = (string?)o["expression"] ?? "",
                Bounds = bounds,
                CanGrow = (bool?)o["canGrow"] ?? false,
                CanShrink = (bool?)o["canShrink"] ?? false,
                TextRuns = ReadTextRuns(o),
                CanBreak = (bool?)o["canBreak"] ?? false,
                Paragraphs = new EquatableArray<TextParagraph>(ReadArray(o, "paragraphs", node =>
                {
                    var p = node.AsObject();
                    return new TextParagraph(ReadTextRuns(p),
                    Enum.TryParse<HorizontalAlignment>((string?)p["alignment"], out var alignment) ? alignment : null,
                    new Unit((int?)p["firstLineIndent"] ?? 0),
                    new Unit((int?)p["spaceBefore"] ?? 0),
                    new Unit((int?)p["spaceAfter"] ?? 0),
                    new Unit((int?)p["lineSpacing"] ?? 0),
                    (string?)p["listMarker"]);
                })),
            },
            "Line" => ReadLine(o, bounds),
            "Rectangle" => new RectangleElement
            {
                Angle = (double?)o["angle"] ?? 0,
                Bounds = bounds,
                FillColor = (string?)o["fillColor"] is { } fc ? Formats.ParseColor(fc) : null,
                CornerRadius = Formats.ParseUnit((string?)o["cornerRadius"]),
                // Nested container children (relative bounds) — recurse via the shared element reader.
                Children = ReadElements(o["children"]),
            },
            "Ellipse" => new EllipseElement
            {
                Bounds = bounds,
                FillColor = (string?)o["fillColor"] is { } fc2 ? Formats.ParseColor(fc2) : null,
            },
            "Image" => ReadImage(o, bounds),
            "Barcode" => new BarcodeElement
            {
                Angle = (double?)o["angle"] ?? 0,
                Bounds = bounds,
                Symbology = Enum.Parse<BarcodeSymbology>((string?)o["symbology"] ?? nameof(BarcodeSymbology.Code128)),
                Expression = (string?)o["expression"] ?? "",
                ShowText = (bool?)o["showText"] ?? !((string?)o["symbology"] == nameof(BarcodeSymbology.Pdf417)),
                Gs1 = Gs1Codec.Read(o["gs1"]?.ToJsonString()),
                QrEcc = Enum.Parse<QrEccLevel>((string?)o["qrEcc"] ?? nameof(QrEccLevel.Medium)),
                MatrixShape = Enum.Parse<BarcodeMatrixShape>((string?)o["matrixShape"] ?? nameof(BarcodeMatrixShape.Auto)),
                MatrixColumns = (int?)o["matrixColumns"] ?? 0,
                Pdf417Rows = (int?)o["pdf417Rows"] ?? 0,
                Pdf417Columns = (int?)o["pdf417Columns"] ?? 0,
                Pdf417RowHeight = (int?)o["pdf417RowHeight"] ?? 3,
                Pdf417ErrorCorrection = (int?)o["pdf417ErrorCorrection"] ?? -1,
                Pdf417Compaction = Enum.Parse<BarcodeCompaction>((string?)o["pdf417Compaction"] ?? nameof(BarcodeCompaction.Auto)),
                InputMode = Enum.Parse<BarcodeInputMode>((string?)o["inputMode"] ?? nameof(BarcodeInputMode.Text)),
                MatrixRows = (int?)o["matrixRows"] ?? 0,
                QuietZoneModules = (int?)o["quietZoneModules"] ?? (((string?)o["symbology"] == nameof(BarcodeSymbology.Pdf417)) ? 2 : 1),
                TextEncoding = Enum.Parse<BarcodeTextEncoding>((string?)o["textEncoding"] ?? nameof(BarcodeTextEncoding.Utf8)),
            },
            "Chart" => ReadChart(o, bounds),
            "Subreport" => ReadSubreport(o, bounds),
            "Table" => ReadTable(o, bounds),
            // ── RDL F2 advanced elements ─────────────────────────────────────────
            "Tablix" => RepJsonTablixReader.Read(o, bounds, ReadElement),
            "Map" => new MapElement
            {
                Bounds = bounds,
                Basemap = (string?)o["basemap"],
                DataSetName = (string?)o["dataSetName"],
                LatitudeExpression = (string?)o["latitude"],
                LongitudeExpression = (string?)o["longitude"],
                ShapeSet = (string?)o["shapeSet"],
                ShapesGeoJson = (string?)o["shapesGeoJson"],
                ShowGraticule = (bool?)o["showGraticule"] ?? false,
                ShapeFill = (string?)o["shapeFill"] ?? "#E8EDE4",
                ShapeStroke = (string?)o["shapeStroke"] ?? "#9CA3AF",
            },
            "Gauge" => ReadGauge(o, bounds),
            "DataBar" => new DataBarElement
            {
                Bounds = bounds,
                ValueExpression = (string?)o["value"] ?? "0",
                MinimumExpression = (string?)o["minimum"] ?? "0",
                MaximumExpression = (string?)o["maximum"] ?? "100",
                FillColor = (string?)o["fillColor"] ?? "#C2410C",
            },
            "Sparkline" => new SparklineElement
            {
                Bounds = bounds,
                Kind = Enum.Parse<SparklineKind>((string?)o["sparklineKind"] ?? nameof(SparklineKind.Line)),
                ValueExpression = (string?)o["value"] ?? "Fields.Value",
                DataSetName = (string?)o["dataSetName"],
                CategoryExpression = (string?)o["category"],
            },
            "Indicator" => ReadIndicator(o, bounds),
            // Convention-based fallback: a kind with no explicit arm resolves to a registered all-scalar type.
            _ => ElementSerializationRegistry.ReadJson(ElementSerializationRegistry.ResolveType(kind, components), bounds, o),
        };

        return element with
        {
            Id = id,
            Name = name,
            Visible = visible,
            Style = style,
            ConditionalFormats = conditionalFormats,
            Extensions = ExtensionPayload.Read(o),
            PropertyExpressions = ReadPropertyExpressions(o),
            Bookmark = bookmark,
            DocumentMapLabel = documentMapLabel,
            ToggleItemId = toggleItemId,
            InitiallyHidden = initiallyHidden,
            Action = action,
        };
    }

    private static ElementAction? ReadAction(JsonObject o)
    {
        var parameters = ReadArray(o, "parameters", n =>
        {
            var po = n.AsObject();
            return new DrillthroughParameter(
                (string?)po["name"] ?? "",
                (string?)po["value"] ?? "",
                (bool?)po["omit"] ?? false);
        });
        return new ElementAction(
            Enum.Parse<ActionKind>((string?)o["kind"] ?? nameof(ActionKind.Hyperlink)),
            (string?)o["hyperlink"],
            (string?)o["bookmarkId"],
            (string?)o["drillthroughReportName"],
            new EquatableArray<DrillthroughParameter>(parameters));
    }

    private static EquatableArray<TextRun> ReadTextRuns(JsonObject o)
    {
        var runs = ReadArray(o, "textRuns", n =>
        {
            var ro = n.AsObject();
            var style = ro["style"] is JsonObject so ? ReadStyle(so) : (Style?)null;
            var act = ro["action"] is JsonObject ao ? ReadAction(ao) : null;
            return new TextRun((string?)ro["value"] ?? "", style, act)
            {
                Bookmark = (string?)ro["bookmark"],
                PropertyExpressions = ReadPropertyExpressions(ro),
                Kind = Enum.TryParse<TextRunKind>((string?)ro["kind"], out var kind) ? kind : default,
                AddStyle = Enum.TryParse<FontStyle>((string?)ro["addStyle"], out var addStyle) ? addStyle : default,
                RemoveStyle = Enum.TryParse<FontStyle>((string?)ro["removeStyle"], out var removeStyle) ? removeStyle : default,
            };
        });
        return new EquatableArray<TextRun>(runs);
    }

    private static LineElement ReadLine(JsonObject o, Rectangle bounds)
    {
        var direction = Enum.Parse<LineDirection>((string?)o["direction"] ?? LineElement.DefaultDirection.ToString());
        var penObj = o["pen"]?.AsObject();
        BorderSide pen = penObj is null
            ? new BorderSide(BorderLineStyle.Solid, Unit.FromPoint(0.5), Color.Black)
            : new BorderSide(
                Enum.Parse<BorderLineStyle>((string?)penObj["style"] ?? nameof(BorderLineStyle.Solid)),
                Formats.ParseUnit((string?)penObj["thickness"]),
                Formats.ParseColor((string?)penObj["color"]));
        return new LineElement { Bounds = bounds, Direction = direction, Pen = pen };
    }

    private static ImageElement ReadImage(JsonObject o, Rectangle bounds)
    {
        var inline = (string?)o["inlineData"];
        return new ImageElement
        {
            Angle = (double?)o["angle"] ?? 0,
            Bounds = bounds,
            Source = Enum.Parse<ImageSourceKind>((string?)o["source"] ?? nameof(ImageSourceKind.Path)),
            Sizing = Enum.Parse<ImageSizing>((string?)o["sizing"] ?? nameof(ImageSizing.Fit)),
            Path = (string?)o["path"],
            Expression = (string?)o["expression"],
            InlineData = string.IsNullOrEmpty(inline)
                ? EquatableArray<byte>.Empty
                : new EquatableArray<byte>(Convert.FromBase64String(inline)),
        };
    }

    private static ChartElement ReadChart(JsonObject o, Rectangle bounds)
    {
        var series = ReadArray(o, "series", n =>
        {
            var so = n.AsObject();
            return new ChartSeries(
                (string?)so["name"] ?? "",
                (string?)so["categoryExpression"] ?? "",
                (string?)so["valueExpression"] ?? "",
                (string?)so["color"] is { } c ? Formats.ParseColor(c) : null,
                (string?)so["sizeExpression"],
                (string?)so["highExpression"],
                (string?)so["lowExpression"]);
        });
        return new ChartElement
        {
            Bounds = bounds,
            Kind = Enum.Parse<ChartKind>((string?)o["chartKind"] ?? nameof(ChartKind.Bar)),
            Title = (string?)o["title"],
            CategoryAxisTitle = (string?)o["categoryAxisTitle"],
            ValueAxisTitle = (string?)o["valueAxisTitle"],
            ShowLegend = (bool?)o["showLegend"] ?? true,
            Series = new EquatableArray<ChartSeries>(series),
        };
    }

    private SubreportElement ReadSubreport(JsonObject o, Rectangle bounds)
    {
        ReportDefinition? inline = null;
        if (o["inlineDefinition"] is JsonObject inner)
        {
            inline = ReadDefinition(inner, SchemaVersion.Parse((string?)inner["schemaVersion"] ?? "1.0"));
        }
        var bindings = new Dictionary<string, string>();
        if (o["parameterBindings"] is JsonObject pb)
        {
            foreach (var kv in pb)
            {
                bindings[kv.Key] = (string?)kv.Value ?? string.Empty;
            }
        }
        return new SubreportElement
        {
            Bounds = bounds,
            ReportId = (string?)o["reportId"],
            InlineDefinition = inline,
            ParameterBindings = new EquatableDictionary<string, string>(bindings),
            DataExpression = (string?)o["dataExpression"],
        };
    }

    private static TableElement ReadTable(JsonObject o, Rectangle bounds)
    {
        var columns = ReadArray(o, "columns", n =>
        {
            var co = n.AsObject();
            return new TableColumn(
                (string?)co["name"] ?? "",
                Formats.ParseUnit((string?)co["width"]),
                (string?)co["headerText"],
                (string?)co["detailExpression"],
                (string?)co["footerExpression"]);
        });
        return new TableElement
        {
            Bounds = bounds,
            HeaderHeight = Formats.ParseUnit((string?)o["headerHeight"]),
            DetailHeight = Formats.ParseUnit((string?)o["detailHeight"]),
            FooterHeight = Formats.ParseUnit((string?)o["footerHeight"]),
            DataExpression = (string?)o["dataExpression"],
            Columns = new EquatableArray<TableColumn>(columns),
        };
    }

    // ── RDL F2 advanced elements ──────────────────────────────────────────────────

    private static GaugeElement ReadGauge(JsonObject o, Rectangle bounds)
    {
        var ranges = ReadArray(o, "ranges", n =>
        {
            var ro = n.AsObject();
            return new GaugeRange(
                (string?)ro["start"] ?? "0",
                (string?)ro["end"] ?? "100",
                (string?)ro["color"] ?? "#000000");
        });
        return new GaugeElement
        {
            Title = (string?)o["title"],
            Bounds = bounds,
            Kind = Enum.Parse<GaugeKind>((string?)o["gaugeKind"] ?? nameof(GaugeKind.Radial)),
            MinimumExpression = (string?)o["minimum"] ?? "0",
            MaximumExpression = (string?)o["maximum"] ?? "100",
            ValueExpression = (string?)o["value"] ?? "0",
            Ranges = new EquatableArray<GaugeRange>(ranges),
        };
    }

    private static IndicatorElement ReadIndicator(JsonObject o, Rectangle bounds)
    {
        var states = ReadArray(o, "states", n =>
        {
            var so = n.AsObject();
            return new IndicatorState(
                (string?)so["start"] ?? "0",
                (string?)so["end"] ?? "100",
                (string?)so["icon"] ?? "circle");
        });
        return new IndicatorElement
        {
            Title = (string?)o["title"],
            Bounds = bounds,
            Kind = Enum.Parse<IndicatorKind>((string?)o["indicatorKind"] ?? nameof(IndicatorKind.DirectionalArrow)),
            ValueExpression = (string?)o["value"] ?? "0",
            States = new EquatableArray<IndicatorState>(states),
        };
    }

    // ── Styling ─────────────────────────────────────────────────────────────────

    internal static ConditionalFormat ReadConditionalFormat(JsonNode node)
    {
        var rule = node.AsObject();
        return new ConditionalFormat((string?)rule["condition"] ?? "true", ReadStyle(rule["style"]?.AsObject()),
            (bool?)rule["enabled"] ?? true, (bool?)rule["stopIfTrue"] ?? false);
    }

    internal static Style ReadStyle(JsonObject? o)
    {
        if (o is null)
        {
            return Style.Default;
        }
        var font = o["font"] is JsonObject fo
            ? new Font((string?)fo["family"] ?? "Arial",
                       (double?)fo["size"] ?? 10,
                       Enum.Parse<FontStyle>((string?)fo["style"] ?? nameof(FontStyle.Regular)))
            : null;
        var border = o["border"] is JsonObject bo ? ReadBorder(bo) : null;
        var padding = (string?)o["padding"] is { } p && !string.IsNullOrEmpty(p)
            ? Formats.ParseThickness(p)
            : (Thickness?)null;
        var backgroundImage = o["backgroundImage"] is JsonObject bgo
            ? new BackgroundImage((string?)bgo["path"], (string?)bgo["expression"])
            : null;
        return new Style(
            font,
            (string?)o["foreColor"] is { } fc ? Formats.ParseColor(fc) : null,
            (string?)o["backgroundColor"] is { } bc ? Formats.ParseColor(bc) : null,
            border,
            padding,
            (string?)o["horizontalAlignment"] is { } h ? Enum.Parse<HorizontalAlignment>(h) : null,
            (string?)o["verticalAlignment"] is { } v ? Enum.Parse<VerticalAlignment>(v) : null,
            (bool?)o["wordWrap"],
            (string?)o["format"],
            backgroundImage,
            (string?)o["backgroundGradientEndColor"] is { } bce ? Formats.ParseColor(bce) : null,
            Enum.TryParse<BackgroundGradientType>((string?)o["backgroundGradient"], out var bg) ? bg : BackgroundGradientType.None,
            (string?)o["basedOn"],
            (int?)o["backgroundGradientAngle"] ?? 0)
        {
            FontParts = Enum.Parse<FontParts>((string?)o["fontParts"] ?? nameof(FontParts.All)),
            BorderEdges = Enum.Parse<BorderEdges>((string?)o["borderEdges"] ?? nameof(BorderEdges.All)),
            Reset = Enum.Parse<StyleReset>((string?)o["reset"] ?? nameof(StyleReset.None))
        };
    }

    private static Border ReadBorder(JsonObject o)
    {
        BorderSide Side(string key) => o[key] is JsonObject so
            ? new BorderSide(
                Enum.Parse<BorderLineStyle>((string?)so["style"] ?? nameof(BorderLineStyle.None)),
                Formats.ParseUnit((string?)so["thickness"]),
                Formats.ParseColor((string?)so["color"]))
            : BorderSide.None;
        return new Border(Side("left"), Side("top"), Side("right"), Side("bottom"));
    }

    private static EquatableDictionary<string, string> ReadPropertyExpressions(JsonObject o)
    {
        var propertyExpressions = new Dictionary<string, string>();
        if (o["propertyExpressions"] is JsonObject peObj)
        {
            foreach (var kv in peObj)
            {
                propertyExpressions[kv.Key] = (string?)kv.Value ?? string.Empty;
            }
        }
        return new(propertyExpressions);
    }
    private static EquatableArray<ConditionalFormat> ReadRules(JsonObject o) =>
        new(ReadArray(o, "conditionalFormats", ReadConditionalFormat));
}
