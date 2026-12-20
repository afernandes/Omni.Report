using System.Runtime.CompilerServices;
using Reporting.Common;
using Reporting.Layout.Internal;
using Reporting.Styling;

namespace Reporting.Layout;

/// <summary>Immutable catalog scoped to one company. Supply only themes authorized for this host context.</summary>
public sealed class ReportThemeCatalog
{
    private readonly Dictionary<(string Id, string Version), ReportTheme> _themes;
    private readonly Dictionary<ReportTheme, ConditionalWeakTable<ReportDefinition, ReportDefinition>> _cache;

    /// <summary>Company identity set by the application, never read from a theme file.</summary>
    public string CompanyId { get; }

    /// <summary>Available versions in this company scope.</summary>
    public IReadOnlyCollection<ReportTheme> Themes => _themes.Values;

    /// <summary>Creates a new cache boundary. Duplicate identifiers and versions are rejected.</summary>
    public ReportThemeCatalog(string companyId, IEnumerable<ReportTheme> themes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
        ArgumentNullException.ThrowIfNull(themes);
        CompanyId = companyId;
        _themes = themes.ToDictionary(theme => (theme.Id, theme.Version));
        _cache = Themes.ToDictionary(theme => theme, _ => new ConditionalWeakTable<ReportDefinition, ReportDefinition>());
    }

    /// <summary>Resolves an exact version. An explicit diagnostic callback opts into unthemed fallback.</summary>
    public ReportDefinition Resolve(ReportDefinition report, string id, string version, Action<string>? onMissing = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (!_themes.TryGetValue((id, version), out var theme))
        {
            var diagnostic = $"Theme '{id}' version '{version}' is not available in the current company catalog.";
            if (onMissing is null)
            {
                throw new KeyNotFoundException(diagnostic);
            }
            onMissing(diagnostic);
            return report;
        }

        return _cache[theme].GetValue(report, source => Apply(source, theme));
    }

    /// <summary>Lists declarations whose effective appearance changes from the unthemed report.</summary>
    public static IReadOnlyList<StyleUsage> Changes(ReportDefinition report, ReportTheme theme)
    {
        var original = new NamedStyleResolver(report.NamedStyles);
        var projected = new NamedStyleResolver(Compose(report.NamedStyles, theme));
        var changes = new List<StyleUsage>();
        new ReportStyleMap((style, path, id) =>
        {
            if (style.BasedOn is { } name && original.Resolve(style) != projected.Resolve(style))
            {
                changes.Add(new StyleUsage(path, id, !theme.Styles.ContainsKey(name)));
            }
            return style;
        }).Map(report);
        return changes;
    }

    /// <summary>Projects a trusted or locally previewed theme onto a report without mutating its declarations.</summary>
    public static ReportDefinition Apply(ReportDefinition report, ReportTheme theme) =>
        report with { NamedStyles = Compose(report.NamedStyles, theme) };

    /// <summary>Resolves theme defaults first, followed by the complete local inheritance chain.</summary>
    public static EquatableDictionary<string, Style> Compose(IReadOnlyDictionary<string, Style> styles, ReportTheme theme)
    {
        var defaults = StyleResolver.FlattenNamedStyles(theme.Styles);
        var locals = StyleResolver.FlattenNamedStyles(styles);
        // Follow report inheritance separately so even a local parent beats a themed child.
        var layers = new Dictionary<string, Style>(defaults, StringComparer.Ordinal);
        foreach (var (name, declaration) in styles)
        {
            layers[name] = defaults.GetValueOrDefault(name, Style.Default) with { BasedOn = declaration.BasedOn };
        }
        var result = StyleResolver.FlattenNamedStyles(layers);
        foreach (var (name, local) in locals)
        {
            result[name] = StyleResolver.Merge(result[name], local);
        }
        return new(result);
    }
}
