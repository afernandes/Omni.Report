using System.Xml;

namespace Reporting.DataSources.Xml;

internal static class XmlInput
{
    internal static XmlReaderSettings Settings(bool async, long maxCharacters) => new()
    {
        Async = async,
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = maxCharacters,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        CloseInput = false
    };

    internal static string Name(XmlReader reader)
    {
        if (reader.Depth >= 64 || reader.LocalName.Length > 256 || reader.NamespaceURI.Length > 512
            || reader.NamespaceURI.Contains('}'))
        {
            throw new InvalidDataException("XML hierarchy or name exceeds the limit.");
        }
        return XmlSourcePath.Name(reader.LocalName, reader.NamespaceURI);
    }

    internal static async Task<string[]> DiscoverAsync(MemoryStream buffer, CancellationToken token)
    {
        using var reader = XmlReader.Create(buffer, Settings(true, Math.Max(1, buffer.Length)));
        var stack = new string[64];
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var groups = new HashSet<string>(StringComparer.Ordinal);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            token.ThrowIfCancellationRequested();
            if (reader.NodeType != XmlNodeType.Element) continue;
            var name = Name(reader);
            if (reader.Depth > 0) groups.Add(stack[reader.Depth - 1]);
            var path = reader.Depth == 0 ? name : stack[reader.Depth - 1] + "/" + name;
            if (path.Length > 8192 || reader.AttributeCount > 512)
                throw new InvalidDataException("XML path or attribute count exceeds the limit.");
            stack[reader.Depth] = path;
            counts[path] = counts.GetValueOrDefault(path) + 1;
            if (counts.Count > 1024) throw new InvalidDataException("Too many XML paths.");
            if (reader.HasAttributes || reader.Depth == 0) groups.Add(path);
        }
        buffer.Position = 0;
        return counts.Keys.Where(path => groups.Contains(path) || counts[path] > 1)
            .OrderByDescending(path => counts[path] > 1 && groups.Contains(path))
            .ThenByDescending(path => counts[path] > 1)
            .ThenBy(path => path.Length).ToArray();
    }
}
