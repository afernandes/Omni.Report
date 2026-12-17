using Reporting.Elements;

namespace Reporting.Designer.Blazor.Components;

internal sealed record RichAction(string Kind, string Target, DrillthroughParameter[] Parameters)
{
    internal static RichAction? From(ElementAction? action) => action is null ? null :
        new(action.Kind.ToString(), action.Hyperlink ?? action.BookmarkId ?? action.DrillthroughReportName ?? "",
            action.DrillthroughParameters.ToArray());

    internal ElementAction Build() => Kind switch
    {
        nameof(ActionKind.Hyperlink) => ElementAction.ToUrl(Target),
        nameof(ActionKind.BookmarkLink) => ElementAction.ToBookmark(Target),
        nameof(ActionKind.DrillthroughReport) => ElementAction.ToDrillthrough(Target, Parameters),
        _ => throw new InvalidDataException()
    };
}
