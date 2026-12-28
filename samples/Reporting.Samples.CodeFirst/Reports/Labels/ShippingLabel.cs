namespace Reporting.Samples.CodeFirst.Reports;

public sealed record ShippingLabel(int Parcel)
{
    public string Reference => FormattableString.Invariant($"REF {Parcel:D6}");
    public string Tracking => FormattableString.Invariant($"OMNI-SHIP-{Parcel:D6}");
    public string Route => Parcel % 2 == 1 ? "NORTH DEPOT    /    DOCK 04" : "SOUTH DEPOT    /    DOCK 02";
}
