using Bunit;
using Reporting.Bands;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class CompoundPropertyEditingTests : BunitContext
{
    public CompoundPropertyEditingTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Toggle_CompoundPropertyLabel_ExpandsOnlyItsMembersAndKeepsEditorsIndependent()
    {
        var element = ElementViewModel.FromElement(new TextBoxElement { Expression = "1" });
        string? requestedPath = null;
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element)
            .Add(x => x.OnOpenExpressionEditor, path => requestedPath = path));

        const string border = "[data-property='Style.Border'] .p-label button[data-expand]";
        const string top = "[data-property='Style.Border.Top'] .p-label button[data-expand]";
        const string style = "[data-property='Style.Border.Top.Style']";
        Assert.Equal("Border", grid.Find(border).TextContent.Trim());
        Assert.Equal("false", grid.Find(border).GetAttribute("aria-expanded"));
        Assert.Empty(grid.FindAll(top));

        grid.Find(border).Click();
        Assert.Equal("true", grid.Find(border).GetAttribute("aria-expanded"));
        Assert.Equal("Top", grid.Find(top).TextContent.Trim());
        Assert.Empty(grid.FindAll(style));
        grid.Find(top).Click();
        Assert.Empty(grid.FindAll($"{style} [data-expand]"));
        Assert.Empty(grid.FindAll("[data-property='Style.Border.Left.Style']"));
        grid.Find($"{style} select").Change("Dashed");
        grid.Find($"{style} .property-fx").Click();
        Assert.Equal("Style.Border.Top.Style", requestedPath);
        Assert.Equal("true", grid.Find(top).GetAttribute("aria-expanded"));

        grid.Find(top).Click();
        Assert.Empty(grid.FindAll(style));
        Assert.Equal("true", grid.Find(border).GetAttribute("aria-expanded"));
        grid.Find(border).Click();
        Assert.Empty(grid.FindAll(top));
        Assert.Equal(BorderLineStyle.Dashed, element.ToElement().Style.Border!.Top.Style);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Edit_TopColorOfAsymmetricBorder_ReopensWithOtherSidesAndBindingsIntact(bool json)
    {
        var top = new BorderSide(BorderLineStyle.Dashed, Unit.FromPoint(2), new Color(23, 42, 50, 140));
        var border = new Border(BorderSide.None, top, top with { Style = BorderLineStyle.Double },
            top with { Color = Color.Blue });
        var box = new TextBoxElement { Expression = "Fields.Name", Style = Style.Default with { Border = border } };
        var element = ElementViewModel.FromElement(box);
        element.SetPropertyExpression("Style.Border.Left.Color", "Fields.Ink");
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element));
        grid.Find("[data-expand='Style.Border']").Click();
        grid.Find("[data-expand='Style.Border.Top']").Click();
        grid.Find("[data-property='Style.Border.Top.Color'] input[type=color]").Change("#123456");

        var report = ReportDefinition.Empty("Edges") with { Detail = DetailBand.Empty with { Elements = new([element.ToElement()]) } };
        IReportSerializer serializer = json ? new RepJsonSerializer() : new RepxSerializer();
        var restored = ElementViewModel.FromElement(serializer.LoadFromBytes(serializer.SaveToBytes(report)).Detail.Elements[0]);
        var expected = border with { Top = top with { Color = new Color(0x12, 0x34, 0x56, 140) } };
        Assert.Equal(expected, restored.ToElement().Style.Border);
        Assert.Equal(border, box.Style.Border);
        Assert.Equal("Fields.Ink", restored.GetPropertyExpression("Style.Border.Left.Color"));
        var reopened = Render<PropertyGrid>(p => p.Add(x => x.Element, restored));
        reopened.Find("[data-expand='Style.Border']").Click();
        reopened.Find("[data-expand='Style.Border.Top']").Click();
        Assert.Equal("#123456", reopened.Find("[data-property='Style.Border.Top.Color'] input[type=color]").GetAttribute("value"));
    }

    [Fact]
    public void Edit_AbsentCompound_UsesDeclaredDefaultsAndPreservesOriginal()
    {
        var box = new TextBoxElement { Expression = "1" };
        var property = PropertyGridDescriptors.ForPath(typeof(TextBoxElement), "Style.Border.Top.Style");
        Assert.Equal(BorderLineStyle.None, property.Get(box));
        var edited = (TextBoxElement)property.Set(box, BorderLineStyle.Dotted);
        Assert.Equal(Border.None with { Top = BorderSide.None with { Style = BorderLineStyle.Dotted } }, edited.Style.Border);
        Assert.Null(box.Style.Border);
    }

    [Fact]
    public void Bind_ParentWithBoundMember_IdentifiesConflictWithoutDiscardingExpression()
    {
        var element = ElementViewModel.FromElement(new TextBoxElement { Expression = "1" });
        element.SetPropertyExpression("Style.Border.Top.Color", "Fields.Ink");
        string? requested = null;
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element)
            .Add(x => x.OnOpenExpressionEditor, path => requested = path));
        grid.Find("[data-property='Style.Border'] .property-fx").Click();
        Assert.Contains("Style.Border.Top.Color", grid.Find("[role=alert]").TextContent);
        Assert.Null(requested);
        Assert.Equal("Fields.Ink", element.GetPropertyExpression("Style.Border.Top.Color"));
        grid.Find("[data-expand='Style.Border']").Click();
        grid.Find("[data-property='Style.Border.Left'] .property-fx").Click();
        Assert.Equal("Style.Border.Left", requested);
    }

    [Theory]
    [InlineData("Style.Border", "Style.Border.Top.Color")]
    [InlineData("Style.Border.Top.Color", "Style.Border")]
    public void Bind_OverlappingCodeFirstPaths_RejectsSecondBinding(string first, string second)
    {
        var error = Assert.Throws<ArgumentException>(() => ReportBuilder.Create("Edges")
            .Detail(b => b.Line().Bind(first, "Fields.First").Bind(second, "Fields.Second")).Build());
        Assert.Contains(first, error.Message);
        Assert.Contains(second, error.Message);
    }

    [Fact]
    public void Edit_TransparentSide_CanSetOpacityWithoutChangingRgb()
    {
        var element = ElementViewModel.FromElement(new TextBoxElement { Expression = "1" });
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element));
        grid.Find("[data-expand='Style.Border']").Click();
        grid.Find("[data-expand='Style.Border.Top']").Click();
        grid.Find("[data-property='Style.Border.Top.Color'] input[type=color]").Change("#204060");
        grid.Find("[data-property='Style.Border.Top.Color'] input[type=number]").Change("255");
        Assert.Equal(new Color(32, 64, 96, 255), element.ToElement().Style.Border!.Top.Color);
        Assert.Equal(BorderSide.None, element.ToElement().Style.Border!.Left);
    }

    [Fact]
    public void Toggle_FontFlag_PreservesOtherFlags()
    {
        var style = Font.Default with { Style = FontStyle.Italic | FontStyle.Underline };
        var element = ElementViewModel.FromElement(new TextBoxElement
        {
            Expression = "1", Style = Style.Default with { Font = style }
        });
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element));
        grid.Find("[data-expand='Style.Font']").Click();
        var italic = grid.Find("[data-property='Style.Font.Style'] button[aria-label='Italic']");
        Assert.Equal("true", italic.GetAttribute("aria-pressed"));
        italic.Click();
        Assert.Equal(FontStyle.Underline, element.ToElement().Style.Font!.Style);
    }

    [Fact]
    public void Select_EnumDescription_StoresEnumValue()
    {
        var line = ElementViewModel.FromElement(new LineElement());
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, line));
        var select = grid.Find("[data-property=Direction] select");
        var diagonal = select.Children.Single(option => option.TextContent == "Top left to bottom right");
        select.Change(diagonal.GetAttribute("value"));
        Assert.Equal(LineDirection.TopLeftToBottomRight, ((LineElement)line.ToElement()).Direction);
    }

    [Fact]
    public void Select_HostOptionsForOneProperty_UsesTypedValueAndRetainsUnknownValue()
    {
        Services.AddOmniReportPropertyEditors(editors => editors.OptionsFor<LineElement, LineDirection>(line => line.Direction,
            _ => [new(LineDirection.BottomLeftToTopRight, "Rising diagonal")]));
        var line = ElementViewModel.FromElement(new LineElement());
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, line));
        var select = grid.Find("[data-property=Direction] select");
        Assert.Contains("Horizontal", select.QuerySelector("option[disabled]")!.TextContent);
        select.Change(select.Children.Single(option => option.TextContent == "Rising diagonal").GetAttribute("value"));
        Assert.Equal(LineDirection.BottomLeftToTopRight, ((LineElement)line.ToElement()).Direction);
    }

    [Fact]
    public void Clear_FreeTextSuggestions_RespectsModelNullability()
    {
        var box = ElementViewModel.FromElement(new TextBoxElement { Expression = "Fields.Amount" });
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, box));
        grid.Find("[data-property=Expression] input[list]").Change("");
        Assert.Equal(string.Empty, ((TextBoxElement)box.ToElement()).Expression);

        var matrix = ElementViewModel.FromElement(new TablixElement { DataSetName = "Sales" });
        var table = Render<PropertyGrid>(p => p.Add(x => x.Element, matrix));
        table.Find("[data-property=DataSetName] input[list]").Change("");
        Assert.Null(((TablixElement)matrix.ToElement()).DataSetName);
    }

    [Fact]
    public void GetOptions_MatrixWithImplicitChildDataSet_UsesMasterRelation()
    {
        var element = new ElementViewModel(DesignerElementKind.Tablix, "matrix");
        element.SetTablixMatrix(true);
        element.TablixMasterRelation = "StoreSales";
        DesignerDataSource[] sources = [
            new("Stores", [new DesignerField("Name", DesignerFieldType.Text)]),
            new("Sales", [new DesignerField("Amount", DesignerFieldType.Money)])];
        DesignerRelation[] relations = [new("StoreSales", "Stores", "Id", "Sales", "StoreId")];
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element).Add(x => x.DataSources, sources)
            .Add(x => x.MasterDataSet, "Stores").Add(x => x.Relations, relations));
        var fields = grid.Find("select[aria-label='Add row group field']").TextContent;
        Assert.Contains("Amount", fields);
        Assert.DoesNotContain("Name", fields);
    }

    [Fact]
    public void ChangeDataSet_MatrixWithExistingGroup_RefreshesSuggestionsAndKeepsExpressions()
    {
        var element = new ElementViewModel(DesignerElementKind.Tablix, "matrix");
        element.SetTablixMatrix(true);
        element.TablixDataSet = "Sales";
        element.TablixRowGroupsText = "Fields.Previous";
        DesignerDataSource[] sources = [
            new("Sales", [new DesignerField("Amount", DesignerFieldType.Money)]),
            new("Branches", [new DesignerField("Region", DesignerFieldType.Text)])];
        var grid = Render<PropertyGrid>(p => p.Add(x => x.Element, element).Add(x => x.DataSources, sources));
        const string picker = "select[aria-label='Add row group field']";
        Assert.Contains("Amount", grid.Find(picker).TextContent);
        grid.Find("input[aria-label='Table dataset']").Change("Branches");
        grid.WaitForAssertion(() => Assert.Contains("Region", grid.Find(picker).TextContent));
        Assert.DoesNotContain("Amount", grid.Find(picker).TextContent);
        Assert.Equal("Fields.Previous", element.TablixRowGroupsText);
        grid.Find(picker).Change("Region");
        Assert.Equal(new[] { "Fields.Previous", "Fields.Region" }, element.TablixRowGroupsText.Split('\n'));
    }
}
