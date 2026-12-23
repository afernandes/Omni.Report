namespace Reporting.Barcode;

/// <summary>Dimensions exclude the surrounding blank modules. Leave both dimensions unset for automatic sizing.</summary>
public sealed record DataMatrixOptions
{
    public DataMatrixShape Shape { get; init; }
    public int? Columns { get; init; }
    public int? Rows { get; init; }
    public int QuietZoneModules { get; init; } = 1;
    public DataMatrixTextEncoding TextEncoding { get; init; } = DataMatrixTextEncoding.Utf8;

    internal void Validate()
    {
        if (!Enum.IsDefined(Shape)) throw new ArgumentOutOfRangeException(nameof(Shape));
        if (!Enum.IsDefined(TextEncoding)) throw new ArgumentOutOfRangeException(nameof(TextEncoding));
        ArgumentOutOfRangeException.ThrowIfLessThan(QuietZoneModules, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(QuietZoneModules, (int.MaxValue - 144) / 2);
        if (Rows.HasValue != Columns.HasValue)
            throw new ArgumentException("Set both rows and columns or leave both unset.");
    }
}
