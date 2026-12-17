using Reporting.Designer.Blazor.Components;
using Reporting.Elements;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class RichTextDraftTests
{
    [Fact]
    public void Build_StyledFieldAndBookmarkLink_PreservesOverridesAndActionsAfterReopening()
    {
        var style = new Style(Font: new Font("Arial", 14, FontStyle.Bold),
            ForeColor: Color.Blue, BackgroundColor: Color.White, Format: "C2");
        var field = new TextRun("Fields.Amount", style, ElementAction.ToUrl("https://example.org/order"))
        {
            Kind = TextRunKind.Expression,
            Bookmark = "amount"
        };
        var link = new TextRun("Back", null, ElementAction.ToBookmark("amount")) { Kind = TextRunKind.Literal };
        var draft = new RichTextDraft(new TextBoxElement { Expression = "", TextRuns = new([field, link]) });

        var paragraph = Assert.Single(draft.Build(draft.Blocks, Font.Default));
        Assert.Equal(field, paragraph.Runs[0]);
        Assert.Equal(link, paragraph.Runs[1]);
        var reopened = new RichTextDraft(new TextBoxElement { Expression = "", Paragraphs = new([paragraph]) });
        Assert.Equal(paragraph, Assert.Single(reopened.Build(reopened.Blocks, Font.Default)));
    }

    [Fact]
    public void Build_PastedRunsWithPartialStyles_InheritsMissingFontPropertiesOnly()
    {
        var draft = new RichTextDraft(new TextBoxElement { Expression = "" });
        Assert.Empty(Assert.Single(draft.Blocks).Runs);
        var basis = new Font("Arial", 12, FontStyle.Italic);
        var block = new RichParagraph([
            new RichRun(-1, "Price", false, null, new RichStyle(Size: 16)),
            new RichRun(99, "Fields.Price", true, "N2", new RichStyle(Family: "Georgia")),
            new RichRun(-1, "!", false, null, new RichStyle(Flags: (int)FontStyle.Bold))
        ], Align: "999");

        var result = Assert.Single(draft.Build([block], basis));
        Assert.Null(result.HorizontalAlignment);
        Assert.Equal(new Font("Arial", 16, FontStyle.Italic), result.Runs[0].Style?.Font);
        Assert.Equal(new Font("Georgia", 12, FontStyle.Italic), result.Runs[1].Style?.Font);
        Assert.Equal("N2", result.Runs[1].Style?.Format);
        Assert.Equal(new Font("Arial", 12, FontStyle.Bold), result.Runs[2].Style?.Font);
    }

    [Fact]
    public void Build_InvalidDraftOrUnsupportedAction_RejectsInvalidContent()
    {
        var draft = new RichTextDraft(new TextBoxElement { Expression = "Fields.Total" });
        var block = Assert.Single(draft.Blocks);
        var run = Assert.Single(block.Runs);
        Assert.True(run.Expression);
        Assert.Throws<InvalidDataException>(() => draft.Build([], Font.Default));
        block.Runs[0] = run with { Style = new RichStyle(Action: new RichAction("Unknown", "", [])) };
        Assert.Throws<InvalidDataException>(() => draft.Build([block], Font.Default));
    }
}
