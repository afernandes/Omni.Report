using Reporting.Designer.Blazor.Services;
using Reporting.Metadata;

namespace Reporting.Designer.Blazor.PropertyEditing.Search;

internal static class PropertySearchCatalog
{
    internal const string Prefix = "property:";

    internal static IReadOnlyList<DesignerCommand> Build(Type owner, IReadOnlyList<PropertySearchRow> rows,
        Func<string, string> translate)
    {
        var results = new List<DesignerCommand>();
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var ancestors = new HashSet<Type>();
        foreach (var row in rows)
        {
            var title = row.Category.Length == 0 || row.Category == row.Label ||
                row.Label.StartsWith(row.Category + " › ", StringComparison.Ordinal)
                ? row.Label : $"{row.Category} › {row.Label}";
            Add(row.Path, title, row.HasMembers);
        }
        return results;

        void Add(string path, string title, bool expand)
        {
            if (!paths.Add(path)) return;
            results.Add(new DesignerCommand(Prefix + path, title, "Properties", "list-tree"));
            if (!expand) return;
            var type = PropertyGridDescriptors.ForPath(owner, path).Type;
            if (ReportCompoundAttribute.For(type) is not { } compound || !ancestors.Add(type)) return;
            foreach (var name in compound.Members)
            {
                var member = PropertyGridDescriptors.ForPath(owner, $"{path}.{name}");
                Add(member.Path, $"{title} › {translate(member.Label)}", true);
            }
            ancestors.Remove(type);
        }
    }
}
