using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Components;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.ComponentEditing;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Samples.PropertyEditors;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Samples.ExpiryBadge;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ComponentEditingTests : BunitContext
{
    private readonly DesignerState _state = new() { Components = ReportComponentCatalog.Empty.With<ExpiryBadgeElement>() };

    public ComponentEditingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Parent"));
    }

    private ElementViewModel Add(DesignerElementKind kind)
    {
        var element = new ElementViewModel(kind, "test-id")
        {
            Width = Unit.FromMm(70),
            Height = Unit.FromMm(20)
        };
        _state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(element);
        return element;
    }

    private IRenderedComponent<ReportDesigner> RenderDesigner() =>
        Render<ReportDesigner>(p => p.Add(c => c.InitialState, _state));

    [Theory]
    [InlineData(DesignerElementKind.Image)]
    [InlineData(DesignerElementKind.Barcode)]
    [InlineData(DesignerElementKind.QrCode)]
    [InlineData(DesignerElementKind.Chart)]
    [InlineData(DesignerElementKind.Tablix)]
    [InlineData(DesignerElementKind.Subreport)]
    public void DoubleClick_SupportedComponent_OpensCancelableDraft(DesignerElementKind kind)
    {
        var item = Add(kind);
        var original = item.ToElement();
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        Assert.Equal(kind.ToString(), designer.Find(".component-editor").GetAttribute("data-component"));
        designer.Find(".dlg-overlay").KeyDown("Escape");
        Assert.Empty(designer.FindAll(".component-editor"));
        Assert.Equal(original, item.ToElement());
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void Preview_DigitalLink_SplitsAndReordersWithoutChangingEncodedUri()
    {
        Services.AddSingleton(new Reporting.Barcode.Gs1.Gs1DigitalLink("https://example.org"));
        var item = Add(DesignerElementKind.QrCode);
        item.Expression = "(01)09520123456788(10)A/B(21)001";
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".gs1-format").Change("DigitalLink");
        designer.Find(".gs1-split").Click();
        Assert.Equal(3, designer.FindAll(".gs1-field").Count);
        designer.FindAll(".gs1-field button")[3].Click();
        Assert.Equal("A/B", designer.Find(".gs1-field input").GetAttribute("value"));
        designer.Find(".gs1-undo").Click();
        Assert.Equal("09520123456788", designer.Find(".gs1-field input").GetAttribute("value"));
        designer.Find(".gs1-redo").Click();
        Assert.Equal("https://example.org/01/09520123456788/10/A%2FB/21/001", designer.Find(".gs1-uri").TextContent);
        Assert.Single(designer.FindAll(".symbol-stage path"));
        designer.Find(".component-apply").Click();
        Assert.Equal("10", item.Gs1!.Fields[0].Ai);
    }

    [Fact]
    public async Task Apply_Gs1Fields_PreservesStableIdsAndSupportsUndo()
    {
        var item = Add(DesignerElementKind.Barcode);
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".gs1-format").Change("ElementString");
        Assert.Single(designer.FindAll(".preview-heading select"));
        designer.Find(".gs1-add").Change("01");
        Assert.Empty(designer.FindAll(".prop-section .gs1-field"));
        designer.Find(".gs1-field input").Input("09520123456788");
        Assert.Equal("(01)09520123456788", designer.Find(".gs1-hri").TextContent);
        Assert.Single(designer.FindAll(".symbol-stage path"));
        designer.Find(".gs1-add").Change("10");
        designer.FindAll(".gs1-field input")[1].Input("Fields.Lot");
        designer.FindAll(".gs1-field button[aria-pressed]")[1].Click();
        designer.Find(".component-apply").Click();
        var definition = Assert.IsType<BarcodeElement>(item.ToElement()).Gs1!;
        Assert.True(definition.Fields[1].IsExpression);
        Assert.Equal(definition, ElementViewModel.FromElement(item.ToElement()).Gs1);
        await designer.InvokeAsync(() => _state.History.Undo());
        Assert.Null(item.Gs1);
    }

    [Fact]
    public void Preview_ManualSizeAndResolution_UpdatesDraftAndWarnsWithoutCommitting()
    {
        var item = Add(DesignerElementKind.Barcode);
        item.Expression = "'A12'";
        item.Width = Unit.FromMm(2.4);
        item.Height = Unit.FromMm(2.4);
        var before = item.ToElement();
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".component-editor [data-property=Symbology] select").Change("DataMatrix");
        Assert.Equal(31, designer.FindAll(".size-picker option").Count);
        Assert.NotEmpty(designer.Find(".symbol-stage path").GetAttribute("d")!);
        designer.Find(".preview-heading select").Change("203");
        Assert.Contains("Below two dots", designer.Find(".feedback").TextContent);
        designer.Find(".preview-heading select").Change("600");
        Assert.DoesNotContain("Below two dots", designer.Find(".feedback").TextContent);
        designer.Find(".size-picker select").Change("10x10");
        designer.Find(".component-editor [data-property=Expression] input").Input("'ABCDEFG'");
        Assert.Empty(designer.FindAll(".symbol-stage path"));
        Assert.Contains("exceeds capacity", designer.Find(".feedback").TextContent);
        designer.Find(".size-picker select").Change("18x8");
        Assert.Contains("exceeds capacity", designer.Find(".feedback").TextContent);
        designer.Find(".size-picker select").Change("32x8");
        Assert.NotEmpty(designer.FindAll(".symbol-stage path"));
        designer.Find(".dlg-overlay").KeyDown("Escape");
        Assert.Equal(before, item.ToElement());
    }

    [Fact]
    public void Preview_Pdf417CapacityFailure_RecoversWithAutomaticSizing()
    {
        var item = Add(DesignerElementKind.Barcode);
        item.Expression = "'SHIP-001'";
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        const string row = ".component-editor [data-property=";
        designer.Find(row + "Symbology] select").Change("Pdf417");
        designer.Find(row + "Pdf417Columns] select").Change("1");
        designer.Find(row + "Pdf417Rows] select").Change("3");
        Assert.Contains("BAR003", designer.Find(".symbol-error").TextContent);
        Assert.Empty(designer.FindAll(".symbol-stage svg, .feedback meter"));
        designer.Find(row + "Pdf417Rows] select").Change("0");
        Assert.Empty(designer.FindAll(".symbol-error"));
        Assert.StartsWith("1 × ", designer.Find(".pdf-grid").TextContent);
        var dots = designer.Find(".feedback dd").TextContent;
        designer.Find(".preview-heading select").Change("600");
        Assert.NotEqual(dots, designer.Find(".feedback dd").TextContent);
        designer.Find(row + "Symbology] select").Change("Code128");
        Assert.Empty(designer.FindAll(".pdf-grid, .feedback meter, .component-editor .automatic-number"));
    }

    [Fact]
    public void Preview_Pdf417BinaryMode_RejectsTextCompactionAndSuppressesCaption()
    {
        var item = Add(DesignerElementKind.Barcode);
        item.Expression = "'AP8B'";
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        const string row = ".component-editor [data-property=";
        designer.Find(row + "Symbology] select").Change("Pdf417");
        designer.Find(row + "InputMode] select").Change("Base64");
        designer.Find(row + "Pdf417Compaction] select").Change("Text");
        Assert.Contains("BAR002", designer.Find(".symbol-error").TextContent);
        Assert.Empty(designer.FindAll(row + "TextEncoding], " + row + "ShowText]"));
        designer.Find(".component-apply").Click();
        Assert.NotEqual(BarcodeSymbology.Pdf417, item.Symbology);
        designer.Find(row + "Pdf417Compaction] select").Change("Byte");
        Assert.Single(designer.FindAll(".symbol-stage svg"));
        Assert.Empty(designer.FindAll(".symbol-error"));
    }

    [Fact]
    public async Task Apply_Pdf417_RestoresOptionsAfterUndoAndRedo()
    {
        var item = Add(DesignerElementKind.Barcode);
        item.Expression = "'00123'";
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        const string row = ".component-editor [data-property=";
        designer.Find(row + "Symbology] select").Change("Pdf417");
        designer.Find(row + "Pdf417Compaction] select").Change("Numeric");
        designer.Find(row + "Pdf417Columns] select").Change("4");
        designer.Find(row + "Pdf417Rows] select").Change("12");
        designer.Find(row + "Pdf417RowHeight] input").Change("4");
        designer.Find(row + "Pdf417ErrorCorrection] select").Change("0");
        Assert.Equal("4 × 12", designer.Find(".pdf-grid").TextContent);
        Assert.Equal("45", designer.Find(".feedback meter").GetAttribute("max"));
        foreach (string path in new[] { "Pdf417Rows", "Pdf417Columns", "Pdf417RowHeight", "Pdf417ErrorCorrection",
                     "Pdf417Compaction", "InputMode", "QuietZoneModules", "TextEncoding", "ShowText" })
        {
            Assert.Single(designer.FindAll(row + path + "] .property-fx"));
        }
        designer.Find(".component-apply").Click();
        var code = Assert.IsType<BarcodeElement>(item.ToElement());
        Assert.Equal(BarcodeSymbology.Pdf417, code.Symbology);
        Assert.Equal(BarcodeCompaction.Numeric, code.Pdf417Compaction);
        Assert.Equal(4, code.Pdf417Columns);
        Assert.Equal(12, code.Pdf417Rows);
        Assert.Equal(4, code.Pdf417RowHeight);
        Assert.Equal(0, code.Pdf417ErrorCorrection);
        Assert.Equal(2, code.QuietZoneModules);
        Assert.False(code.ShowText);
        await designer.InvokeAsync(() => _state.History.Undo());
        Assert.Equal(BarcodeSymbology.Code128, item.Symbology);
        await designer.InvokeAsync(() => _state.History.Redo());
        Assert.Equal(code, item.ToElement());
    }

    [Fact]
    public async Task Apply_DataMatrix_ExposesSettingsAndRestoresLinearSymbolOnUndo()
    {
        var item = Add(DesignerElementKind.Barcode);
        item.Expression = "'A12'";
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        const string row = ".component-editor [data-property=";
        designer.Find(row + "Symbology] select").Change("DataMatrix");
        Assert.Empty(designer.FindAll(row + "ShowText]"));
        designer.Find(row + "MatrixShape] select").Change("Rectangle");
        designer.Find(row + "MatrixColumns] input").Change("18");
        designer.Find(row + "MatrixRows] input").Change("8");
        designer.Find(row + "QuietZoneModules] input").Change("2");
        designer.Find(row + "TextEncoding] select").Change("Latin1");
        designer.Find(".component-apply").Click();
        var code = Assert.IsType<BarcodeElement>(item.ToElement());
        Assert.Equal(BarcodeSymbology.DataMatrix, code.Symbology);
        Assert.Equal(BarcodeMatrixShape.Rectangle, code.MatrixShape);
        Assert.Equal(18, code.MatrixColumns);
        Assert.Equal(8, code.MatrixRows);
        Assert.Equal(2, code.QuietZoneModules);
        Assert.Equal(BarcodeTextEncoding.Latin1, code.TextEncoding);
        await designer.InvokeAsync(() => _state.History.Undo());
        Assert.Equal(BarcodeSymbology.Code128, item.Symbology);
        await designer.InvokeAsync(() => _state.History.Redo());
        Assert.Equal(code, item.ToElement());
    }

    [Fact]
    public async Task Apply_CodeContentAndOptions_UsesOneUndoAndPreservesBindings()
    {
        var item = Add(DesignerElementKind.Barcode);
        item.Expression = "Before";
        item.SetPropertyExpression("Visible", "true");
        var before = item.ToElement();
        var designer = RenderDesigner();
        designer.Find(".el").Click();
        designer.Find(".report-designer").KeyDown("F2");
        designer.Find(".component-editor [data-property=Expression] input").Change("After");
        designer.Find(".component-editor [data-property=Symbology] select").Change("Code39");
        Assert.Equal(before, item.ToElement());
        designer.Find(".component-apply").Click();
        var after = Assert.IsType<BarcodeElement>(item.ToElement());
        Assert.Equal("After", after.Expression);
        Assert.Equal(BarcodeSymbology.Code39, after.Symbology);
        Assert.Equal("true", after.PropertyExpressions["Visible"]);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.Bounds, after.Bounds);
        await designer.InvokeAsync(() => _state.History.Undo());
        Assert.Equal(before, item.ToElement());
        Assert.False(_state.History.CanUndo);
        await designer.InvokeAsync(() => _state.History.Redo());
        Assert.Equal(after, item.ToElement());
    }

    [Fact]
    public void Apply_InvalidBarcode_LeavesDialogOpenAndDocumentUnchanged()
    {
        var item = Add(DesignerElementKind.QrCode);
        item.Expression = "Example";
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".component-editor [data-property=Expression] input").Change("");
        designer.Find(".component-apply").Click();
        Assert.NotEmpty(designer.FindAll(".editor-warning"));
        Assert.Equal("Example", item.Expression);
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void Edit_LockedComponent_DoesNotOpenEditor()
    {
        var item = Add(DesignerElementKind.Image);
        item.IsLocked = true;
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".report-designer").KeyDown("F2");
        Assert.Empty(designer.FindAll(".component-editor"));
    }

    [Fact]
    public void Edit_ChartSeries_CancelDiscardsAddedSeries()
    {
        var item = Add(DesignerElementKind.Chart);
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".add-series").Click();
        Assert.Single(designer.FindAll(".chart-series fieldset"));
        designer.Find(".dlg-foot button").Click();
        Assert.Empty(item.ChartSeries);
        Assert.False(_state.History.CanUndo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Commit_ExternalDraft_RoundTripsMetadataAndExpressions(bool json)
    {
        _state.LoadDefinition(ExpiryBadgeReport.Build().Definition);
        var item = _state.Report.AllElements().Single();
        var registry = new ComponentEditorRegistry().Register<ExpiryBadgeElement, ExpiryBadgeEditor>();
        Assert.Equal(typeof(ExpiryBadgeEditor), registry.Resolve(item.ToElement()));
        var session = new ComponentEditSession(_state.ActiveTab, item, registry.Resolve(item.ToElement())!, null);
        session.Draft.SetPropertyExpression("ShowCaption", "false");
        Assert.Null(session.Commit(_state.ActiveTab));
        var reopened = new DesignerState { Components = _state.Components };
        if (json) reopened.LoadRepJson(_state.SaveRepJson());
        else reopened.Load(_state.Save());
        var model = Assert.IsType<ExpiryBadgeElement>(reopened.Report.AllElements().Single().ToElement());
        Assert.Equal("false", model.PropertyExpressions["ShowCaption"]);
        Assert.Equal(new DateOnly(2030, 6, 30), model.ExpiresOn);
        Assert.True(model.PropertyExpressions.ContainsKey("Style.Border.Top.Color"));
    }

    [Fact]
    public async Task OpenSubreport_RegisteredId_ReusesChildAndPreservesParent()
    {
        var item = Add(DesignerElementKind.Subreport);
        item.SubreportReportId = "Child";
        var parent = _state.ActiveTab;
        var calls = 0;
        Task<ReportDefinition?> Resolve(string id, CancellationToken token)
        {
            Assert.Equal("Child", id);
            calls++;
            return Task.FromResult<ReportDefinition?>(ReportBuilder.Create("Child").Build().Definition);
        }
        var designer = Render<ReportDesigner>(p => p.Add(c => c.InitialState, _state)
            .Add(c => c.ResolveSubreportAsync, Resolve));
        designer.Find(".el").DoubleClick();
        Assert.Equal(2, _state.Tabs.Count);
        var child = _state.ActiveTab;
        Assert.NotSame(parent.History, child.History);
        await designer.InvokeAsync(() => { _state.ActiveTab = parent; });
        designer.Find(".el").DoubleClick();
        Assert.Same(child, _state.ActiveTab);
        Assert.Equal(1, calls);
        Assert.Equal(2, _state.Tabs.Count);
    }

    [Fact]
    public void OpenSubreport_MissingId_OffersBindingEditor()
    {
        var item = Add(DesignerElementKind.Subreport);
        item.SubreportReportId = "Missing";
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        Assert.Single(_state.Tabs);
        Assert.Contains("catalog", designer.Find(".editor-warning").TextContent);
        Assert.NotNull(designer.Find(".component-editor [data-property=ReportId]"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Commit_MatrixMeasure_RoundTripsExpressionAndMasterRelation(bool json)
    {
        var item = Add(DesignerElementKind.Tablix);
        item.SetTablixMatrix(true);
        item.TablixMasterRelation = "StoreSales";
        var session = new ComponentEditSession(_state.ActiveTab, item,
            new ComponentEditorRegistry().Resolve(item.ToElement())!, null);
        session.Draft.SetMatrixMeasure(0, title: "Revenue", expression: "Sum(Fields.Amount)");
        Assert.Null(session.Commit(_state.ActiveTab));
        var reopened = new DesignerState();
        if (json) reopened.LoadRepJson(_state.SaveRepJson());
        else reopened.Load(_state.Save());
        var table = reopened.Report.AllElements().Single();
        Assert.Equal("StoreSales", table.TablixMasterRelation);
        var measure = Assert.Single(table.MatrixMeasures);
        Assert.Equal("Revenue", measure.MeasureTitle);
        Assert.Equal("Sum(Fields.Amount)", Assert.IsType<TextBoxElement>(measure.Content).Expression);
    }

    [Fact]
    public void Cancel_RegisteredEditor_DiscardsLivePreview()
    {
        Services.AddOmniReportComponentEditors(editors => editors.Register<ExpiryBadgeElement, ExpiryBadgeEditor>());
        _state.LoadDefinition(ExpiryBadgeReport.Build().Definition);
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".component-editor input[type=date]").Change("2032-08-14");
        Assert.Contains("2032-08-14", designer.Find(".expiry-preview output").TextContent);
        designer.Find(".dlg-overlay").KeyDown("Escape");
        designer.Find(".el").DoubleClick();
        Assert.Contains("2030-06-30", designer.Find(".expiry-preview output").TextContent);
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void Apply_UnchangedImage_DoesNotCreateHistory()
    {
        Add(DesignerElementKind.Image);
        var designer = RenderDesigner();
        designer.Find(".el").DoubleClick();
        designer.Find(".component-apply").Click();
        Assert.Empty(designer.FindAll(".component-editor"));
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void ForElement_MatrixSourceChanged_UsesDraftFieldsBeforeMasterRelation()
    {
        var item = Add(DesignerElementKind.Tablix);
        item.SetTablixMatrix(true);
        item.TablixMasterRelation = "StoreSales";
        DesignerDataSource[] sources =
        [
            new("Sales", [new("Amount", DesignerFieldType.Money)]),
            new("Orders", [new("Quantity", DesignerFieldType.Number)])
        ];
        PropertyOptionContext Options() => PropertyOptionContext.ForElement(item.ToElement(), sources, null,
            "Stores", [new DesignerRelation("StoreSales", "Stores", "Id", "Sales", "StoreId")]);
        Assert.Equal("Amount", Assert.Single(Options().Fields));
        item.TablixDataSet = "Orders";
        Assert.Equal("Quantity", Assert.Single(Options().Fields));
    }

    [Fact]
    public void OpenSubreport_ResolverFails_ShowsBindingEditorWithoutExposingException()
    {
        var item = Add(DesignerElementKind.Subreport);
        item.SubreportReportId = "Child";
        var designer = Render<ReportDesigner>(p => p.Add(c => c.InitialState, _state)
            .Add(c => c.ResolveSubreportAsync, (_, _) => throw new InvalidOperationException("Private details")));
        designer.Find(".el").DoubleClick();
        Assert.Single(_state.Tabs);
        Assert.Contains("catalog", designer.Find(".editor-warning").TextContent);
        Assert.DoesNotContain("Private details", designer.Markup);
        Assert.False(_state.History.CanUndo);
    }
}
