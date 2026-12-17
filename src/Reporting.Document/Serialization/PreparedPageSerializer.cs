using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Layout.Primitives.Paths;
using Reporting.Rendering;

namespace Reporting.Layout.Internal;

internal static class PreparedPageSerializer
{
    internal static JsonSerializerOptions CreateOptions(Action<JsonTypeInfo>? configure = null)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type != typeof(LayoutPrimitive)) return;
            info.PolymorphismOptions = new();
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(DrawTextPrimitive), 0));
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(DrawLinePrimitive), 1));
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(DrawRectanglePrimitive), 2));
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(DrawEllipsePrimitive), 3));
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(DrawImagePrimitive), 4));
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(DrawPolygonPrimitive), 5));
            info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(DrawPathPrimitive), 6));
        });
        if (configure is not null) resolver.Modifiers.Add(configure);
        // Keep non-finite semantic values from source rows without emitting invalid JSON numbers.
        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = resolver,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
        };
        options.Converters.Add(new PreparedArrayConverter<LayoutPrimitive>());
        options.Converters.Add(new PreparedArrayConverter<Point>());
        options.Converters.Add(new PreparedArrayConverter<InlineNavigation>());
        options.Converters.Add(new PreparedArrayConverter<ComposedLine>());
        options.Converters.Add(new PreparedArrayConverter<TextFragment>());
        options.Converters.Add(new PreparedArrayConverter<PathCommand>());
        options.Converters.Add(new PreparedArrayConverter<CanvasClip>());
        options.Converters.Add(new Reporting.Common.EmbeddedBytesJsonConverter());
        options.Converters.Add(new PreparedScalarConverter());
        return options;
    }
}
