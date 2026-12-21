using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class ContainerRotationFormatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_NestedFrames_PreservesLocalGeometryAndAngles(bool xml)
    {
        IReportSerializer serializer = xml ? new RepxSerializer() : new RepJsonSerializer();
        var child = new RectangleElement { Bounds = new(2.Mm(), 3.Mm(), 8.Mm(), 10.Mm()), Angle = 270 };
        var parent = new RectangleElement
        {
            Bounds = new(5.Mm(), 0.Mm(), 35.Mm(), 60.Mm()),
            Angle = 90,
            Children = EquatableArray.Create<ReportElement>(child)
        };
        var report = new ReportDefinition("Frame", PageSetup.A4Portrait,
            DetailBand.Empty with { Elements = EquatableArray.Create<ReportElement>(parent) });
        var restored = serializer.LoadFromBytes(serializer.SaveToBytes(report));
        Assert.Equal(parent, Assert.Single(restored.Detail.Elements));
        using var output = new MemoryStream();
        Assert.Throws<RdlMigrationException>(() => new RdlExporter { StrictMode = true }.Save(report, output));
        Assert.Equal(0, output.Length);
    }
}
