namespace Reporting.Designer.Blazor.Components;

internal sealed class ParameterChoice(string value = "", string label = "")
{
    public string Value { get; set; } = value;
    public string Label { get; set; } = label;
}
