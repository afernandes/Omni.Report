using Reporting.Styling;

namespace Reporting.Rendering.Fluent;

/// <summary>Overrides for a span, applied to its inherited font at composition time.</summary>
public abstract class InlineStyleBuilder<TSelf> where TSelf : InlineStyleBuilder<TSelf>
{
    /// <summary>Starts with all font attributes inherited.</summary>
    protected InlineStyleBuilder() { }
    /// <summary>Optional font override.</summary>
    protected Font? Typeface { get; private set; }
    /// <summary>Optional text color.</summary>
    protected Color? Foreground { get; private set; }
    /// <summary>Optional background fill.</summary>
    protected Color? Background { get; private set; }
    /// <summary>Font flags enabled by this run.</summary>
    protected FontStyle Added { get; private set; }
    /// <summary>Font flags disabled by this run.</summary>
    protected FontStyle Removed { get; private set; }

    /// <summary>Sets the font family, point size and base attributes.</summary>
    public TSelf Font(string family, double points, FontStyle style = FontStyle.Regular)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        if (!double.IsFinite(points) || points <= 0) throw new ArgumentOutOfRangeException(nameof(points));
        Typeface = new Font(family, points, style);
        return (TSelf)this;
    }

    /// <summary>Overrides the foreground color.</summary>
    public TSelf Color(Color color)
    {
        Foreground = color;
        return (TSelf)this;
    }

    /// <summary>Fills the span background.</summary>
    public TSelf BackgroundColor(Color color)
    {
        Background = color;
        return (TSelf)this;
    }

    /// <summary>Sets or clears bold, including inherited bold.</summary>
    public TSelf Bold(bool enabled = true) => Toggle(FontStyle.Bold, enabled);
    /// <summary>Sets or clears italic.</summary>
    public TSelf Italic(bool enabled = true) => Toggle(FontStyle.Italic, enabled);
    /// <summary>Sets or clears underline.</summary>
    public TSelf Underline(bool enabled = true) => Toggle(FontStyle.Underline, enabled);
    /// <summary>Sets or clears strikeout.</summary>
    public TSelf Strikeout(bool enabled = true) => Toggle(FontStyle.Strikeout, enabled);

    private TSelf Toggle(FontStyle flag, bool enabled)
    {
        Added = enabled ? Added | flag : Added & ~flag;
        Removed = enabled ? Removed & ~flag : Removed | flag;
        return (TSelf)this;
    }
}
