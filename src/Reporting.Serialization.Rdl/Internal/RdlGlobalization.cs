using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Reporting.Globalization;

namespace Reporting.Serialization.Internal;

/// <summary>Portable RDL language plus an optional, versioned OmniReport catalog.</summary>
internal sealed record RdlGlobalization(int Version, string[] Languages, Dictionary<string, string> Messages,
    ReportTranslation[] Translations)
{
    private const string Property = "omni:Globalization";
    private const int MaxLength = 4 * 1024 * 1024;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 8,
        AllowDuplicateProperties = false,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    internal static void Write(XElement report, ReportDefinition definition, List<string> warnings)
    {
        var ns = report.Name.Namespace;
        if (definition.Metadata.TryGetValue("Language", out var language) && IsSupported(language, warnings))
        {
            report.Add(new XElement(ns + "Language", language));
        }
        if (definition.Messages.Count == 0 && definition.Translations.Count == 0 &&
            definition.TranslationLanguages.Count == 0)
        {
            return;
        }

        warnings.Add("RDL_GLOBALIZATION: The catalog is preserved for OmniReport only. SSRS does not apply translations or Tr().");
        var payload = new RdlGlobalization(1, definition.TranslationLanguages.ToArray(), new(definition.Messages),
            definition.Translations.ToArray());
        string json = JsonSerializer.Serialize(payload, Options);
        if (json.Length > MaxLength || !payload.IsValid())
        {
            warnings.Add("RDL_GLOBALIZATION_INVALID: The invalid or oversized translation catalog was omitted.");
            return;
        }
        report.Add(new XElement(ns + "CustomProperties", new XElement(ns + "CustomProperty",
            new XElement(ns + "Name", Property), new XElement(ns + "Value", json))));
    }

    internal static RdlGlobalization Read(XElement report, List<string> warnings)
    {
        if (RdlXml.Val(report, "Language") is { } language) IsSupported(language, warnings);
        var properties = report.Elements().Where(item => item.Name.LocalName == "CustomProperties")
            .SelectMany(group => group.Elements()).Where(item => item.Name.LocalName == "CustomProperty" &&
                RdlXml.Val(item, "Name") == Property).Take(2).ToArray();
        if (properties.Length > 0)
        {
            if (properties.Length == 1 && RdlXml.Val(properties[0], "Value") is { Length: <= MaxLength } value)
            {
                try
                {
                    var catalog = JsonSerializer.Deserialize<RdlGlobalization>(value, Options);
                    if (catalog?.IsValid() == true) return catalog;
                }
                catch (JsonException)
                {
                    // Reject the entire catalog, including any entries parsed before the failure.
                }
            }
            warnings.Add("RDL_GLOBALIZATION_INVALID: Invalid, duplicated or unsupported catalog ignored.");
        }
        return new(1, [], [], []);
    }

    private bool IsValid()
    {
        if (Version != 1 || Languages is null || Messages is null || Translations is null ||
            Translations.Length > TranslationCatalog.MaxRows || Translations.Any(entry => entry is null))
        {
            return false;
        }
        try
        {
            foreach (var pair in Messages) ReportMessages.ValidateMessage(pair.Key, pair.Value);
            _ = new TranslationCatalog([], Translations, Languages);
            ReportMessages.Validate(Translations);
            return Languages.Distinct(StringComparer.OrdinalIgnoreCase).Count() == Languages.Length;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsSupported(string language, List<string> warnings)
    {
        if (language.Length == 0)
        {
            warnings.Add("RDL cannot represent the invariant culture. The target report will use its default language.");
            return false;
        }
        if (language.StartsWith('='))
        {
            warnings.Add("RDL_LANGUAGE_EXPRESSION: Dynamic report language is preserved but not evaluated by OmniReport.");
            return true;
        }
        try
        {
            _ = CultureInfo.GetCultureInfo(language, predefinedOnly: true);
            return true;
        }
        catch (CultureNotFoundException)
        {
            warnings.Add("RDL_LANGUAGE_INVALID: Unknown report culture. The default formatting culture will be used.");
            return false;
        }
    }
}
