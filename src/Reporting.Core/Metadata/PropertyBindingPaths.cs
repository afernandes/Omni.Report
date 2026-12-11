namespace Reporting.Metadata;

/// <summary>Identifies ambiguous expressions targeting both an object and a member of that object.</summary>
public static class PropertyBindingPaths
{
    /// <summary>Finds an existing ancestor or descendant binding. Replacing the same path is permitted.</summary>
    public static string? FindConflict(IEnumerable<string> paths, string candidate) =>
        paths.Where(path => IsAncestor(path, candidate) || IsAncestor(candidate, path))
            .Order(StringComparer.Ordinal).FirstOrDefault();

    private static bool IsAncestor(string parent, string child) =>
        child.Length > parent.Length && child[parent.Length] == '.' && child.StartsWith(parent, StringComparison.Ordinal);
}
