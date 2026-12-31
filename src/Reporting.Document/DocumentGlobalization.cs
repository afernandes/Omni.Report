using System.Globalization;
using System.Text.Json.Serialization;
using Reporting.Globalization;

namespace Reporting.Layout;

/// <summary>Culture identifiers captured at preparation time. No translation resources or callbacks.</summary>
public sealed record DocumentGlobalization
{
    /// <summary>Validated culture identifiers of the prepared document.</summary>
    public DocumentGlobalization(string language, string formatCulture)
    {
        Language = Validate(language);
        FormatCulture = Validate(formatCulture);
    }

    /// <summary>Requested content language. Empty denotes the original wording without a declared language.</summary>
    [JsonInclude]
    public string Language { get; private init; }

    /// <summary>Effective formatting culture. Empty denotes invariant formatting.</summary>
    [JsonInclude]
    public string FormatCulture { get; private init; }

    /// <summary>Validated culture identifiers of the prepared document.</summary>
    public static DocumentGlobalization FromMessages(ReportMessages messages, CultureInfo? original = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        return new(messages.Language.Length == 0 ? original?.Name ?? "" : messages.Language, messages.Culture.Name);
    }

    private static string Validate(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0) return name;
        if (name.Length > 85 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
        {
            throw new ArgumentException("Invalid document culture identifier.", nameof(name));
        }
        return CultureInfo.GetCultureInfo(name, predefinedOnly: true).Name;
    }
}
