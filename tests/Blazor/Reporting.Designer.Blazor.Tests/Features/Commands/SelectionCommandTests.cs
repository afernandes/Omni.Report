using Reporting.CodeFirst;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Output.Pdf;
using Reporting.Output.Svg;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class SelectionCommandTests
{
    private readonly DesignerState _state = new();
    private readonly BandViewModel _band;
    private readonly SelectionCommands _commands;

    public SelectionCommandTests()
    {
        _state.ReplaceActiveReport(new ReportDefinitionViewModel("Orders"));
        _band = _state.Report.FindBand(DesignerBandKind.Detail)!;
        _commands = new SelectionCommands(_state);
        for (int i = 0; i < 4; i++)
        {
            _band.AddElement(new ElementViewModel(DesignerElementKind.Label, $"label-{i}")
            {
                Width = Unit.FromMm(20),
                Height = Unit.FromMm(5)
            });
        }
        _state.SelectMany([_band.Elements[1], _band.Elements[3]]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Delete_NonAdjacentSelection_RestoresOriginalOrderInOneStep(bool cut)
    {
        var original = _band.Elements.ToArray();
        _commands.Delete(cut);
        Assert.Equal(2, _band.Elements.Count);
        Assert.Equal(cut ? 2 : 0, _state.Clipboard.Count);
        Assert.True(_state.History.Undo());
        Assert.Equal(original, _band.Elements.ToArray());
        Assert.False(_state.History.CanUndo);
        Assert.True(_state.History.Redo());
        Assert.Equal([original[0], original[2]], _band.Elements.ToArray());
    }

    [Fact]
    public async Task Paste_ConditionalGradient_PreservesIndependentRuleAcrossHistoryAndBothFormats()
    {
        var original = new ConditionalFormatRule
        {
            Condition = "1 = 1",
            BackgroundColor = Color.Red,
            BackgroundGradientEndColor = Color.Blue,
            BackgroundGradientAngle = 37,
            BackgroundGradient = BackgroundGradientType.Reflected,
            Bold = true,
            Italic = true
        };
        _band.Elements[1].ConditionalFormats.Add(original);
        _commands.Copy();
        _commands.Paste(false);
        Assert.True(_state.History.Undo());
        Assert.Equal(4, _band.Elements.Count);
        Assert.True(_state.History.Redo());
        var copy = Assert.Single(_band.Elements.Skip(4).SelectMany(e => e.ConditionalFormats));
        Assert.NotSame(original, copy);
        original.BackgroundGradientAngle = 90;
        Assert.Equal(37, copy.BackgroundGradientAngle);
        original.BackgroundGradient = BackgroundGradientType.None;
        var report = _state.BuildDefinition();
        var xml = new RepxSerializer();
        var json = new RepJsonSerializer();
        foreach (var definition in new[]
        {
            xml.LoadFromBytes(xml.SaveToBytes(report)),
            json.LoadFromBytes(json.SaveToBytes(report))
        })
        {
            var band = ReportDefinitionViewModel.FromDefinition(definition).FindBand(DesignerBandKind.Detail)!;
            var rule = Assert.Single(band.Elements.Skip(4).SelectMany(e => e.ConditionalFormats));
            Assert.Equal(BackgroundGradientType.Reflected, rule.BackgroundGradient);
            Assert.Equal(37, rule.BackgroundGradientAngle);
            Assert.Equal(Color.Blue, rule.BackgroundGradientEndColor);
            Assert.True(rule.Bold && rule.Italic);
            var pages = await new Report(definition, new()).PaginateAsync();
            var svg = new SvgExporter().RenderPage(pages.Pages[0]).SvgMarkup;
            Assert.Contains("linearGradient", svg);
            using var pdf = new MemoryStream();
            new SkiaPdfExporter().Export(pages, pdf);
            Assert.Contains("/Shading", System.Text.Encoding.Latin1.GetString(pdf.ToArray()));
        }
    }

    [Fact]
    public void Delete_MixedLockedSelection_LeavesAllItemsAndClipboardUnchanged()
    {
        _band.Elements[1].IsLocked = true;
        _commands.Delete(cut: true);
        Assert.Empty(_state.Clipboard);
        Assert.Equal(4, _band.Elements.Count);
        Assert.False(_state.History.CanUndo);
        _commands.Copy();
        Assert.Equal(2, _state.Clipboard.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paste_MultipleItemsAndBandGrowth_UndoesTogether(bool duplicate)
    {
        _band.Height = Unit.FromMm(2);
        _commands.Copy();
        _commands.Paste(duplicate);
        Assert.Equal(6, _band.Elements.Count);
        Assert.Equal(Unit.FromMm(5), _band.Height);
        Assert.True(_state.History.Undo());
        Assert.Equal(4, _band.Elements.Count);
        Assert.Equal(Unit.FromMm(2), _band.Height);
        Assert.False(_state.History.CanUndo);
    }

    [Fact]
    public void Push_LaterCommandFails_RevertsPreviousChangesAndPreservesHistory()
    {
        var element = _band.Elements[0];
        var move = new MoveElementCommand(element, Unit.FromMm(10), Unit.Zero);
        var missing = new ElementViewModel(DesignerElementKind.Label, "missing");
        var action = new CompositeCommand("Edit", [move, new RemoveElementCommand(_band, missing)]);
        Assert.Throws<InvalidOperationException>(() => _state.History.Push(action));
        Assert.Equal(Unit.Zero, element.X);
        Assert.False(_state.History.CanUndo);
    }
}
