using System.Text.Json.Serialization;
using Reporting.Geometry;
using Reporting.Metadata;

namespace Reporting.Styling;

/// <summary>Immutable appearance declaration. Unspecified properties inherit independently.</summary>
public sealed partial record Style
{
    /// <summary>An empty declaration with renderer defaults for its effective getters.</summary>
    public static readonly Style Default = new();

    /// <summary>Creates a declaration with no local values.</summary>
    [JsonConstructor]
    public Style() { }

    /// <summary>Creates a declaration. Explicit left, top and wrapping override inherited values.</summary>
    public Style(
        Font? Font = null,
        Color? ForeColor = null,
        Color? BackgroundColor = null,
        Border? Border = null,
        Thickness? Padding = null,
        HorizontalAlignment? HorizontalAlignment = null,
        VerticalAlignment? VerticalAlignment = null,
        bool? WordWrap = null,
        string? Format = null,
        BackgroundImage? BackgroundImage = null,
        Color? BackgroundGradientEndColor = null,
        BackgroundGradientType BackgroundGradient = BackgroundGradientType.None,
        string? BasedOn = null,
        int BackgroundGradientAngle = 0)
    {
        this.Font = Font;
        this.ForeColor = ForeColor;
        this.BackgroundColor = BackgroundColor;
        this.Border = Border;
        this.Padding = Padding;
        _horizontalAlignment = HorizontalAlignment;
        _verticalAlignment = VerticalAlignment;
        _wordWrap = WordWrap;
        this.Format = Format;
        this.BackgroundImage = BackgroundImage;
        this.BackgroundGradientEndColor = BackgroundGradientEndColor;
        this.BackgroundGradient = BackgroundGradient;
        this.BasedOn = BasedOn;
        this.BackgroundGradientAngle = BackgroundGradientAngle;
    }

    /// <summary>Local Font value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 0, Label = "Font", Editor = "font")]
    public Font? Font { get; init; }

    /// <summary>Local ForeColor value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 1, Label = "Text color")]
    [DrawingProperty]
    public Color? ForeColor { get; init; }

    /// <summary>Local BackgroundColor value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 2, Label = "Background color")]
    [DrawingProperty]
    public Color? BackgroundColor { get; init; }

    /// <summary>Local Border value.</summary>
    [PropertyGrid(Category = "Border", Order = 10, Label = "Border", Editor = "border")]
    [DrawingProperty]
    public Border? Border { get; init; }

    /// <summary>Local Padding value.</summary>
    [PropertyGrid(Category = "Border", Order = 11, Label = "Padding", Editor = "padding")]
    public Thickness? Padding { get; init; }

    private HorizontalAlignment? _horizontalAlignment;
    /// <summary>Local HorizontalAlignment value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 5, Label = "Horizontal alignment", Editor = "h-align")]
    public HorizontalAlignment HorizontalAlignment { get => _horizontalAlignment ?? HorizontalAlignment.Left; init => _horizontalAlignment = value; }
    /// <summary>Explicit HorizontalAlignment value, including its default, or null to inherit.</summary>
    [JsonIgnore]
    public HorizontalAlignment? LocalHorizontalAlignment { get => _horizontalAlignment; init => _horizontalAlignment = value; }

    private VerticalAlignment? _verticalAlignment;
    /// <summary>Local VerticalAlignment value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 6, Label = "Vertical alignment", Editor = "v-align")]
    public VerticalAlignment VerticalAlignment { get => _verticalAlignment ?? VerticalAlignment.Top; init => _verticalAlignment = value; }
    /// <summary>Explicit VerticalAlignment value, including its default, or null to inherit.</summary>
    [JsonIgnore]
    public VerticalAlignment? LocalVerticalAlignment { get => _verticalAlignment; init => _verticalAlignment = value; }

    private bool? _wordWrap;
    /// <summary>Local WordWrap value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 7, Label = "Word wrap")]
    public bool WordWrap { get => _wordWrap ?? true; init => _wordWrap = value; }
    /// <summary>Explicit WordWrap value, including its default, or null to inherit.</summary>
    [JsonIgnore]
    public bool? LocalWordWrap { get => _wordWrap; init => _wordWrap = value; }

    /// <summary>Local Format value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 9, Label = "Format", Editor = "format-preset")]
    public string? Format { get; init; }

    /// <summary>Local BackgroundImage value.</summary>
    [DrawingProperty]
    public BackgroundImage? BackgroundImage { get; init; }

    /// <summary>Local BackgroundGradientEndColor value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 3, Label = "Background color (end)")]
    [DrawingProperty]
    public Color? BackgroundGradientEndColor { get; init; }

    /// <summary>Local BackgroundGradient value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 4, Label = "Gradient")]
    [DrawingProperty]
    public BackgroundGradientType BackgroundGradient { get; init; }

    /// <summary>Local BasedOn value.</summary>
    public string? BasedOn { get; init; }

    /// <summary>Local BackgroundGradientAngle value.</summary>
    [PropertyGrid(Category = "Appearance", Order = 5, Label = "Gradient angle (°)")]
    [DrawingProperty]
    public int BackgroundGradientAngle { get; init; }
}
