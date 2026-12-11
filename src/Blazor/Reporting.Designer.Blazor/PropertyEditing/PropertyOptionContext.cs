using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.PropertyEditing;

/// <summary>The current report object and schema available while editing a literal value.</summary>
public sealed record PropertyOptionContext(ReportElement Model, IReadOnlyList<DesignerDataSource> DataSources, string? DataSetName)
{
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
