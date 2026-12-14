using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.PropertyEditing.Sections;

public partial class TablixPropertySection
{
    private readonly string _fieldsId = $"tablix-fields-{Guid.NewGuid():N}";

    private IEnumerable<DesignerRelation> MatrixRelations => Context.Relations
        .Where(r => string.Equals(r.ParentSource, Context.MasterDataSet, StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrWhiteSpace(Context.Element.TablixDataSet) ||
             string.Equals(r.ChildSource, Context.Element.TablixDataSet, StringComparison.OrdinalIgnoreCase)))
        .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Parses a Tablix column-weight input. <c>type="number"</c> always posts an
    /// invariant (dot-decimal) string; blank or non-positive means "equal share" (weight 0).</summary>
    private static double ParseWeight(string? raw)
        => double.TryParse(raw, System.Globalization.NumberStyles.Any,
               System.Globalization.CultureInfo.InvariantCulture, out var w) && w > 0 ? w : 0;

    private void AddGroupField(ChangeEventArgs args, bool row)
    {
        if (args.Value is not string field || !Context.Options.Fields.Contains(field)) return;
        var element = Context.Element;
        var previous = row ? element.TablixRowGroupsText : element.TablixColumnGroupsText;
        var expression = $"Fields.{field}";
        var updated = string.IsNullOrWhiteSpace(previous) ? expression : $"{previous}\n{expression}";
        if (row) element.TablixRowGroupsText = updated;
        else element.TablixColumnGroupsText = updated;
    }
}
