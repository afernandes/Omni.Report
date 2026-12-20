using FluentAssertions;
using Reporting.Bands;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public class ReportStyleEditorTests
{
    private static readonly Style Reference = new() { BasedOn = "Base" };

    [Fact]
    public void WithStyles_ChainedOperations_PreservesRuntimeAndEffectiveValues()
    {
        var source = ReportBuilder.Create("Report")
            .NamedStyle("Base", s => s with { Format = "C", WordWrap = false })
            .ReportHeader(h => h.Text("Fields.Price").BasedOn("Base"))
            .Build();
        var changed = source.WithStyles(editor => editor.Duplicate("Base", "Copy")
            .Rename("Base", "Amount").Replace("Amount", "Copy").Remove("Copy"));

        changed.DataSources.Should().BeSameAs(source.DataSources);
        source.Definition.NamedStyles.Should().ContainKey("Base");
        changed.Definition.NamedStyles.Should().BeEmpty();
        var style = changed.Definition.ReportHeader!.Elements.Single().Style;
        style.BasedOn.Should().BeNull();
        style.Format.Should().Be("C");
        style.WordWrap.Should().BeFalse();
    }

    [Fact]
    public void Rename_NestedRulesCellsAndRuns_UpdatesEveryReference()
    {
        var rule = new ConditionalFormat("true", Reference);
        var rich = new TextBoxElement
        {
            Expression = "0",
            Paragraphs = new([new TextParagraph(new([new TextRun("Price", Reference)]))]),
            ConditionalFormats = new([rule])
        };
        var table = new TablixElement { Cells = new([new TablixCell(0, 0, rich)]) };
        var box = new RectangleElement { Children = new([table]) };
        var report = ReportDefinition.Empty("Report") with
        {
            Detail = DetailBand.Empty with { Elements = new([box]), ConditionalFormats = new([rule]) }
        };
        var editor = new ReportStyleEditor(report).Set("Base", Style.Default).Set("Child", Reference);
        editor.FindUses("Base").Should().HaveCount(4);
        editor.Rename("Base", "New");
        var uses = editor.FindUses("New");
        uses.Should().HaveCount(4);
        uses.Count(x => x.ElementId == table.Id).Should().Be(2);
        editor.Definition.NamedStyles["Child"].BasedOn.Should().Be("New");
    }

    [Fact]
    public void Remove_DerivedStyleAndLocalOverride_PreservesInheritanceAndExplicitDefaults()
    {
        var text = new TextBoxElement { Expression = "0", Style = new Style { BasedOn = "Child" } };
        var report = ReportDefinition.Empty("Report") with { Detail = DetailBand.Empty with { Elements = new([text]) } };
        var editor = new ReportStyleEditor(report)
            .Set("Base", new Style { HorizontalAlignment = HorizontalAlignment.Right, Format = "N2" })
            .Set("Child", Reference with { HorizontalAlignment = HorizontalAlignment.Left });
        editor.FindUses("Base").Should().ContainSingle(u => u.Inherited && u.ElementId == text.Id);
        editor.Remove("Base");
        var child = editor.Definition.NamedStyles["Child"];
        child.BasedOn.Should().BeNull();
        child.Format.Should().Be("N2");
        child.LocalHorizontalAlignment.Should().Be(HorizontalAlignment.Left);
        editor.Definition.Detail.Elements.Single().Style.BasedOn.Should().Be("Child");
    }

    [Fact]
    public void Edit_InvalidOperations_LeavesDraftUnchanged()
    {
        var editor = new ReportStyleEditor(ReportDefinition.Empty("Report"))
            .Set("Base", Style.Default).Set("Child", Reference);
        var original = editor.Definition;
        Assert.Throws<InvalidOperationException>(() => editor.Replace("Base", "Child"));
        Assert.Throws<InvalidOperationException>(() => editor.Set("Base", new Style { BasedOn = "Child" }));
        Assert.Throws<ArgumentException>(() => editor.Rename("Base", "Child"));
        Assert.Throws<ArgumentException>(() => editor.Replace("Base", "Unknown"));
        editor.Definition.Should().BeSameAs(original);
    }
}
