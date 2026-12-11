using System.Collections.Concurrent;
using System.Globalization;
using System.Resources;
using System.Text;

namespace Reporting.Designer.Blazor.Icons;

internal static class ComponentIconResource
{
    private static readonly ConcurrentDictionary<Type, string?> Sources = new();

    public static string? GetImageSource(Type componentType) => Sources.GetOrAdd(componentType, Load);

    private static string? Load(Type componentType)
    {
        if (componentType.Assembly.GetManifestResourceInfo($"{componentType.FullName}.resources") is null)
        {
            return null;
        }

        var resources = new ResourceManager(componentType);
        try
        {
            var svg = resources.GetString("ToolboxIcon", CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(svg) ? null
                : "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        }
        finally
        {
            resources.ReleaseAllResources();
        }
    }
}
