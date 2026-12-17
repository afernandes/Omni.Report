using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering.Fluent;

/// <summary>Paragraph layout in millimeters, shared by report definitions and direct drawing.</summary>
public abstract class ParagraphBuilder<TSelf> where TSelf : ParagraphBuilder<TSelf>
{
    /// <summary>Optional paragraph alignment.</summary>
    protected HorizontalAlignment? Alignment { get; private set; }
    /// <summary>First line offset.</summary>
    protected Unit Indent { get; private set; }
    /// <summary>Space above the paragraph.</summary>
    protected Unit Before { get; private set; }
    /// <summary>Space below the paragraph.</summary>
    protected Unit After { get; private set; }
    /// <summary>Extra space between lines.</summary>
    protected Unit Spacing { get; private set; }
    /// <summary>Optional list prefix.</summary>
    protected string? Marker { get; private set; }

    /// <summary>Overrides the box alignment for this paragraph.</summary>
    public TSelf Align(HorizontalAlignment alignment)
    {
        Alignment = alignment;
        return (TSelf)this;
    }

    /// <summary>Sets the first line offset in millimeters.</summary>
    public TSelf FirstLineIndent(double mm)
    {
        Indent = Unit.FromMm(mm);
        return (TSelf)this;
    }

    /// <summary>Adds space above the paragraph in millimeters.</summary>
    public TSelf SpaceBefore(double mm)
    {
        Before = Distance(mm);
        return (TSelf)this;
    }

    /// <summary>Adds space below the paragraph in millimeters.</summary>
    public TSelf SpaceAfter(double mm)
    {
        After = Distance(mm);
        return (TSelf)this;
    }

    /// <summary>Sets extra spacing between lines in millimeters.</summary>
    public TSelf LineSpacing(double mm)
    {
        Spacing = Distance(mm);
        return (TSelf)this;
    }

    /// <summary>Prefixes the first line and aligns subsequent lines with the content.</summary>
    public TSelf ListMarker(string marker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(marker);
        Marker = marker;
        return (TSelf)this;
    }

    private static Unit Distance(double mm) => double.IsFinite(mm) && mm >= 0
        ? Unit.FromMm(mm) : throw new ArgumentOutOfRangeException(nameof(mm));
}
