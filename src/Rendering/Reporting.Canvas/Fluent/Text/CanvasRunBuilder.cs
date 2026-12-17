namespace Reporting.Rendering.Fluent;

/// <summary>Configures one resolved inline value.</summary>
public sealed class CanvasRunBuilder : InlineStyleBuilder<CanvasRunBuilder>
{
    internal CanvasRunBuilder() { }

    internal InlineText Resolve(string value, TextStyle basis)
    {
        var font = Typeface ?? basis.Font;
        return new InlineText(value, basis with
        {
            Font = font.WithStyle((font.Style | Added) & ~Removed),
            ForeColor = Foreground ?? basis.ForeColor
        }, Background);
    }
}
