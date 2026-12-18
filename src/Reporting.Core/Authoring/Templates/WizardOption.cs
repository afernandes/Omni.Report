namespace Reporting.Authoring;

/// <summary>A construction-time option. A boolean default selects a checkbox, otherwise the value is text.</summary>
public sealed record WizardOption(string Key, string Label, bool Required = false, bool? ToggleDefault = null)
{
    /// <summary>The initial value used by both authoring paths.</summary>
    public string DefaultValue => ToggleDefault?.ToString() ?? string.Empty;
}
