using System.Text;
using System.Xml;
using System.Xml.Schema;
using FluentAssertions;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

/// <summary>
/// Validates that <c>.rdl</c> produced by <see cref="RdlExporter"/> conforms to the official Microsoft RDL
/// 2016/01 XML Schema (vendored at <c>schemas/rdl/2016-01/ReportDefinition.xsd</c>, extracted from [MS-RDL]).
/// This is the real "opens in SSRS / Report Builder" guarantee — XSD validity, not just round-trip-by-value.
/// </summary>
public class RdlXsdValidationTests
{
    private static readonly XmlSchemaSet Schema = LoadSchema();

    private static XmlSchemaSet LoadSchema()
    {
        var asm = typeof(RdlXsdValidationTests).Assembly;
        var resource = asm.GetManifestResourceNames().Single(n => n.EndsWith("ReportDefinition.xsd"));
        using var stream = asm.GetManifestResourceStream(resource)!;
        var set = new XmlSchemaSet();
        set.Add(null, XmlReader.Create(stream)); // targetNamespace declared inside the schema
        set.Compile();
        return set;
    }

    private static IReadOnlyList<string> ValidationErrors(byte[] rdl)
    {
        var errors = new List<string>();
        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema };
        settings.Schemas.Add(Schema);
        settings.ValidationEventHandler += (_, e) =>
            errors.Add($"{e.Severity} (line {e.Exception?.LineNumber}): {e.Message}");
        using var ms = new MemoryStream(rdl);
        using var reader = XmlReader.Create(ms, settings);
        while (reader.Read()) { }
        return errors;
    }

    [Fact]
    public void Save_ReportCatalog_RoundTripsEmptyLanguagesAndUnicodeThroughValidRdl()
    {
        var definition = Reporting.CodeFirst.ReportBuilder.Create("Billing")
            .Language("en-US").Message("title", "Invoice")
            .Translate("pt", "title", "Invoice", "Fatura & serviço")
            .Detail(band => band.Height(10).Label("Invoice").Id("heading").At(0, 0).Size(90, 6))
            .Build().TemplateDefinition with
        { TranslationLanguages = new(["pt", "de"]) };
        var exporter = new RdlExporter();
        var bytes = exporter.SaveToBytes(definition);
        Assert.Empty(ValidationErrors(bytes));
        var restored = exporter.LoadFromBytes(bytes);
        Assert.Equal(definition.TranslationLanguages, restored.TranslationLanguages);
        Assert.Equal(definition.Translations, restored.Translations);
        Assert.Equal("en-US", restored.Metadata["Language"]);
    }

    [Fact]
    public void Save_FormattedParagraphs_RoundTripsRichValuesAndActionsThroughValidRdl()
    {
        var report = Reporting.CodeFirst.ReportBuilder.Create("Receipt")
            .ReportHeader(h => h.Height(30).Text(t => t
                .Paragraph(p => p.SpaceBefore(1).SpaceAfter(2).FirstLineIndent(3).Align(HorizontalAlignment.Center)
                    .Literal("{Total} ").Expression("Fields.Amount", r => r.Bold().Format("C")
                        .Color(Color.Red).Action(ElementAction.ToBookmark("total"))))
                .Paragraph(p => p.ListMarker("•").Literal("=Confirm").Literal(" ").Template("Order {Fields.Number}")))
                .At(0, 0).Size(80, 25).ElementCanGrow())
            .Build();
        var exporter = new RdlExporter { StrictMode = true };
        var bytes = exporter.SaveToBytes(report.Definition);
        Assert.Empty(ValidationErrors(bytes));
        using var stream = new MemoryStream(bytes);
        var copy = new RdlImporter { StrictMode = true }.Import(stream);
        var box = Assert.IsType<TextBoxElement>(Assert.Single(copy.ReportHeader!.Elements));
        Assert.Equal(2, box.Paragraphs.Count);
        var first = box.Paragraphs[0];
        Assert.Equal(1.Mm(), first.SpaceBefore);
        Assert.Equal(2.Mm(), first.SpaceAfter);
        Assert.Equal(3.Mm(), first.FirstLineIndent);
        Assert.Equal(HorizontalAlignment.Center, first.HorizontalAlignment);
        Assert.Equal(TextRunKind.Literal, first.Runs[0].Kind);
        Assert.Equal("{Total} ", first.Runs[0].Value);
        Assert.Equal("Fields.Amount", first.Runs[1].Value);
        Assert.Equal(TextRunKind.Expression, first.Runs[1].Kind);
        Assert.Equal("C", first.Runs[1].Style!.Format);
        Assert.Equal(FontStyle.Bold, first.Runs[1].Style!.Font!.Style);
        Assert.Equal(ElementAction.ToBookmark("total"), first.Runs[1].Action);
        Assert.Equal("•", box.Paragraphs[1].ListMarker);
        Assert.Equal(["=Confirm", " ", "Order ", "Fields.Number"], box.Paragraphs[1].Runs.Select(r => r.Value).ToArray());
    }

    [Fact]
    public void Save_UnsupportedTextLayout_StrictModeRejectsBeforeWriting()
    {
        var report = Reporting.CodeFirst.ReportBuilder.Create("Receipt")
            .ReportHeader(h => h.Height(30).Text(t => t.Paragraph(p => p.LineSpacing(1).Literal("Total")))
                .At(0, 0).Size(80, 25).ElementCanBreak().ElementCanGrow()).Build();
        var exporter = new RdlExporter { StrictMode = true };
        using var stream = new MemoryStream();
        Assert.Throws<RdlMigrationException>(() => exporter.Save(report.Definition, stream));
        Assert.Equal(0, stream.Length);
        Assert.Contains(exporter.Warnings, w => w.Contains("LineSpacing"));
        Assert.Contains(exporter.Warnings, w => w.Contains("CanBreak"));
    }

    [Fact]
    public void Save_FormattedMergedTableCell_PreservesAllRunsOnImport()
    {
        var content = new Reporting.CodeFirst.FormattedTextBuilder()
            .Literal("Order ").Expression("Fields.Code", run => run.Italic()).Build();
        var report = Reporting.CodeFirst.ReportBuilder.Create("Schedule")
            .ReportHeader(h => h.Height(20).Tablix(t => t.TemplateRows(1, 2,
                new TablixCell(0, 0, new LabelElement { Text = "Orders" }),
                new TablixCell(1, 0, content, RowSpan: 2))).At(0, 0).Size(100, 20))
            .Build();
        var data = new RdlExporter().SaveToBytes(report.Definition);
        Assert.Empty(ValidationErrors(data));
        using var stream = new MemoryStream(data);
        var copy = new RdlImporter().Import(stream);
        var table = Assert.Single(copy.ReportHeader!.Elements.OfType<TablixElement>());
        var merged = Assert.Single(table.Cells, c => c.RowSpan == 2);
        var box = Assert.IsType<TextBoxElement>(merged.Content);
        Assert.Equal(["Order ", "Fields.Code"], box.TextRuns.Select(r => r.Value).ToArray());
        Assert.Equal(FontStyle.Italic, box.TextRuns[1].Style!.Font!.Style);
    }

    [Fact]
    public void Save_FlatTableWithMergedRows_ConformsToRdlSchema()
    {
        var report = Reporting.CodeFirst.ReportBuilder.Create("Schedule")
            .ReportHeader(h => h.Height(10).Tablix(t => t.TemplateRows(2, 2,
                new(0, 0, new LabelElement { Text = "Order" }, RowSpan: 2),
                new(0, 1, new LabelElement { Text = "Schedule" }, ColumnSpan: 2),
                new(2, 0, new TextBoxElement { Expression = "Fields.Code" }, RowSpan: 2)))
                .At(0, 0).Size(100, 10)).Build();
        ValidationErrors(new RdlExporter().SaveToBytes(report.Definition)).Should().BeEmpty();
    }

    [Fact]
    public void Save_NestedSalesMatrixWithTotals_ConformsToRdlSchema()
    {
        var report = Reporting.CodeFirst.ReportBuilder.Create("Sales")
            .ReportHeader(h => h.Height(10).Tablix(m => m.RowGroup("Fields.Region").RowGroup("Fields.Store")
                .ColumnGroup("Fields.Year").ColumnGroup("Fields.Month").Corner("Store")
                .Measure("Units", "Fields.Quantity").Measure("Sales", "Fields.Id", TablixAggregation.Count)
                .RowSubtotals().ColumnSubtotals()).At(0, 0).Size(150, 10)).Build();
        var bytes = new RdlExporter().SaveToBytes(report.Definition);
        ValidationErrors(bytes).Should().BeEmpty();
    }

    private static Rectangle R(double x, double y, double w, double h)
        => new(Unit.FromMm(x), Unit.FromMm(y), Unit.FromMm(w), Unit.FromMm(h));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_PaginatedSalesMatrix_ConformsToRdl2016(bool byStore)
    {
        var report = Reporting.Samples.CodeFirst.Reports.Sample24_PaginatedSalesMatrix.Build(byStore);
        Assert.Empty(ValidationErrors(new RdlExporter().SaveToBytes(report.Definition)));
    }

    [Fact]
    public void Vendored_schema_compiles()
    {
        Schema.IsCompiled.Should().BeTrue();
        Schema.GlobalElements.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Minimal_report_is_xsd_valid()
    {
        var def = new ReportDefinition("Min", PageSetup.A4Portrait,
            new DetailBand(Unit.FromMm(8), new EquatableArray<ReportElement>(new ReportElement[]
            {
                new TextBoxElement { Expression = "Fields.X", Bounds = R(0, 0, 80, 8) },
            })));
        ValidationErrors(new RdlExporter().SaveToBytes(def)).Should().BeEmpty();
    }

    [Fact]
    public void SaveToBytes_ElementosComDrillDown_SaoValidosNoXsd()
    {
        // ToggleItem + Hidden (initial state) and the omni:Visible custom property must stay inside the schema.
        var def = new ReportDefinition("Drill", PageSetup.A4Portrait, DetailBand.Empty)
        {
            ReportHeader = new ReportBand(BandKind.ReportHeader, Unit.FromMm(40),
                new EquatableArray<ReportElement>(new ReportElement[]
                {
                    new TextBoxElement { Name = "Cabecalho", Expression = "Fields.Grupo", Bounds = R(0, 0, 80, 8) },
                    new TextBoxElement { Expression = "Fields.X", Bounds = R(0, 10, 80, 8),
                        ToggleItemId = "Cabecalho", InitiallyHidden = true },
                    new TextBoxElement { Expression = "Fields.Y", Bounds = R(0, 20, 80, 8),
                        ToggleItemId = "Cabecalho", Visible = false },
                })),
        };
        ValidationErrors(new RdlExporter().SaveToBytes(def)).Should().BeEmpty();
    }

    [Fact]
    public void Header_with_common_items_is_xsd_valid()
    {
        var def = new ReportDefinition("H", PageSetup.A4Portrait, DetailBand.Empty)
        {
            ReportHeader = new ReportBand(BandKind.ReportHeader, Unit.FromMm(40),
                new EquatableArray<ReportElement>(new ReportElement[]
                {
                    new LabelElement { Text = "Título", Bounds = R(0, 0, 80, 8) },
                    new TextBoxElement { Expression = "Fields.X", Bounds = R(0, 10, 80, 8), Bookmark = "bm1" },
                    new LineElement { Bounds = R(0, 20, 80, 0) },
                    new RectangleElement { Bounds = R(0, 22, 80, 10) },
                })),
        };
        ValidationErrors(new RdlExporter().SaveToBytes(def)).Should().BeEmpty();
    }

    [Fact]
    public void Subreport_with_custom_properties_is_xsd_valid()
    {
        var inline = new ReportDefinition("Inner", PageSetup.A4Portrait,
            new DetailBand(Unit.FromMm(6), new EquatableArray<ReportElement>(new ReportElement[]
            {
                new TextBoxElement { Expression = "Fields.X", Bounds = R(0, 0, 40, 6) },
            })));
        var def = new ReportDefinition("S", PageSetup.A4Portrait, DetailBand.Empty)
        {
            ReportHeader = new ReportBand(BandKind.ReportHeader, Unit.FromMm(40),
                new EquatableArray<ReportElement>(new ReportElement[]
                {
                    new SubreportElement { ReportId = "Ext", DataExpression = "Fields.Detalhe", Bounds = R(0, 0, 80, 20) },
                    new SubreportElement { InlineDefinition = inline, Bounds = R(0, 22, 80, 16) },
                })),
        };
        ValidationErrors(new RdlExporter().SaveToBytes(def)).Should().BeEmpty();
    }

    [Fact]
    public void Matrix_tablix_with_custom_properties_is_xsd_valid()
    {
        var rdl = new RdlExporter();
        var imported = rdl.LoadFromBytes(Encoding.UTF8.GetBytes(MatrixRdl));
        var tablix = imported.ReportHeader!.Elements.OfType<TablixElement>().Single();
        var def = imported with
        {
            ReportHeader = imported.ReportHeader! with
            {
                Elements = new EquatableArray<ReportElement>(new ReportElement[]
                {
                    tablix with { SubtotalLabel = "Subtotal", GrandTotalLabel = "Total Geral" },
                }),
            },
        };
        ValidationErrors(rdl.SaveToBytes(def)).Should().BeEmpty();
    }

    private const string MatrixRdl = """
        <Report xmlns="http://schemas.microsoft.com/sqlserver/reporting/2016/01/reportdefinition">
          <Body><Height>50mm</Height><ReportItems>
            <Tablix Name="Matriz">
              <TablixCorner><TablixCornerRows><TablixCornerRow><TablixCornerCell>
                <CellContents><Textbox Name="c"><Paragraphs><Paragraph><TextRuns>
                  <TextRun><Value>Região</Value></TextRun>
                </TextRuns></Paragraph></Paragraphs></Textbox></CellContents>
              </TablixCornerCell></TablixCornerRow></TablixCornerRows></TablixCorner>
              <TablixBody>
                <TablixColumns><TablixColumn><Width>40mm</Width></TablixColumn></TablixColumns>
                <TablixRows><TablixRow><Height>8mm</Height>
                  <TablixCells><TablixCell>
                    <CellContents><Textbox Name="v"><Paragraphs><Paragraph><TextRuns>
                      <TextRun><Value>=Sum(Fields!Vendas.Value)</Value></TextRun>
                    </TextRuns></Paragraph></Paragraphs></Textbox></CellContents>
                  </TablixCell></TablixCells>
                </TablixRow></TablixRows>
              </TablixBody>
              <TablixColumnHierarchy><TablixMembers>
                <TablixMember><Group Name="ColGrp0"><GroupExpressions>
                  <GroupExpression>=Fields!Mes.Value</GroupExpression>
                </GroupExpressions></Group></TablixMember>
              </TablixMembers></TablixColumnHierarchy>
              <TablixRowHierarchy><TablixMembers>
                <TablixMember><Group Name="RowGrp0"><GroupExpressions>
                  <GroupExpression>=Fields!Regiao.Value</GroupExpression>
                </GroupExpressions></Group></TablixMember>
              </TablixMembers></TablixRowHierarchy>
              <DataSetName>Vendas</DataSetName>
              <Top>5mm</Top><Left>5mm</Left><Width>40mm</Width><Height>16mm</Height>
            </Tablix>
          </ReportItems></Body>
          <Width>190mm</Width>
          <Page><PageHeight>297mm</PageHeight><PageWidth>210mm</PageWidth>
            <LeftMargin>10mm</LeftMargin><RightMargin>10mm</RightMargin><TopMargin>10mm</TopMargin><BottomMargin>10mm</BottomMargin></Page>
        </Report>
        """;
}
