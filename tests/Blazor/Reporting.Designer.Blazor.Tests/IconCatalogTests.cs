using Bunit;
using FluentAssertions;
using Reporting.Designer.Blazor.Icons;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

/// <summary>
/// Toolbar icons must exist in the catalog — a missing name falls back to a plain circle (and the
/// same-size / z-order buttons were rendering as bare circles/square because these Lucide names weren't
/// in the catalog). Each here renders its real path, not the fallback.
/// </summary>
public class IconCatalogTests : Bunit.BunitContext
{
    [Fact]
    public void Render_ComponentWithEmbeddedIcon_UsesImageWithOriginalSvg()
    {
        var icon = Render<Icon>(p => p.Add(x => x.ComponentType, typeof(IconCatalogTests))
            .Add(x => x.Name, "file").Add(x => x.Size, 16));
        var image = icon.Find("img");
        const string prefix = "data:image/svg+xml;base64,";
        var source = image.GetAttribute("src")!;
        Assert.StartsWith(prefix, source);
        var svg = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(source[prefix.Length..]));
        Assert.Equal("<svg xmlns=\"http://www.w3.org/2000/svg\"><circle r=\"6\"/></svg>", svg);
        Assert.Equal("16", image.GetAttribute("width"));
        Assert.Empty(icon.FindAll("svg"));
    }

    [Fact]
    public void Render_ExportIcons_ShowDistinctGlyphsForEveryFormat()
    {
        string[] icons = ["file", "file-pdf", "file-spreadsheet", "file-word", "file-code",
            "vector-curve", "file-csv", "braces", "markdown", "list-tree"];

        var fallback = Render<Icon>(p => p.Add(x => x.Name, "unknown-icon")).Find("svg").InnerHtml;
        var glyphs = icons.Select(name => Render<Icon>(p => p.Add(x => x.Name, name)).Find("svg").InnerHtml)
            .ToArray();

        glyphs.Should().OnlyHaveUniqueItems();
        glyphs.Should().NotContain(fallback);
    }

    [Theory]
    [InlineData("move-horizontal", "M2 12h20")]   // toolbar: "mesma largura"
    [InlineData("move-vertical", "M12 2v20")]     // toolbar: "mesma altura"
    [InlineData("chevrons-up", "m17 11-5-5-5 5")] // toolbar: "trazer para a frente"
    public void Toolbar_icon_renders_its_real_path_not_the_fallback_circle(string name, string pathFragment)
    {
        var cut = Render<Icon>(p => p.Add(x => x.Name, name));

        cut.Markup.Should().Contain(pathFragment, $"'{name}' must resolve to its real Lucide path");
        cut.Markup.Should().NotContain("r='9'", "the fallback circle (r=9) means the name is missing from the catalog");
    }
}
