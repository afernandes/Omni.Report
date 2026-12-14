using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.PropertyEditing;

/// <summary>The current report object and schema available while editing a literal value.</summary>
public sealed record PropertyOptionContext(ReportElement Model, IReadOnlyList<DesignerDataSource> DataSources, string? DataSetName)
{
    internal static PropertyOptionContext ForElement(ReportElement model, IReadOnlyList<DesignerDataSource> sources,
        string? fieldSource, string? master, IEnumerable<DesignerRelation>? relations)
    {
        if (model is TablixElement table)
        {
            var child = string.IsNullOrWhiteSpace(table.MasterRelation) ? null : relations?.FirstOrDefault(relation =>
                string.Equals(relation.ParentSource, master, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(relation.Name, table.MasterRelation, StringComparison.OrdinalIgnoreCase))?.ChildSource;
            fieldSource = table.DataSetName ?? child ?? master ?? sources.FirstOrDefault()?.Name;
        }
        return new(model, sources, fieldSource);
    }

    /// <summary>Fields available in the chosen source, including calculated fields.</summary>
    public IEnumerable<string> Fields
    {
        get
        {
            var source = string.IsNullOrWhiteSpace(DataSetName) && DataSources.Count == 1
                ? DataSources[0] : DataSources.FirstOrDefault(item => string.Equals(item.Name, DataSetName, StringComparison.OrdinalIgnoreCase));
            return source is null ? [] : source.Fields.Select(field => field.Name)
                .Concat(source.CalculatedFields.Select(field => field.Name)).Distinct(StringComparer.OrdinalIgnoreCase);
        }
    }
}
