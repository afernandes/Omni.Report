namespace Reporting.Styling;

/// <summary>Independent border edges in a style declaration.</summary>
[Flags]
public enum BorderEdges
{
    /// <summary>No members.</summary>
    None = 0,
    /// <summary>Left.</summary>
    Left = 1 << 0,
    /// <summary>Top.</summary>
    Top = 1 << 1,
    /// <summary>Right.</summary>
    Right = 1 << 2,
    /// <summary>Bottom.</summary>
    Bottom = 1 << 3,
    /// <summary>Every member.</summary>
    All = Left | Top | Right | Bottom
}
