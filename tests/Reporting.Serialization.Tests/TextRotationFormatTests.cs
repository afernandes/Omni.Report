using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class TextRotationFormatTests
{
    [Theory]
    [InlineData(90, "Vertical")]
    [InlineData(270, "Rotate270")]
    public void Save_VerticalLabel_RoundTripsWritingMode(int angle, string mode)
    {
        var label = new LabelElement { Text = "Label", Bounds = Rectangle.Empty, Angle = angle };
        var report = new ReportDefinition("Caption", PageSetup.A4Portrait,
            DetailBand.Empty with { Elements = EquatableArray.Create<ReportElement>(label) });
        using var output = new MemoryStream();
        new RdlExporter { StrictMode = true }.Save(report, output);
        var xml = System.Text.Encoding.UTF8.GetString(output.ToArray());
        Assert.Contains($">{mode}</WritingMode>", xml);
        output.Position = 0;
        var restored = new RdlImporter { StrictMode = true }.Import(output);
        Assert.Equal(angle, Assert.IsType<LabelElement>(Assert.Single(restored.ReportHeader!.Elements)).Angle);
        Assert.Throws<RdlMigrationException>(() => new RdlImporter { StrictMode = true }
            .ImportXml(xml.TrimStart('\uFEFF').Replace($">{mode}<", ">=Fields!Angle.Value<")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Save_RotatedText_ReportsLossBeforeWritingInStrictMode(bool useBinding)
    {
        var label = new LabelElement { Text = "Label", Bounds = Rectangle.Empty, Angle = useBinding ? 0 : 180 };
        if (useBinding)
        {
            label = label with { PropertyExpressions = label.PropertyExpressions.SetItem("Angle", "180") };
        }
        var report = new ReportDefinition("Caption", PageSetup.A4Portrait,
            DetailBand.Empty with { Elements = EquatableArray.Create<ReportElement>(label) });
        using var output = new MemoryStream();
        var exporter = new RdlExporter { StrictMode = true };
        Assert.Throws<RdlMigrationException>(() => exporter.Save(report, output));
        Assert.Contains(exporter.Warnings, warning => warning.StartsWith("RDL_TEXT_ANGLE", StringComparison.Ordinal));
        Assert.Equal(0, output.Length);
    }
}
