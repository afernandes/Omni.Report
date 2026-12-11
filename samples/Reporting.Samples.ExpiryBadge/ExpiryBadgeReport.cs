using Reporting.CodeFirst;

namespace Reporting.Samples.ExpiryBadge;

public static class ExpiryBadgeReport
{
    public static Report Build() => ReportBuilder.Create("Expiry badge")
        .Detail(detail => detail.Height(28)
            .ExpiryBadge(new DateOnly(2030, 6, 30)).At(12, 6)
            .Bind("Style.Border.Top.Color", "'#B45309'"))
        .Build();
}
