using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Paper;

namespace Reporting.Designer.Blazor.Components;

public partial class WatermarkWorkspace
{
    [Parameter, EditorRequired] public WatermarkDraft Draft { get; set; } = null!;
    [Parameter, EditorRequired] public PageSetup Setup { get; set; } = null!;
    [Parameter, EditorRequired] public DesignerState State { get; set; } = null!;
    [Parameter] public EventCallback<PageWatermark?> FixedChanged { get; set; }
    [Parameter] public EventCallback<bool> BusyChanged { get; set; }
    [Parameter] public EventCallback Changed { get; set; }

    private static readonly string[] Modes = ["Appearance", "Rules", "Preview"];
    private static readonly Dictionary<string, string> Choices = new()
    {
        ["All"] = "All pages",
        ["First"] = "First page",
        ["Last"] = "Last page",
        ["Odd"] = "Odd pages",
        ["Even"] = "Even pages",
        ["Range"] = "Custom range"
    };
    private string _mode = "Appearance";
    private string? _invalidName;
    internal bool HasNameError => _invalidName is not null;
    private ElementReference _nameInput;
    private bool _focusName;
    private bool _busy;
    private bool _imageError;
    private string _key = "";
    private PageWatermark? Appearance => Draft.Current?.Appearance ?? Setup.Watermark;
    private bool IsDefault => string.Equals(Draft.DefaultName, Draft.Current?.Name, StringComparison.OrdinalIgnoreCase);

    private async Task Switch(string mode)
    {
        _mode = mode;
        ResetName();
        await Changed.InvokeAsync();
    }

    private void ResetName()
    {
        _invalidName = null;
        _imageError = false;
        _key = "";
    }

    private void Add(bool duplicate)
    {
        var source = duplicate ? Draft.Current ?? new NamedWatermark(T("Fixed watermark"), Setup.Watermark!) : null;
        Draft.Add(source?.Name ?? T("Watermark"), source);
        if (!duplicate && Setup.Watermark is null && Draft.Marks.Count == 1)
        {
            Draft.DefaultName = Draft.Current!.Name;
        }
        ResetName();
        _focusName = true;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_focusName) return;
        _focusName = false;
        await _nameInput.FocusAsync();
    }

    private void Delete()
    {
        Draft.Remove();
        ResetName();
    }

    private void Rename(ChangeEventArgs e)
    {
        var value = e.Value?.ToString() ?? "";
        _invalidName = Draft.Rename(value) ? null : value;
    }

    private void SetDefault(ChangeEventArgs e) => Draft.DefaultName = e.Value is true ? Draft.Current?.Name : null;

    private void Register()
    {
        var key = _key.Trim();
        _imageError = key.Length == 0 || Appearance?.Image is not { } image || !Draft.Images.TryAdd(key, image);
        if (!_imageError) _key = "";
    }

    private void UseImage(string key) =>
        Update(Draft.Current! with { ImageKeyExpression = "'" + key.Replace("\\", "\\\\").Replace("'", "\\'") + "'" });

    private void Update(NamedWatermark mark) => Draft.Marks[Draft.Index] = mark;

    private async Task ChangeAppearance(PageWatermark? value)
    {
        if (Draft.Current is { } mark && value is not null) Update(mark with { Appearance = value });
        else await FixedChanged.InvokeAsync(value);
    }

    private Task SetBusy(bool value)
    {
        _busy = value;
        return BusyChanged.InvokeAsync(value);
    }

    private void AddRule() => Draft.Rules.Add(new WatermarkRuleDraft(
        new WatermarkRule(WatermarkPages.All, Draft.Current?.Name ?? Draft.Marks.FirstOrDefault()?.Name)));

    private void Move(int index, int offset)
    {
        int target = index + offset;
        (Draft.Rules[index], Draft.Rules[target]) = (Draft.Rules[target], Draft.Rules[index]);
    }

    private static bool ValidRange(WatermarkRuleDraft rule)
    {
        try { rule.Build(); return true; }
        catch (Exception error) when (WatermarkDraft.IsInvalid(error)) { return false; }
    }

    private void SetGroup(string group, string? name)
    {
        if (string.IsNullOrEmpty(name)) Draft.Groups.Remove(group);
        else Draft.Groups[group] = name;
    }
}
