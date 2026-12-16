namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>One Tablix column in the designer editor — a header label + a per-row detail
/// expression + an optional relative width (weight). A width of <c>0</c> means "equal share";
/// when at least one column has a positive weight, the renderer distributes width proportionally.</summary>
public sealed record TablixColumnView(string Header, string Expression, double Width = 0)
{
    /// <summary>Whether the column has an editable header anchor.</summary>
    public bool CanEditHeader { get; init; } = true;

    /// <summary>Whether the column has an editable detail expression anchor.</summary>
    public bool CanEditExpression { get; init; } = true;
}
