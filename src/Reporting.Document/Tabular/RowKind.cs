namespace Reporting.Layout.Tabular;

/// <summary>Logical role of a rendered row, independent of its translated content.</summary>
public enum RowKind
{
    /// <summary>Page or table column headers.</summary>
    Header,
    /// <summary>Data record or unclassified row.</summary>
    Detail,
    /// <summary>Start of a group.</summary>
    GroupHeader,
    /// <summary>Group footer or matrix subtotal.</summary>
    Subtotal,
    /// <summary>Report footer or matrix grand total.</summary>
    Total,
    /// <summary>Report heading.</summary>
    Title,
    /// <summary>End of a physical page.</summary>
    PageFooter,
}
