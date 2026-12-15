namespace Reporting.Styling;

/// <summary>Background gradient direction, mirroring RDL <c>BackgroundGradientType</c>. <see cref="None"/>
/// (the default) means a solid fill; any other value blends <c>Style.BackgroundColor</c> (start) to
/// <c>Style.BackgroundGradientEndColor</c> (end) along the given direction. <see cref="Center"/> is a radial blend.</summary>
public enum BackgroundGradientType
{
    /// <summary>No gradient — the fill is the solid <c>Style.BackgroundColor</c>. The default.</summary>
    None,

    /// <summary>Horizontal blend, start colour on the left.</summary>
    LeftRight,

    /// <summary>Vertical blend, start colour at the top.</summary>
    TopBottom,

    /// <summary>Radial blend, start colour at the centre fading outwards.</summary>
    Center,

    /// <summary>Diagonal blend from the top-left corner.</summary>
    DiagonalLeft,

    /// <summary>Diagonal blend from the top-right corner.</summary>
    DiagonalRight,

    /// <summary>Linear blend at a clockwise angle measured from the positive X axis.</summary>
    Angled,

    /// <summary>Blend from the start color at both edges to the end color in the middle.</summary>
    Reflected,

    /// <summary>Two solid regions separated at the midpoint of the gradient axis.</summary>
    Split,

}
