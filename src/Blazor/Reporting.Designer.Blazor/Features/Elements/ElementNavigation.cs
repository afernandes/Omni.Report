using System.Collections.ObjectModel;
using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Elements;

/// <summary>Interactive navigation and the editable draft of an optional report action.</summary>
internal sealed class ElementNavigation : Notifying
{
    private string? _bookmark;
    public string? Bookmark { get => _bookmark; set => Set(ref _bookmark, value); }

    private string? _documentMapLabel;
    public string? DocumentMapLabel { get => _documentMapLabel; set => Set(ref _documentMapLabel, value); }

    private string? _toggleItemId;
    public string? ToggleItemId { get => _toggleItemId; set => Set(ref _toggleItemId, value); }

    private bool _initiallyHidden;
    public bool InitiallyHidden { get => _initiallyHidden; set => Set(ref _initiallyHidden, value); }

    private ActionKind _actionKind = ActionKind.Hyperlink;
    public ActionKind ActionKind { get => _actionKind; set => Set(ref _actionKind, value); }

    private bool _hasAction;
    public bool HasAction { get => _hasAction; set => Set(ref _hasAction, value); }

    private string? _hyperlink;
    public string? Hyperlink { get => _hyperlink; set => Set(ref _hyperlink, value); }

    private string? _bookmarkLinkId;
    public string? BookmarkLinkId { get => _bookmarkLinkId; set => Set(ref _bookmarkLinkId, value); }

    private string? _drillthroughReportName;
    public string? DrillthroughReportName { get => _drillthroughReportName; set => Set(ref _drillthroughReportName, value); }

    public ObservableCollection<DrillthroughParameterRule> DrillthroughParameters { get; } = new();

    public ElementAction? ToAction()
    {
        if (!HasAction) return null;
        return ActionKind switch
        {
            ActionKind.Hyperlink when !string.IsNullOrWhiteSpace(Hyperlink) =>
                new ElementAction(ActionKind.Hyperlink, Hyperlink: Hyperlink),
            ActionKind.BookmarkLink when !string.IsNullOrWhiteSpace(BookmarkLinkId) =>
                new ElementAction(ActionKind.BookmarkLink, BookmarkId: BookmarkLinkId),
            ActionKind.DrillthroughReport when !string.IsNullOrWhiteSpace(DrillthroughReportName) =>
                new ElementAction(ActionKind.DrillthroughReport,
                    DrillthroughReportName: DrillthroughReportName,
                    DrillthroughParameters: new EquatableArray<DrillthroughParameter>(
                        DrillthroughParameters.Select(parameter => parameter.ToCoreParameter()))),
            _ => null
        };
    }

    public void LoadFrom(ReportElement element)
    {
        Bookmark = element.Bookmark;
        DocumentMapLabel = element.DocumentMapLabel;
        ToggleItemId = element.ToggleItemId;
        InitiallyHidden = element.InitiallyHidden;
        var action = element.Action;
        HasAction = action is not null;
        ActionKind = action?.Kind ?? ActionKind.Hyperlink;
        Hyperlink = action?.Hyperlink;
        BookmarkLinkId = action?.BookmarkId;
        DrillthroughReportName = action?.DrillthroughReportName;
        if (action is null) return;
        foreach (var parameter in action.DrillthroughParameters)
        {
            DrillthroughParameters.Add(DrillthroughParameterRule.From(parameter));
        }
    }

    public void CopyTo(ElementNavigation target)
    {
        // Preserve inactive fields as well. Rebuilding from ToAction would lose the unchecked draft.
        target.Bookmark = Bookmark;
        target.DocumentMapLabel = DocumentMapLabel;
        target.ToggleItemId = ToggleItemId;
        target.InitiallyHidden = InitiallyHidden;
        target.HasAction = HasAction;
        target.ActionKind = ActionKind;
        target.Hyperlink = Hyperlink;
        target.BookmarkLinkId = BookmarkLinkId;
        target.DrillthroughReportName = DrillthroughReportName;
        foreach (var parameter in DrillthroughParameters)
        {
            target.DrillthroughParameters.Add(new DrillthroughParameterRule
            {
                Name = parameter.Name,
                Value = parameter.Value,
                Omit = parameter.Omit
            });
        }
    }
}
