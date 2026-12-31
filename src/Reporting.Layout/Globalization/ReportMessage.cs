using Reporting.Expressions;

namespace Reporting.Layout;

/// <summary>A discoverable message with the same placeholder rules used during pagination.</summary>
public sealed record ReportMessage(string Key, string Original, bool IsTemplate = false, bool IsPattern = false,
    bool IsComponentPattern = false)
{
    /// <summary>Checks placeholder identity, multiplicity and formatting without evaluating expressions.</summary>
    public bool Accepts(string text) => IsPattern || IsComponentPattern ? Globalization.ReportMessages.IsCompatible(Original, text) : !IsTemplate ||
        (Tokens(Original) is { } source && Tokens(text) is { } target && source.SequenceEqual(target));

    internal static bool IsTranslatable(string text) =>
        TemplateRenderer.HasPlaceholders(text) && Tokens(text) is { Length: > 0 };

    // Compare complete placeholders, including format and multiplicity, using the engine's grammar.
    // A top-level Code call is executable even when its arguments contain braces.
    private static string[]? Tokens(string template)
    {
        List<string> tokens = [];
        bool executable = false;
        try
        {
            TemplateRenderer.VisitPlaceholders(template, (start, length, format) =>
            {
                if (start == 0) executable = true;
                else tokens.Add(template.Substring(start - 1, length + 2 + (format is null ? 0 : format.Length + 1)));
            });
        }
        catch (FormatException) { return null; }
        tokens.Sort(StringComparer.Ordinal);
        return executable ? null : tokens.ToArray();
    }
}
