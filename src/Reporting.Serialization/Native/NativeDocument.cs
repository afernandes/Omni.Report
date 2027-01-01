using System.Text.Json;
using System.Text.Json.Nodes;
using Reporting.Common;

namespace Reporting.Serialization.Native;

internal static class NativeDocument
{
    internal const string Version = "1.0";
    internal const string Format = "omni.report";

    internal static JsonObject Write(ReportDefinition definition, JsonSerializerOptions options)
    {
        if (definition.SchemaVersion != Version)
        {
            throw new FormatException($"Cannot write schema version '{definition.SchemaVersion}' as {Version}.");
        }
        definition.PageSetup.Form?.Validate(definition.PageSetup);
        CheckTranslations(definition);
        var root = JsonSerializer.SerializeToNode(definition, options)!.AsObject();
        Transform(root, writing: true);
        return root;
    }

    internal static ReportDefinition Read(JsonObject root, JsonSerializerOptions options)
    {
        Transform(root, writing: false);
        var definition = root.Deserialize<ReportDefinition>(options)!;
        definition.PageSetup.Form?.Validate(definition.PageSetup);
        CheckTranslations(definition);
        return definition with
        {
            Parameters = EquatableArray.From(definition.Parameters.Select(p => NativeDefaults.Restore(p, options)))
        };
    }

    private static void CheckTranslations(ReportDefinition definition)
    {
        try
        {
            foreach (var message in definition.Messages)
                Globalization.ReportMessages.ValidateMessage(message.Key, message.Value);
            var languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in definition.TranslationLanguages)
            {
                if (!languages.Add(new Globalization.ReportLanguage(name).Language.Name))
                    throw new FormatException("Duplicate translation language.");
            }
            if (definition.Translations.Count > 0) Globalization.ReportMessages.Validate(definition.Translations);
        }
        catch (ArgumentException error) { throw new FormatException("Invalid report translation catalog.", error); }
    }

    private static void Transform(JsonObject root, bool writing)
    {
        if (writing)
        {
            root.Insert(0, "format", Format);
            root["schemaVersion"] = Version;
            NativeDefaults.Write(root);
        }
        else
        {
            if ((string?)root.Take("format") != Format || (string?)root["schemaVersion"] != Version)
            {
                throw new JsonException("Unsupported Omni.Report definition or schema version.");
            }
            root.RequiredText("name");
            NativeDefaults.Read(root);
        }

        root.RequiredText("name");
        NativeConnections.Validate(root);
        NativeExtensions.Transform(root, writing);
        NativeResources.Transform(root, writing);
        var setup = root["pageSetup"]?.AsObject() ?? throw new JsonException("Missing pageSetup.");
        if (writing) setup.Insert(0, "unit", "mil");
        else if ((string?)setup.Take("unit") != "mil") throw new JsonException("Expected mil geometry.");
        if (setup["paper"] is not JsonObject paper || (int?)paper["width"] is not > 0
            || (int?)paper["height"] is not >= 0 || setup["margins"] is not JsonObject
            || (int?)setup["columns"] is <= 0 || setup["orientation"] is null)
        {
            throw new JsonException("Invalid page setup.");
        }

        foreach (string section in new[] { "reportHeader", "pageHeader", "detail", "pageFooter", "reportFooter" })
        {
            if (root[section] is JsonObject band)
            {
                if (section != "detail") SetKind(band, section, writing);
                TransformBand(band, writing);
            }
        }
        foreach (var group in root.Items("groups"))
            TransformBand(group, writing);
    }

    private static void SetKind(JsonObject band, string kind, bool writing)
    {
        if (writing)
        {
            if ((string?)band.Take("kind") != kind)
            {
                throw new JsonException($"Unexpected band in '{kind}'.");
            }
        }
        else
        {
            band.Add("kind", kind);
        }
    }

    private static void TransformBand(JsonObject band, bool writing)
    {
        if (writing) NativeBindings.Write(band);
        else NativeBindings.Read(band);
        foreach (var section in new[] { "header", "footer" })
        {
            if (band[section] is JsonObject child)
            {
                SetKind(child, section == "header" ? "groupHeader" : "groupFooter", writing);
                TransformBand(child, writing);
            }
        }
        foreach (var detail in band.Items("subDetails"))
            TransformBand(detail, writing);
    }
}
