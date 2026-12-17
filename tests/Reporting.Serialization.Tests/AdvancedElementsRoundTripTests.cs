using FluentAssertions;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

/// <summary>
/// Round-trip coverage for the RDL F1.8 (TextRun) and F2-scaffold (Tablix / Code /
/// Map / Gauge / DataBar / Sparkline / Indicator) elements. The renderer doesn't
/// draw these yet, but the wire format MUST be lossless — a .repx authored against
/// SSRS or via the Designer with these elements must reload identically. Without
/// these tests a future "we never use Map" assumption could silently break the
/// round-trip; with them the contract is mechanically enforced.
/// </summary>
public class AdvancedElementsRoundTripTests
{
    private static readonly RepxSerializer Repx = new();
    private static readonly RepJsonSerializer RepJson = new();

    [Fact]
    public void Style_background_image_round_trips_path_and_expression()
    {
        var pathBg = new LabelElement
        {
            Text = "fundo-path",
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(40), Unit.FromMm(20)),
            Style = new Style(BackgroundImage: new BackgroundImage(Path: "logo.png")),
        };
        var exprBg = new LabelElement
        {
            Text = "fundo-expr",
            Bounds = new Rectangle(Unit.Zero, Unit.FromMm(20), Unit.FromMm(40), Unit.FromMm(20)),
            Style = new Style(BackgroundImage: new BackgroundImage(Expression: "Fields.Logo")),
        };
        AssertRoundTrip(Wrap(pathBg));
        AssertRoundTrip(Wrap(exprBg));
    }

    [Fact]
    public void Serialize_FormattedParagraphs_PreservesLayoutAndOverrides()
    {
        var box = new TextBoxElement
        {
            Expression = "",
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(60), Unit.FromMm(6)),
            CanBreak = true,
            CanGrow = true,
            Paragraphs = new([
                new TextParagraph(new([
                    new TextRun("{Amount}") { Kind = TextRunKind.Literal, RemoveStyle = FontStyle.Bold },
                    new TextRun("Fields.Total", new Style(Format: "C"))
                    {
                        Kind = TextRunKind.Expression,
                        AddStyle = FontStyle.Bold | FontStyle.Italic
                    }
                ]), HorizontalAlignment.Right, new Unit(10), new Unit(20), new Unit(30), new Unit(40), "1."),
                new TextParagraph(new([new TextRun("Approved")]))
            ])
        };
        AssertRoundTrip(Wrap(box));
    }

    [Fact]
    public void TextRun_with_style_and_action_round_trips()
    {
        var tb = new TextBoxElement
        {
            Expression = "{Fields.Total:C}",
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(60), Unit.FromMm(6)),
            TextRuns = EquatableArray.Create(
                new TextRun("Total: ",
                    Style: new Style(Font: new Font("Arial", 10, FontStyle.Bold))),
                new TextRun("{Fields.Total:C}",
                    Style: new Style(ForeColor: Color.FromHex("#C2410C"))),
                new TextRun(" (detalhes)",
                    Action: ElementAction.ToUrl("https://detalhes.example.com/{Fields.Id}"))),
        };
        AssertRoundTrip(Wrap(tb));
    }

    [Fact]
    public void Rectangle_container_children_round_trip()
    {
        // A Rectangle-as-container with nested children (relative bounds), including a doubly-nested
        // rectangle, must survive .repx and .repjson losslessly — children are serialized via the same
        // recursive element (de)serializer as TablixCell.Content.
        var rect = new RectangleElement
        {
            Bounds = new Rectangle(Unit.FromMm(10), Unit.FromMm(10), Unit.FromMm(80), Unit.FromMm(40)),
            FillColor = Color.FromHex("#EEF2FF"),
            Children = EquatableArray.Create<ReportElement>(
                new LabelElement
                {
                    Text = "Resumo",
                    Bounds = new Rectangle(Unit.FromMm(2), Unit.FromMm(2), Unit.FromMm(30), Unit.FromMm(6)),
                },
                new TextBoxElement
                {
                    Expression = "{Fields.Total:C}",
                    Bounds = new Rectangle(Unit.FromMm(2), Unit.FromMm(10), Unit.FromMm(40), Unit.FromMm(6)),
                },
                new RectangleElement
                {
                    Bounds = new Rectangle(Unit.FromMm(2), Unit.FromMm(18), Unit.FromMm(40), Unit.FromMm(18)),
                    Children = EquatableArray.Create<ReportElement>(
                        new LabelElement
                        {
                            Text = "interno",
                            Bounds = new Rectangle(Unit.FromMm(1), Unit.FromMm(1), Unit.FromMm(20), Unit.FromMm(5)),
                        }),
                }),
        };
        AssertRoundTrip(Wrap(rect));
    }

    [Fact]
    public void TextBox_autosize_flags_round_trip()
    {
        // Regression: the .repx writer dropped CanGrow/CanShrink (the reader already read them), so
        // a growable TextBox authored in the designer lost its autosize on save.
        var tb = new TextBoxElement
        {
            Expression = "Fields.Nome",
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(60), Unit.FromMm(6)),
            CanGrow = true,
            CanShrink = true,
        };
        AssertRoundTrip(Wrap(tb));
    }

    [Fact]
    public void Property_expression_bindings_round_trip()
    {
        var tb = new TextBoxElement
        {
            Expression = "Fields.Nome",
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(60), Unit.FromMm(8)),
            PropertyExpressions = new EquatableDictionary<string, string>(new Dictionary<string, string>
            {
                ["Style.ForeColor"] = "Fields.Total > 1000 ? '#C00' : '#000'",
                ["Style.Font.Size"] = "Fields.Tamanho",
                ["Visible"] = "Fields.Mostrar",
            }),
        };
        AssertRoundTrip(Wrap(tb));
    }

    [Fact]
    public void Tablix_with_groups_and_cells_round_trips()
    {
        var tablix = new TablixElement
        {
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(150), Unit.FromMm(80)),
            DataSetName = "Vendas",
            RowGroups = EquatableArray.Create(
                new TablixGroup("Ano", "Fields.Ano"),
                new TablixGroup("Mes", "Fields.Mes", "Fields.MesNumero", SortDescending: false)),
            ColumnGroups = EquatableArray.Create(
                new TablixGroup("Categoria", "Fields.Categoria")),
            ColumnWidths = EquatableArray.Create(1.0, 2.5, 1.25),
            RowSubtotals = true,
            ColumnSubtotals = true,
            SubtotalLabel = "Soma {0}",
            GrandTotalLabel = "Geral",
            NoRowsMessage = "Sem dados para o período.",
            Cells = EquatableArray.Create(
                // A merged header (ColumnSpan=2) + a normal body cell — exercises span round-trip in all 4 serializers.
                new TablixCell(0, 0, new LabelElement { Text = "Resumo", Bounds = Rectangle.Empty }, ColumnSpan: 2),
                new TablixCell(1, 0, new TextBoxElement
                {
                    Expression = "{Sum(Fields.Total)}",
                    Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(30), Unit.FromMm(6)),
                }, RowSpan: 2)),
        };
        AssertRoundTrip(Wrap(tablix));
    }


    [Fact]
    public void Map_with_geo_columns_round_trips()
    {
        var map = new MapElement
        {
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(120), Unit.FromMm(80)),
            Basemap = "OpenStreetMap",
            DataSetName = "Lojas",
            LatitudeExpression = "Fields.Lat",
            LongitudeExpression = "Fields.Lon",
            ShapeSet = "brazil",
            ShapesGeoJson = "{\"type\":\"Polygon\",\"coordinates\":[[[-50,-20],[-40,-20],[-45,-10],[-50,-20]]]}",
            ShowGraticule = true,
            ShapeFill = "#DDE7D5",
            ShapeStroke = "#778",
        };
        AssertRoundTrip(Wrap(map));
    }

    [Fact]
    public void Gauge_with_ranges_round_trips()
    {
        var gauge = new GaugeElement
        {
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(40), Unit.FromMm(40)),
            Kind = GaugeKind.Radial,
            ValueExpression = "Fields.Velocidade",
            MinimumExpression = "0",
            MaximumExpression = "180",
            Ranges = EquatableArray.Create(
                new GaugeRange("0", "60", "#22c55e"),
                new GaugeRange("60", "120", "#eab308"),
                new GaugeRange("120", "180", "#dc2626")),
        };
        AssertRoundTrip(Wrap(gauge));
    }

    [Fact]
    public void DataBar_round_trips_value_min_max_fill()
    {
        var bar = new DataBarElement
        {
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(40), Unit.FromMm(4)),
            ValueExpression = "Fields.Progresso",
            MinimumExpression = "0",
            MaximumExpression = "100",
            FillColor = "#0EA5E9",
        };
        AssertRoundTrip(Wrap(bar));
    }

    [Fact]
    public void Sparkline_with_category_round_trips()
    {
        var spark = new SparklineElement
        {
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(30), Unit.FromMm(8)),
            Kind = SparklineKind.Column,
            DataSetName = "VendasMensais",
            ValueExpression = "Fields.Total",
            CategoryExpression = "Fields.Mes",
        };
        AssertRoundTrip(Wrap(spark));
    }

    [Fact]
    public void Indicator_with_states_round_trips()
    {
        var ind = new IndicatorElement
        {
            Bounds = new Rectangle(Unit.Zero, Unit.Zero, Unit.FromMm(8), Unit.FromMm(8)),
            Kind = IndicatorKind.Shape,
            ValueExpression = "Fields.MetaAtingida",
            States = EquatableArray.Create(
                new IndicatorState("0", "33", "circle-red"),
                new IndicatorState("33", "66", "circle-yellow"),
                new IndicatorState("66", "100", "circle-green")),
        };
        AssertRoundTrip(Wrap(ind));
    }

    [Theory]
    [InlineData("lua", 1)]
    [InlineData("future-language", 7)]
    [InlineData("CSharp", 1)]
    public void RoundTrip_VersionedCode_PreservesLanguageAndSource(string language, int version)
    {
        var definition = ReportDefinition.Empty("Script test") with
        {
            Scripts = EquatableArray.Create(new ReportScript("Shipping", language, "return 'a < b & c'\n", version))
        };
        AssertRoundTrip(definition);
    }

    [Fact]
    public void Save_RemoveBand_PreservesSingleRootModuleAndSurvivingReference()
    {
        var script = new ReportScript("Shipping", "lua", "function DeliveryLabel(q) return q end");
        var field = new TextBoxElement { Expression = "{Code.DeliveryLabel(4)}" };
        var definition = Wrap(field) with
        {
            Scripts = EquatableArray.Create(script),
            ReportHeader = new ReportBand(BandKind.ReportHeader, Unit.FromMm(10), EquatableArray.Create<ReportElement>(field))
        };
        var afterDeletion = definition with { ReportHeader = null };

        var xml = System.Xml.Linq.XDocument.Parse(System.Text.Encoding.UTF8.GetString(Repx.SaveToBytes(afterDeletion)).TrimStart('\uFEFF'));
        Assert.Single(xml.Root!.Element("Scripts")!.Elements("Module"));
        Assert.Empty(xml.Root!.Element("Detail")!.Descendants("Module"));
        AssertRoundTrip(afterDeletion);
    }

    [Fact]
    public void SaveRdl_ReportScripts_ExportsVisualBasicAndReportsUnsupportedLanguages()
    {
        var definition = ReportDefinition.Empty("Scripts") with
        {
            Scripts = EquatableArray.Create(new ReportScript("Main", "VisualBasic", "Function Twice(v)\nReturn v * 2\nEnd Function"),
                new ReportScript("Shipping", "lua", "return 4"))
        };
        using var stream = new MemoryStream();
        var exporter = new RdlExporter();
        exporter.Save(definition, stream);
        Assert.Contains(exporter.Warnings, warning => warning.Contains("Shipping"));
        stream.Position = 0;
        var imported = exporter.Load(stream);
        Assert.Equal(definition.Scripts[0], Assert.Single(imported.Scripts));
        Assert.Throws<RdlMigrationException>(() => new RdlExporter { StrictMode = true }.Save(definition, stream));
    }

    /// <summary>Wraps an element in a minimal definition so the serializer has a Detail
    /// band to put it in. Using the same template for every test keeps the assertion
    /// focused on the element's own round-trip rather than the surrounding skeleton.</summary>
    private static ReportDefinition Wrap(ReportElement el)
    {
        var detail = new DetailBand(
            Unit.FromMm(20),
            EquatableArray.Create(el));
        return new ReportDefinition("Advanced", Paper.PageSetup.A4Portrait, detail);
    }

    /// <summary>Asserts a lossless round-trip through BOTH wire formats. The .repjson path is
    /// covered explicitly because it has its own element-type switch (separate from .repx) — a
    /// missing case there throws "Unsupported element type" at save time, which a repx-only test
    /// would never catch.</summary>
    private static void AssertRoundTrip(ReportDefinition original)
    {
        var repxBytes = Repx.SaveToBytes(original);
        Repx.LoadFromBytes(repxBytes).Should().Be(original);

        var jsonBytes = RepJson.SaveToBytes(original);
        RepJson.LoadFromBytes(jsonBytes).Should().Be(original);

        var native = new OmniJsonSerializer();
        native.LoadFromBytes(native.SaveToBytes(original)).Should().Be(original);
    }
}
