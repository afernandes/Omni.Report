using System.Text.RegularExpressions;

namespace Reporting.DataSources;

/// <summary>Prefix-independent paths. Expanded element names use escaped namespace URIs.
/// Paths identify exact nodes, never executable XPath expressions.</summary>
public static partial class XmlSourcePath
{
    /// <summary>Builds a path for elements sharing one namespace. Unprefixed attributes have no namespace.</summary>
    public static string Create(string path, string namespaceUri = "")
        => string.Join("/", path.Split('/').Select(part => part.Length == 0 || part.StartsWith('@') || part == "#text"
            ? part : Name(part, namespaceUri)));

    /// <summary>Creates one qualified name, including the namespace of a qualified attribute.</summary>
    public static string Name(string localName, string namespaceUri)
        => namespaceUri.Length == 0 ? localName : $"{{{Uri.EscapeDataString(namespaceUri)}}}{localName}";

    /// <summary>Collects the namespaces used in selectors and column paths for display.</summary>
    public static string[] Namespaces(IEnumerable<string> paths) => paths
        .SelectMany(path => NamespaceToken().Matches(path).Select(match => Uri.UnescapeDataString(match.Groups[1].Value)))
        .Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>Formats compact paths. Assigns display prefixes when more than one namespace is present.</summary>
    public static string Display(string path, string[] namespaces)
        => NamespaceToken().Replace(path, match => namespaces.Length < 2 ? ""
            : $"ns{Array.IndexOf(namespaces, Uri.UnescapeDataString(match.Groups[1].Value)) + 1}:");

    [GeneratedRegex(@"\{([^{}]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex NamespaceToken();
}
