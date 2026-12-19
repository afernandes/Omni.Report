using System.Text;
using System.Xml;
using Reporting.DataSources.Xml;
using Xunit;

namespace Reporting.DataSources.Providers.Tests;

public sealed class XmlResourceTests
{
    private static MemoryStream Input(string text) => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task SampleAsync_NamespacedItems_DiscoversAttributesAndOptionalValues()
    {
        using var stream = Input("""
            <orders xmlns="urn:shop" xmlns:a="urn:extra">
              <item id="001"><name>Tea</name><name>Green</name><price>12.50</price></item>
              <item id="002"><name>Coffee</name><a:name>Dark</a:name><discount>1.20</discount></item>
            </orders>
            """);
        var snapshot = await new XmlResource().SampleAsync(stream, "", 10, 4096, default);
        Assert.True(stream.CanRead);
        Assert.Equal(XmlSourcePath.Create("orders/item", "urn:shop"), snapshot.Collections[0]);
        Assert.Equal(2, snapshot.Rows.Count);
        Assert.Equal("001", snapshot.Rows[0]["@id"]);
        Assert.Equal("Green", snapshot.Rows[0][XmlSourcePath.Create("name[2]", "urn:shop")]);
        Assert.Equal("Dark", snapshot.Rows[1][XmlSourcePath.Create("name", "urn:extra")]);
        var discount = XmlSourcePath.Create("discount", "urn:shop");
        Assert.Null(snapshot.Rows[0][discount]);
        Assert.Equal(typeof(decimal), snapshot.Fields.Single(field => field.Name == discount).Type);
        Assert.Equal(1.20m, SourceCatalog.ConvertValue(snapshot.Rows[1][discount], typeof(decimal), "Discount"));
    }

    [Fact]
    public async Task SampleAsync_ScalarCollection_RespectsRowLimitAndExactPath()
    {
        using var stream = Input("<r><other><v>skip</v></other><v><![CDATA[one]]></v><v>two</v></r>");
        var result = await new XmlResource().SampleAsync(stream, "r/v", 1, 256, default);
        Assert.Equal("one", Assert.Single(result.Rows)["#text"]);
    }

    [Fact]
    public async Task SampleAsync_OverBudgetOrTooDeep_RejectsDocument()
    {
        using var stream = Input("<root/>");
        await Assert.ThrowsAsync<XmlSampleLimitException>(() => new XmlResource().SampleAsync(stream, "", 1, 6, default));
        using var deep = Input(string.Concat(System.Linq.Enumerable.Repeat("<a>", 65)) + string.Concat(System.Linq.Enumerable.Repeat("</a>", 65)));
        await Assert.ThrowsAsync<InvalidDataException>(() => new XmlResource().SampleAsync(deep, "", 1, 4096, default));
    }

    [Theory]
    [InlineData("<!DOCTYPE items SYSTEM 'https://example.invalid/items.dtd'><items/>")]
    [InlineData("<!DOCTYPE items [<!ENTITY x 'value'>]><items>&x;</items>")]
    [InlineData("<items><item></items>")]
    public async Task SampleAsync_ProhibitedOrMalformedXml_RejectsBeforeSampling(string text)
    {
        using var input = Input(text);
        await Assert.ThrowsAsync<XmlException>(() => new XmlResource().SampleAsync(input, "", 1, 1024, default));
    }

    [Fact]
    public async Task DiscoverAsync_MissingSelector_OffersAlternativeWithoutSubstitution()
    {
        var source = XmlResource.Create("items", "Items", _ => true,
            _ => ValueTask.FromResult<Stream>(Input("<root><item id='1'/></root>")), "root/missing");
        var result = await new SourceCatalog([source]).DiscoverAsync(source.Bind(), new Dictionary<string, object?>());
        Assert.Empty(result.Rows);
        Assert.Contains("root/item", result.Collections);
    }

    [Fact]
    public async Task ReadAsync_EarlyExit_StreamsAndReleasesInput()
    {
        var input = Input("<r>" + string.Concat(System.Linq.Enumerable.Repeat("<v>value</v>", 100000)) + "</r>");
        var source = XmlResource.Create("items", "Items", _ => true, _ => ValueTask.FromResult<Stream>(input));
        var reader = await source.Open(new("r/v", new Dictionary<string, object?>(), SourceOperation.Execute, null, null), default);
        await using (var rows = reader.ReadAsync().GetAsyncEnumerator())
        {
            Assert.True(await rows.MoveNextAsync());
            Assert.Equal("value", rows.Current[0]);
            Assert.True(input.Position < input.Length);
        }
        Assert.False(input.CanRead);
    }

    [Theory]
    [InlineData("<r><item/></r>")]
    [InlineData("<!DOCTYPE r SYSTEM 'https://example.invalid/secret'><r/>")]
    public async Task ReadAsync_MissingOrProhibitedXml_FailsWithoutExposingSource(string xml)
    {
        var source = XmlResource.Create("items", "Items", _ => true, _ => ValueTask.FromResult<Stream>(Input(xml)));
        var reader = await source.Open(new("r/v", new Dictionary<string, object?>(), SourceOperation.Execute, null, null), default);
        await using var rows = reader.ReadAsync().GetAsyncEnumerator();
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => rows.MoveNextAsync().AsTask());
        Assert.DoesNotContain("secret", error.Message);
    }
}
