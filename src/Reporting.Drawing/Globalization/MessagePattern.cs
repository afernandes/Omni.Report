using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Reporting.Globalization;

/// <summary>Validates numbered placeholders without interpreting report expressions or script source.</summary>
internal sealed partial class MessagePattern
{
    [GeneratedRegex(@"\{\{|\}\}|\{([0-9]{1,2})(?::([a-zA-Z][0-9]{0,2}|[a-zA-Z /:.,_-]{1,40}))?\}|[{}]")]
    private static partial Regex Parts();

    internal static int ArgumentCount(string pattern)
    {
        int count = 0;
        foreach (Match match in Parts().Matches(pattern))
        {
            if (match.Groups[1].Success)
                count = Math.Max(count, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) + 1);
        }
        return count;
    }

    internal static bool Compatible(string original, string translation)
    {
        static string[]? Tokens(string text)
        {
            List<string> tokens = [];
            foreach (Match part in Parts().Matches(text))
            {
                if (part.Length == 1) return null;
                if (part.Groups[1].Success)
                {
                    if (int.Parse(part.Groups[1].Value, CultureInfo.InvariantCulture) >= 64) return null;
                    tokens.Add(part.Value);
                }
            }
            tokens.Sort(StringComparer.Ordinal);
            return tokens.ToArray();
        }
        return Tokens(original) is { } expected && Tokens(translation) is { } actual && expected.SequenceEqual(actual);
    }

    private readonly (int Start, int Length, int Index, string? Format)[] _parts;
    internal string Source { get; }

    // Compile only the placeholder structure. Values and culture are supplied for each row.
    internal MessagePattern(string source)
    {
        Source = source;
        List<(int, int, int, string?)> parts = [];
        foreach (Match part in Parts().Matches(source))
        {
            if (part.Length == 1) throw new FormatException("Invalid translation placeholder.");
            int index = part.Groups[1].Success
                ? int.Parse(part.Groups[1].ValueSpan, CultureInfo.InvariantCulture) : -1;
            parts.Add((part.Index, part.Length, index, part.Groups[2].Success ? part.Groups[2].Value : null));
        }
        _parts = parts.ToArray();
    }

    internal string Render(CultureInfo culture, object?[] values)
    {
        if (_parts.Length == 0) return Source;
        var output = new StringBuilder();
        int offset = 0;
        foreach (var (start, length, index, format) in _parts)
        {
            output.Append(Source, offset, start - offset);
            if (index < 0)
            {
                output.Append(Source[start]);
            }
            else
            {
                if (index >= values.Length) throw new FormatException("Missing translation argument.");
                output.Append(values[index] is IFormattable value
                    ? value.ToString(format, culture) : Convert.ToString(values[index], culture));
            }
            if (output.Length > 65536) throw new FormatException("Translated message exceeds the size limit.");
            offset = start + length;
        }
        if (Source.Length - offset > 65536 - output.Length)
        {
            throw new FormatException("Translated message exceeds the size limit.");
        }
        return output.Append(Source, offset, Source.Length - offset).ToString();
    }
}
