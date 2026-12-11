using System.Text.Json.Nodes;
using System.Xml.Linq;
using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;
using Reporting.Metadata;
using Reporting.Serialization;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class AuthoringDefaultTests
{
    [Fact]
    public void Find_SharedProperty_ReturnsTheConcreteDefaultAndEarliestPhase()
    {
        var visible = Assert.IsType<ReportPropertyPath>(ReportPropertyPath.Find(typeof(LineElement), "Visible"));
        Assert.Equal(typeof(bool), visible.ValueType);
        Assert.Equal(true, visible.DefaultValue);
        Assert.Equal(ReportEvaluationPhase.Layout, visible.Phase);
        var background = Assert.IsType<ReportPropertyPath>(ReportPropertyPath.Find(typeof(LineElement), "Style.BackgroundColor"));
        Assert.Equal(ReportEvaluationPhase.Drawing, background.Phase);
        Assert.True(background.HasDefault);
        Assert.Null(background.DefaultValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Load_OmittedLineDirection_MatchesDesignerAndCodeFirst(bool json)
    {
        var report = ReportBuilder.Create("Line").Detail(b => b.Line()).Build();
        var vm = new ElementViewModel(DesignerElementKind.Line, "line");
        var descriptor = PropertyGridDescriptors.For(typeof(LineElement)).Single(d => d.Path == nameof(LineElement.Direction));
        Assert.Equal(LineDirection.Horizontal, descriptor.DefaultValue);
        Assert.Equal(LineDirection.Horizontal, Assert.IsType<LineElement>(report.Definition.Detail.Elements[0]).Direction);
        Assert.Equal(LineDirection.Horizontal, vm.LineDir);

        vm.LineDir = LineDirection.TopLeftToBottomRight;
        var definition = report.Definition with { Detail = report.Definition.Detail with { Elements = new([vm.ToElement()]) } };
        IReportSerializer format = json ? new RepJsonSerializer() : new RepxSerializer();
        using var encoded = new MemoryStream(format.SaveToBytes(definition));
        Assert.Equal(LineDirection.TopLeftToBottomRight,
            Assert.IsType<LineElement>(format.Load(encoded).Detail.Elements[0]).Direction);
        encoded.Position = 0;
        using var omitted = new MemoryStream();
        if (json)
        {
            var root = JsonNode.Parse(encoded)!;
            Assert.True(root["detail"]!["elements"]![0]!.AsObject().Remove("direction"));
            using var writer = new System.Text.Json.Utf8JsonWriter(omitted);
            root.WriteTo(writer);
            writer.Flush();
        }
        else
        {
            var root = XDocument.Load(encoded);
            root.Descendants("Direction").Single().Remove();
            root.Save(omitted);
        }
        omitted.Position = 0;
        var loaded = Assert.IsType<LineElement>(format.Load(omitted).Detail.Elements[0]);
        vm.ApplyMetaSet(descriptor, descriptor.DefaultValue);
        Assert.Equal(LineDirection.Horizontal, loaded.Direction);
        Assert.Equal(loaded.Direction, vm.LineDir);
    }

    [Theory]
    [InlineData(DesignerElementKind.Barcode, BarcodeSymbology.Code128)]
    [InlineData(DesignerElementKind.QrCode, BarcodeSymbology.QrCode)]
    public void Load_ToolboxBarcodePreset_RestoresItsSymbology(DesignerElementKind kind, BarcodeSymbology expected)
    {
        var state = new DesignerState();
        state.LoadDefinition(ReportBuilder.Create("Codes").Detail(b => b.Height(10)).Build().Definition);
        state.Report.Bands.Single(b => b.Kind == DesignerBandKind.Detail).AddElement(new ElementViewModel(kind, "code"));
        var serializer = new RepxSerializer();
        var reopened = serializer.LoadFromBytes(serializer.SaveToBytes(state.BuildDefinition()));
        var barcode = Assert.IsType<BarcodeElement>(Assert.Single(reopened.Detail.Elements));
        Assert.Equal(expected, barcode.Symbology);
        Assert.Equal(kind, ElementViewModel.FromElement(barcode).Kind);
    }
}
