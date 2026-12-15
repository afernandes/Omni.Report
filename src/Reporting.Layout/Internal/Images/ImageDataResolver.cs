using Reporting.Common;
using Reporting.Elements;
using Reporting.Expressions;

namespace Reporting.Layout.Internal;

internal sealed class ImageDataResolver(ExpressionEvaluator evaluator)
{
    // A Style.BackgroundImage (phase B = External) resolves like an Image element: a per-row expression
    // (yielding bytes or a path) takes precedence, otherwise a static file/URL path.
    internal EquatableArray<byte> ResolveBackgroundBytes(Reporting.Styling.BackgroundImage bg, IReportExpressionContext ctx)
        => bg.IsExpression ? ResolveExpression(bg.Expression, ctx) : LoadFile(bg.Path);

    internal EquatableArray<byte> ResolveImageBytes(ImageElement image, IReportExpressionContext ctx)
    {
        return image.Source switch
        {
            ImageSourceKind.Inline => image.InlineData,
            ImageSourceKind.Path => LoadFile(image.Path),
            ImageSourceKind.Expression => ResolveExpression(image.Expression, ctx),
            _ => EquatableArray<byte>.Empty,
        };
    }

    private static EquatableArray<byte> LoadFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return EquatableArray<byte>.Empty;
        }
        return new EquatableArray<byte>(File.ReadAllBytes(path));
    }

    private EquatableArray<byte> ResolveExpression(string? expr, IReportExpressionContext ctx)
    {
        if (string.IsNullOrWhiteSpace(expr))
        {
            return EquatableArray<byte>.Empty;
        }
        var value = evaluator.Evaluate(expr, ctx);
        return value switch
        {
            byte[] bytes => new EquatableArray<byte>(bytes),
            string path when File.Exists(path) => new EquatableArray<byte>(File.ReadAllBytes(path)),
            _ => EquatableArray<byte>.Empty,
        };
    }
}
