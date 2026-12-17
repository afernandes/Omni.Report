namespace Reporting.Designer.Blazor.Components;

internal sealed record RichSelection(string? Family, double? Size, int Flags, int Mixed,
     string? Fg, string? Bg, bool MixedFg, bool MixedBg, RichParagraph Layout, bool Field, string? Format, bool Undo, bool Redo,
    RichStyle? Inline = null, bool MixedInline = false);
