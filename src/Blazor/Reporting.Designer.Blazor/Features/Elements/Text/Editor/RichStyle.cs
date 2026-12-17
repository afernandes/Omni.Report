namespace Reporting.Designer.Blazor.Components;

internal sealed record RichStyle(string? Family = null, double? Size = null, int? Flags = null,
    int Added = 0, int Removed = 0, string? Fg = null, string? Bg = null,
    Dictionary<string, string>? Bindings = null, RichAction? Action = null, string? Bookmark = null);
