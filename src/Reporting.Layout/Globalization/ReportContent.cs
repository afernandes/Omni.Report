using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Globalization;

namespace Reporting.Layout;

/// <summary>Projects display properties without mutating the authoring model, data or parameter names.</summary>
public static class ReportContent
{
    /// <summary>Resolves the translatable properties of one definition before measuring it.</summary>
    public static ReportDefinition Localize(this ReportDefinition source, ReportLanguage language)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(language);
        return Localize(source, source.BindMessages(language));
    }

    /// <summary>Creates the execution context shared by display properties, Tr and registered functions.</summary>
    public static ReportMessages BindMessages(this ReportDefinition source, ReportLanguage? language) =>
        language?.Bind(source.Translations, source.ResolveCulture(), source.Messages) ??
        ReportMessages.Original(source.Translations, source.ResolveCulture(), source.Messages);

    internal static ReportDefinition Localize(ReportDefinition source, ReportMessages messages)
    {
        return Project(source, message => messages.Text(message.Key, message.Original, message.Accepts));
    }

    /// <summary>Lists document keys without evaluating scripts or contacting external providers.</summary>
    public static IReadOnlyList<ReportMessage> DiscoverMessages(this ReportDefinition source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new Dictionary<string, ReportMessage>(StringComparer.Ordinal);
        Project(source, message =>
        {
            result.TryAdd(message.Key, message);
            return message.Original;
        });
        foreach (var (key, original) in source.Messages)
            result.TryAdd(key, new ReportMessage(key, original, IsPattern: true));
        return result.Values.ToArray();
    }

    /// <summary>Lists all display messages of a component and its children.</summary>
    public static IReadOnlyList<ReportMessage> DiscoverMessages(this ReportElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var messages = new List<ReportMessage>();
        new ContentProjection(message =>
        {
            messages.Add(message);
            return message.Original;
        }).Element(element);
        return messages;
    }

    private static ReportDefinition Project(ReportDefinition source, Func<ReportMessage, string> resolve) =>
        new ContentProjection(resolve).Project(source);
}
