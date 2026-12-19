namespace Reporting.Designer.Blazor.Components;

internal sealed class SourceColumn(string path, string name, Type type, bool selected)
{
    public string? Title { get; set; }
    public string Path { get; } = path;
    public string Name { get; set; } = name;
    public Type Type { get; set; } = type;
    public bool Selected { get; set; } = selected;
}
