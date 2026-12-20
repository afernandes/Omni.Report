using Reporting.Expressions;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.Components;

/// <summary>Isolated page setup session shared by watermark editors.</summary>
public sealed class WatermarkDraft
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    internal ReportDefinition Report { get; }
    internal List<NamedWatermark> Marks { get; }
    internal List<WatermarkRuleDraft> Rules { get; }
    internal Dictionary<string, string> Groups { get; }
    internal Dictionary<string, WatermarkImage> Images { get; }
    internal string? DefaultName { get; set; }
    internal int Index { get; set; } = -1;
    internal NamedWatermark? Current => Index < 0 ? null : Marks[Index];
    internal bool InUse(string name) => Names.Equals(DefaultName, name) ||
        Groups.Values.Contains(name, Names) || Rules.Any(r => Names.Equals(name, r.Name));

    internal WatermarkDraft(ReportDefinition report)
    {
        Report = report;
        var policy = report.Watermarks ?? new WatermarkPolicy();
        Marks = policy.Marks.ToList();
        Rules = policy.Rules.Select(r => new WatermarkRuleDraft(r)).ToList();
        DefaultName = policy.DefaultName;
        Groups = new(policy.Groups, Names);
        Images = new(policy.Images, Names);
        if (DefaultName is not null) Index = Marks.FindIndex(m => Names.Equals(m.Name, DefaultName));
    }

    internal void Add(string prefix, NamedWatermark? source = null)
    {
        int next = 1;
        while (Marks.Any(m => Names.Equals(m.Name, $"{prefix} {next}"))) next++;
        string name = $"{prefix} {next}";
        Marks.Add(source is null ? new NamedWatermark(name, new PageWatermark { Text = new WatermarkText("") })
            : source with { Name = name });
        Index = Marks.Count - 1;
    }

    internal bool Rename(string value)
    {
        string name = value.Trim();
        if (Current is not { } mark || name.Length == 0 ||
            Marks.Where((_, i) => i != Index).Any(m => Names.Equals(m.Name, name)))
        {
            return false;
        }
        Marks[Index] = mark with { Name = name };
        if (Names.Equals(DefaultName, mark.Name)) DefaultName = name;
        foreach (var rule in Rules.Where(r => Names.Equals(r.Name, mark.Name))) rule.Name = name;
        foreach (var key in Groups.Keys.Where(key => Names.Equals(Groups[key], mark.Name)).ToArray()) Groups[key] = name;
        return true;
    }

    internal void Remove()
    {
        if (Current is null || InUse(Current.Name)) return;
        Marks.RemoveAt(Index);
        Index = -1;
    }

    internal WatermarkPolicy? Build()
    {
        if (Marks.Count == 0 && Rules.Count == 0 && Groups.Count == 0 && Images.Count == 0 && string.IsNullOrEmpty(DefaultName))
            return null;
        return new WatermarkPolicy
        {
            Marks = new(Marks),
            Rules = new(Rules.Select(r => r.Build())),
            Groups = new(Groups),
            Images = new(Images),
            DefaultName = string.IsNullOrEmpty(DefaultName) ? null : DefaultName
        };
    }

    internal static bool IsInvalid(Exception error) =>
        error is FormatException or InvalidOperationException or ArgumentException or ExpressionParseException;

    internal WatermarkResolver Resolver(PageSetup setup) =>
        new(Report with { PageSetup = setup, Watermarks = Build() });
}
