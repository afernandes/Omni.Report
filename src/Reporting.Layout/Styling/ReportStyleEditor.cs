using Reporting.Styling;

namespace Reporting.Layout;

/// <summary>Edits an immutable report in a draft. Each operation validates before publishing its result.</summary>
public sealed class ReportStyleEditor(ReportDefinition definition)
{
    /// <summary>Current immutable draft.</summary>
    public ReportDefinition Definition { get; private set; } = definition;
    private IReadOnlyDictionary<string, Style> Styles => Definition.NamedStyles;

    /// <summary>Creates or updates a declaration.</summary>
    public ReportStyleEditor Set(string name, Style style)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(style);
        if (style.BasedOn is { } parent)
            Require(parent);
        var styles = new Dictionary<string, Style>(Styles, StringComparer.Ordinal) { [name] = style };
        return Commit(Definition with { NamedStyles = new(styles) });
    }

    /// <summary>Copies a declaration without changing its base.</summary>
    public ReportStyleEditor Duplicate(string source, string name)
    {
        RequireNew(name);
        return Set(name, Require(source));
    }

    /// <summary>Renames a style and redirects its references.</summary>
    public ReportStyleEditor Rename(string source, string name)
    {
        RequireNew(name);
        return Rewrite(source, name, rename: true);
    }

    /// <summary>Redirects references and deletes the original declaration.</summary>
    public ReportStyleEditor Replace(string source, string replacement)
    {
        Require(replacement);
        if (DependsOn(replacement, source))
            throw new InvalidOperationException("A replacement cannot depend on the removed style.");
        return Rewrite(source, replacement, rename: false);
    }

    /// <summary>Materializes the effective declarations at direct usage sites before deleting the style.</summary>
    public ReportStyleEditor Remove(string name) => Rewrite(name, null, rename: false);

    /// <summary>Lists direct and transitive dependencies.</summary>
    public IReadOnlyList<StyleUsage> FindUses(string name)
    {
        Require(name);
        var uses = new List<StyleUsage>();
        new ReportStyleMap((style, path, id) =>
        {
            if (DependsOn(style.BasedOn, name))
                uses.Add(new(path, id, style.BasedOn != name));
            return style;
        }).Map(Definition);
        return uses;
    }

    /// <summary>Checks whether a style is the given style or derives from it.</summary>
    public bool DependsOn(string? candidate, string name)
    {
        for (var i = 0; candidate is not null && i <= Styles.Count; i++)
        {
            if (candidate == name)
                return true;
            candidate = Styles.GetValueOrDefault(candidate)?.BasedOn;
        }
        return false;
    }

    private ReportStyleEditor Rewrite(string source, string? target, bool rename)
    {
        var original = Require(source);
        var resolver = target is null ? new NamedStyleResolver(Styles) : null;
        var report = new ReportStyleMap((style, _, _) => style.BasedOn != source ? style :
            resolver is null ? style with { BasedOn = target } : resolver.Resolve(style) with { BasedOn = null })
            .Map(Definition);
        var styles = new Dictionary<string, Style>(report.NamedStyles, StringComparer.Ordinal);
        styles.Remove(source);
        if (rename)
            styles.Add(target!, original);
        return Commit(report with { NamedStyles = new(styles) });
    }

    private Style Require(string name) => Styles.TryGetValue(name, out var value) ? value :
        throw new ArgumentException("Unknown style.", nameof(name));

    private void RequireNew(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Styles.ContainsKey(name))
            throw new ArgumentException("The style name is already in use.", nameof(name));
    }

    private ReportStyleEditor Commit(ReportDefinition report)
    {
        _ = new NamedStyleResolver(report.NamedStyles);
        Definition = report;
        return this;
    }
}
