using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Samples.ExpiryBadge;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class ElementCommonStateTests
{
    [Theory]
    [MemberData(nameof(ElementFacetCoverageTests.AllKinds), MemberType = typeof(ElementFacetCoverageTests))]
    public void FromElement_CommonValuesAcrossFamilies_PreservesBindingsAndNavigation(DesignerElementKind kind)
    {
        var item = new ElementViewModel(kind, "item")
        {
            Bounds = new(2.Mm(), 4.Mm(), 36.Mm(), 9.Mm()),
            Name = "Amount",
            IsVisible = false,
            Bookmark = "amount",
            DocumentMapLabel = "Invoice",
            ToggleItemId = "details",
            InitiallyHidden = true,
            HasAction = true,
            ActionKind = ActionKind.DrillthroughReport,
            DrillthroughReportName = "InvoiceDetails"
        };
        item.SetPropertyExpression("Bounds.X", "Fields.Offset");
        item.SetPropertyExpression("Visible", "Fields.Enabled");
        item.DrillthroughParameters.Add(new() { Name = "Id", Value = "Fields.Id" });

        var saved = item.ToElement();
        var restored = ElementViewModel.FromElement(saved);
        var copy = restored.Clone();
        var result = copy.ToElement();

        Assert.NotEqual(item.Id, result.Id);
        Assert.Equal(item.Bounds, result.Bounds);
        Assert.Equal(item.Name, result.Name);
        Assert.False(result.Visible);
        Assert.Equal(item.Bookmark, result.Bookmark);
        Assert.Equal(item.DocumentMapLabel, result.DocumentMapLabel);
        Assert.Equal(item.ToggleItemId, result.ToggleItemId);
        Assert.True(result.InitiallyHidden);
        Assert.Equal(saved.Action, result.Action);
        Assert.Equal("InvoiceDetails", result.Action?.DrillthroughReportName);
        Assert.Equal("Fields.Offset", result.PropertyExpressions["Bounds.X"]);
        Assert.Equal("Fields.Enabled", result.PropertyExpressions["Visible"]);

        copy.SetPropertyExpression("Bounds.X", null);
        copy.DrillthroughParameters[0].Value = "Fields.OtherId";
        Assert.Equal("Fields.Offset", restored.GetPropertyExpression("Bounds.X"));
        Assert.Equal("Fields.Id", restored.DrillthroughParameters[0].Value);
        Assert.Equal("Fields.Offset", result.PropertyExpressions["Bounds.X"]);
    }

    [Fact]
    public void Clone_EditorState_CopiesLockButLeavesSelectionAndNotificationsIndependent()
    {
        var original = new ElementViewModel(DesignerElementKind.Label, "title")
        {
            IsLocked = true,
            IsSelected = true,
            Hyperlink = "https://example.org",
            HasAction = false
        };
        var originalChanges = 0;
        original.Changed += () => originalChanges++;
        var copy = original.Clone();
        Assert.True(copy.IsLocked);
        Assert.False(copy.IsSelected);
        Assert.Null(copy.ToElement().Action);

        var copyChanges = 0;
        copy.Changed += () => copyChanges++;
        copy.HasAction = true;
        copy.IsLocked = false;
        copy.IsLocked = false;
        copy.BackgroundColor = Color.Red;
        copy.SetPropertyExpression("Visible", "Fields.Show");
        Assert.Equal(4, copyChanges);
        Assert.Equal(0, originalChanges);
        Assert.Equal(original.Hyperlink, copy.ToElement().Action?.Hyperlink);
        Assert.True(original.IsLocked);
        Assert.Null(original.GetPropertyExpression("Visible"));
    }

    [Fact]
    public void LoadFrom_SecondDefinition_ClearsOldActionAndExpressionsWithoutLosingEditorState()
    {
        var item = new ElementViewModel(DesignerElementKind.Label, "caption")
        {
            IsSelected = true,
            IsLocked = true,
            HasAction = true,
            Hyperlink = "https://example.org"
        };
        item.DrillthroughParameters.Add(new() { Name = "Id", Value = "Fields.Id" });
        item.SetPropertyExpression("Bounds.X", "Fields.X");
        item.LoadFrom(new LabelElement { Id = item.Id, Text = "Caption", Style = new Style(BasedOn: "Body") });
        Assert.Null(item.Hyperlink);
        Assert.False(item.HasAction);
        Assert.Empty(item.DrillthroughParameters);
        Assert.Empty(item.PropertyExpressions);
        Assert.True(item.IsSelected);
        Assert.True(item.IsLocked);
        Assert.Null(item.ToElement().Style.Font);
        Assert.Null(item.ToElement().Style.ForeColor);
    }

    [Fact]
    public void History_MoveAndResizeExternalComponent_RestoresIndependentDimensions()
    {
        var original = new ExpiryBadgeElement { Bounds = new(4.Mm(), 7.Mm(), 20.Mm(), 8.Mm()) };
        var item = ElementViewModel.FromElement(original);
        var history = new CommandHistory();
        history.Push(new MoveElementCommand(item, 12.Mm(), 16.Mm()));
        var moved = item.Bounds;
        history.Push(new ResizeElementCommand(item, 50.Mm(), 25.Mm()));
        var resized = item.Bounds;

        Assert.True(history.Undo());
        Assert.Equal(moved, item.Bounds);
        Assert.True(history.Undo());
        Assert.Equal(original.Bounds, item.Bounds);
        Assert.True(history.Redo());
        Assert.True(history.Redo());
        Assert.Equal(resized, Assert.IsType<ExpiryBadgeElement>(item.ToElement()).Bounds);
        Assert.Equal(new Rectangle(12.Mm(), 16.Mm(), 50.Mm(), 25.Mm()), resized);
    }
}
