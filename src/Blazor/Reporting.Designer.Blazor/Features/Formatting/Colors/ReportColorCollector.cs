using System.Collections;
using System.Reflection;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting.Colors;

/// <summary>Inspects stored literals without evaluating expressions or accessing data sources.</summary>
internal static class ReportColorCollector
{
    internal static IEnumerable<Color> Collect(ReportDefinitionViewModel report)
    {
        var result = new HashSet<Color>();
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var band in report.Bands)
        {
            if (band.BackgroundColor is { } color) result.Add(color);
            foreach (var rule in band.ConditionalFormats) Visit(rule.Style);
        }
        foreach (var style in report.NamedStyleValues) Visit(style);
        if (report.PageSetup.Watermark?.Text is { } text) result.Add(text.Color);
        foreach (var item in report.AllElements())
        {
            Visit(item.ToElement(), external: item.Kind == DesignerElementKind.External);
        }
        return result;

        void Visit(object? value, int depth = 0, bool external = false)
        {
            if (value is null || depth > 16) return;
            if (value is Color literal)
            {
                result.Add(literal);
                return;
            }
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is string or byte[] || !visited.Add(value)) return;
            if (value is IEnumerable items && type.Assembly == typeof(Style).Assembly)
            {
                foreach (var child in items) Visit(child, depth + 1);
                return;
            }
            if (!external && type.Assembly != typeof(Style).Assembly) return;
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!property.CanRead || property.GetIndexParameters().Length != 0) continue;
                var member = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                if (member == typeof(string) && property.Name.Contains("Color", StringComparison.Ordinal))
                {
                    if (ColorCssConverter.Parse(property.GetValue(value) as string) is { } hex) result.Add(hex);
                }
                else if (member == typeof(Color) || member == typeof(Style) ||
                         (!external && member.Assembly == typeof(Style).Assembly && !member.IsEnum && !member.IsPrimitive))
                {
                    Visit(property.GetValue(value), depth + 1);
                }
            }
        }
    }
}
