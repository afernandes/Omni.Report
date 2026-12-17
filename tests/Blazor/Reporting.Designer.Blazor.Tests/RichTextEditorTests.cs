using Bunit;
using Reporting.Designer.Blazor.ComponentEditing;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class RichTextEditorTests : BunitContext
{
    private readonly DesignerState _state = new();
    private readonly ElementViewModel _item = new(DesignerElementKind.TextBox, "test")
    {
        Width = Unit.FromMm(90),
        Height = Unit.FromMm(25),
        Expression = "Total {{USD}} {Fields.Total:C2} on {Parameters.Date:dd/MM/yyyy}"
    };

    public RichTextEditorTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Invoice"));
        _state.Report.FindBand(DesignerBandKind.Detail)!.AddElement(_item);
    }

    [Fact]
    public void DoubleClick_TextBox_CancelsWithoutChangingHistory()
    {
        var original = _item.ToElement();
        var designer = Render<ReportDesigner>(p => p.Add(c => c.InitialState, _state));
        designer.Find(".el").DoubleClick();
        Assert.Single(designer.FindAll(".rich-editor"));
        designer.Find(".dlg-overlay").KeyDown("Escape");
        Assert.Empty(designer.FindAll(".rich-editor"));
        Assert.Equal(original, _item.ToElement());
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void PropertyGrid_FormattedContent_OpensVisualEditorInsteadOfFieldPicker()
    {
        _item.Content.Expression = "";
        _item.Content.Paragraphs = new([new TextParagraph(new([new TextRun("Invoice")]))]);
        _state.SelectedElement = _item;
        var designer = Render<ReportDesigner>(p => p.Add(c => c.InitialState, _state));
        designer.Find(".right-panel .formatted-content").Click();
        Assert.Single(designer.FindAll(".rich-editor"));
    }

    [Fact]
    public void Build_RunWithActionAndBindings_RetainsMetadataOnlyOnSelectedText()
    {
        var draft = new RichTextDraft((TextBoxElement)_item.ToElement());
        var runs = draft.Blocks[0].Runs;
        runs[1] = runs[1] with
        {
            Style = runs[1].Style with
            {
                Bindings = new() { ["Style.ForeColor"] = "Fields.Color" },
                Bookmark = "amount",
                Action = new RichAction("DrillthroughReport", "Invoice", [new("Id", "Fields.Id")])
            }
        };
        var paragraphs = draft.Build(draft.Blocks, Font.Default);
        var restored = new RichTextDraft(new TextBoxElement { Expression = "", Bounds = Rectangle.Empty, Paragraphs = new(paragraphs) });
        var parts = restored.Blocks[0].Runs;
        Assert.Null(parts[0].Style.Action);
        Assert.Null(parts[2].Style.Bookmark);
        Assert.Equal("Fields.Color", parts[1].Style.Bindings!["Style.ForeColor"]);
        Assert.Equal("amount", parts[1].Style.Bookmark);
        Assert.Equal("Fields.Id", Assert.Single(parts[1].Style.Action!.Parameters).Value);
        Assert.Equal(paragraphs, restored.Build(restored.Blocks, Font.Default));
    }

    [Fact]
    public void Build_Template_PreservesEscapedBracesAndFieldFormats()
    {
        var draft = new RichTextDraft((TextBoxElement)_item.ToElement());
        var runs = Assert.Single(draft.Build(draft.Blocks, Font.Default)).Runs;
        Assert.Equal(4, runs.Count);
        Assert.Equal("Total {USD} ", runs[0].Value);
        Assert.Equal(TextRunKind.Literal, runs[0].Kind);
        Assert.Equal(TextRunKind.Expression, runs[1].Kind);
        Assert.Equal("Fields.Total", runs[1].Value);
        Assert.Equal("C2", runs[1].Style?.Format);
        Assert.Equal(" on ", runs[2].Value);
        Assert.Equal("dd/MM/yyyy", runs[3].Style?.Format);
    }

    [Fact]
    public void Commit_FormattedParagraphs_UsesOneUndoAndRestoresTemplate()
    {
        var original = _item.ToElement();
        var session = new ComponentEditSession(_state.ActiveTab, _item, typeof(RichTextEditor), null);
        var draft = new RichTextDraft((TextBoxElement)original);
        var paragraph = draft.Blocks[0] with { Align = "Right", Marker = "•", Indent = 3 };
        var run = paragraph.Runs[1];
        paragraph.Runs[1] = run with { Style = run.Style with { Added = (int)FontStyle.Bold } };
        session.Draft.Content.Expression = "";
        session.Draft.Content.Paragraphs = new(draft.Build([paragraph, new RichParagraph([])], Font.Default));
        Assert.Null(session.Commit(_state.ActiveTab));
        var edited = Assert.IsType<TextBoxElement>(_item.ToElement());
        Assert.Equal(2, edited.Paragraphs.Count);
        Assert.Equal(HorizontalAlignment.Right, edited.Paragraphs[0].HorizontalAlignment);
        Assert.Equal(FontStyle.Bold, edited.Paragraphs[0].Runs[1].AddStyle);
        var reopened = new RichTextDraft(edited);
        Assert.Equal(edited.Paragraphs.ToArray(), reopened.Build(reopened.Blocks, Font.Default));
        _state.History.Undo();
        Assert.Equal(original, _item.ToElement());
        Assert.False(_state.History.CanUndo);
        _state.History.Redo();
        Assert.Equal(edited, _item.ToElement());
    }

    [Fact]
    public void Render_StyledParagraph_ShowsMarkerFieldFormatAndCombinedDecorations()
    {
        var style = new Style(Font: new Font("DejaVu Sans", 15,
            FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout),
            ForeColor: Color.Red, BackgroundColor: Color.White, Format: "C2");
        var field = new TextRun("Fields.Total", style) { Kind = TextRunKind.Expression };
        _item.Content.Expression = "";
        _item.Content.Paragraphs = new([new TextParagraph(new([field]), HorizontalAlignment.Right, ListMarker: "•")]);

        var preview = Render<RichTextPreview>(p => p.Add(c => c.Item, _item));
        var spans = preview.FindAll("span");
        Assert.Equal("•", spans[0].TextContent.Trim());
        Assert.Equal("{Fields.Total:C2}", spans[1].TextContent);
        var css = spans[1].GetAttribute("style");
        Assert.Contains("DejaVu Sans", css);
        Assert.Contains("font-weight:bold", css);
        Assert.Contains("font-style:italic", css);
        Assert.Contains("underline line-through", css);
    }
}
