using Reporting.CodeFirst;

namespace ReportComponentLibrary;

public static class SampleBadgeExtensions
{
    public static BandContent SampleBadge(this BandContent band, string caption) =>
        band.Element(new SampleBadgeElement { Caption = caption });
}
