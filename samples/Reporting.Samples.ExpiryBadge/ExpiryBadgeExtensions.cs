using Reporting.CodeFirst;

namespace Reporting.Samples.ExpiryBadge;

public static class ExpiryBadgeExtensions
{
    public static BandContent ExpiryBadge(this BandContent band, DateOnly? expiresOn,
        BadgeDateFormat format = BadgeDateFormat.Iso, bool showCaption = true) =>
        band.Element(new ExpiryBadgeElement { ExpiresOn = expiresOn, DateFormat = format, ShowCaption = showCaption });
}
