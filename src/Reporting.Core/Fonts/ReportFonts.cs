using Reporting.Styling;

namespace Reporting.Fonts;

/// <summary>Set Default once during startup. Use a scope for independent report jobs.</summary>
public static class ReportFonts
{
    private static readonly AsyncLocal<IReportFontResolver?> Local = new();
    /// <summary>Process-wide startup configuration.</summary>
    public static IReportFontResolver? Default { get; set; }
    /// <summary>Effective resolver for the current execution context.</summary>
    public static IReportFontResolver? Current => Local.Value ?? Default;

    /// <summary>Overrides the resolver in this asynchronous flow until disposed.</summary>
    public static IDisposable Use(IReportFontResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var scope = new FontResolutionScope(Local);
        Local.Value = resolver;
        return scope;
    }

    /// <summary>Resolves the font and enforces the active substitution policy.</summary>
    public static ReportFontResolution? ResolveForRendering(Font font)
    {
        var resolver = Current;
        if (resolver is null) return null;
        var result = resolver.Resolve(font);
        if (resolver.Strict && result.Substituted)
            throw new InvalidOperationException($"Font '{font.Family}' ({font.Style}) is unavailable. Resolved to '{result.Family}' ({result.Style}).");
        return result;
    }
}
