using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Reporting.Components;
using Reporting.Data;
using Reporting.Parameters;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Serialization.Native;

internal static class NativeOptions
{
    internal static JsonSerializerOptions Create(ReportComponentCatalog components)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(ConfigureMembers);
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = resolver,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            AllowDuplicateProperties = false,
            MaxDepth = 128,
            Converters =
            {
                new NativeElement(components),
                new NativeTypes(),
                new NativeCollections(),
                new NativeUnit(),
                new NativeColor(),
                new NativeFont(),
                new NativeExactNumber<decimal>(),
                new NativeExactNumber<long>(),
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
            }
        };
        options.MakeReadOnly();
        return options;
    }

    private static void ConfigureMembers(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object) return;
        foreach (var member in info.Properties.ToArray())
        {
            if (member.Set is null && info.Type != typeof(ReportScript) && info.Type != typeof(WatermarkPages))
            {
                info.Properties.Remove(member);
                continue;
            }
            if (info.Type == typeof(Style))
            {
                member.ShouldSerialize = member.Name switch
                {
                    "horizontalAlignment" => (item, _) => ((Style)item).LocalHorizontalAlignment.HasValue,
                    "verticalAlignment" => (item, _) => ((Style)item).LocalVerticalAlignment.HasValue,
                    "wordWrap" => (item, _) => ((Style)item).LocalWordWrap.HasValue,
                    "fontParts" => (item, _) => ((Style)item).FontParts != FontParts.All,
                    "borderEdges" => (item, _) => ((Style)item).BorderEdges != BorderEdges.All,
                    _ => member.ShouldSerialize
                };
            }
            if (info.Type == typeof(DelimitedTextOptions) && member.Name == "quote")
            {
                // Explicit null disables quoting. An omitted property defaults to double quotes.
                member.ShouldSerialize = (_, _) => true;
            }
            if (info.Type == typeof(ReportVariable) && member.Name == "initialValue")
            {
                member.CustomConverter = new NativeInitialValue();
            }
            if (member.PropertyType == typeof(ReportDefinition))
            {
                member.CustomConverter = new NativeInlineReport();
            }
            if (info.Type == typeof(ReportDefinition) && member.Name == "messages")
            {
                member.ShouldSerialize = (_, value) => value is Reporting.Common.EquatableDictionary<string, string> { Count: > 0 };
            }
            if (info.Type == typeof(ReportDefinition) && member.Name == "translationLanguages")
            {
                member.ShouldSerialize = (_, value) => value is Reporting.Common.EquatableArray<string> { Count: > 0 };
            }
            if (info.Type == typeof(ReportDefinition) && member.Name == "translations")
            {
                member.ShouldSerialize = (_, value) => value is Reporting.Common.EquatableArray<Globalization.ReportTranslation> { Count: > 0 };
            }
            if (member.Name == "textRuns")
            {
                member.ShouldSerialize = (_, value) => value is Reporting.Common.EquatableArray<Reporting.Elements.TextRun> { Count: > 0 };
            }
            if (info.Type == typeof(ReportParameter) && member.Name == "valueType"
                || info.Type == typeof(DataField) && member.Name == "fieldType"
                || info.Type == typeof(CalculatedField) && member.Name == "resultType")
            {
                member.Name = "type";
            }
            if (info.Type == typeof(WatermarkText) && member.Name == "value")
            {
                member.Name = "text";
            }
            if (info.Type == typeof(WatermarkImage) && member.Name == "data")
            {
                member.Name = "source";
            }
            if (info.Type == typeof(NamedWatermark) && member.Name is "textExpression" or "imageKeyExpression" or "enabledExpression"
                || info.Type == typeof(WatermarkRule) && member.Name == "condition"
                || member.PropertyType == typeof(string) && member.Name is "expression" or "groupExpression"
                or "filterExpression" or "sortExpression" or "defaultValueExpression")
            {
                member.CustomConverter = new NativeExpression();
            }
        }
    }
}
