using System.Text;
using System.Xml;

namespace Reporting.DataSources.Xml;

// Collects one record at a time. Attributes use @, paths are relative to the selected element.
internal sealed class XmlRow(int depth)
{
    private readonly Dictionary<string, string?> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _occurrences = new(StringComparer.Ordinal);
    private readonly StringBuilder _text = new();
    private readonly string[] _paths = new string[64];
    private int _leaf = -1;
    private int _characters;

    internal int Depth => depth;
    internal IReadOnlyDictionary<string, string?> Values => _values;

    internal void Start(XmlReader reader, string name)
    {
        var level = reader.Depth;
        var path = "";
        if (level > depth)
        {
            var parent = _paths[level - 1];
            path = parent.Length == 0 ? name : parent + "/" + name;
            var count = _occurrences.GetValueOrDefault(path) + 1;
            _occurrences[path] = count;
            if (count > 1) path += $"[{count}]";
            if (_occurrences.Count > 1024 || path.Length > 8192)
                throw new InvalidDataException("XML record is too complex. Select a child collection.");
        }
        _paths[level] = path;
        _leaf = level;
        _text.Clear();
        if (reader.AttributeCount > 512) throw new InvalidDataException("Too many XML attributes.");
        if (reader.MoveToFirstAttribute())
        {
            do
            {
                if (reader.NamespaceURI == "http://www.w3.org/2000/xmlns/") continue;
                var key = (path.Length == 0 ? "@" : path + "/@") + XmlInput.Name(reader);
                Store(key, reader.Value);
            } while (reader.MoveToNextAttribute());
            reader.MoveToElement();
        }
        if (reader.IsEmptyElement) End(level);
    }

    internal void Text(XmlReader reader)
    {
        if (_leaf < 0) return;
        if (reader.Value.Length + _text.Length > 1048576) throw new InvalidDataException("XML value exceeds the limit.");
        _text.Append(reader.Value);
    }

    internal void End(int level)
    {
        if (_leaf != level) return;
        var path = _paths[level];
        var value = _text.ToString().Trim();
        if (path.Length != 0 || value.Length > 0) Store(path.Length == 0 ? "#text" : path, value);
        _leaf = -1;
    }

    private void Store(string key, string value)
    {
        _characters += value.Length;
        if (_characters > 1048576 || _values.Count >= 512) throw new InvalidDataException("XML record exceeds the limit.");
        _values.Add(key, value.Length == 0 ? null : value);
    }
}
