using Reporting.Barcode.Gs1;
using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class DigitalLinkTests
{
    private const string Product = "(01)09520123456788";
    private static readonly Gs1DigitalLink Resolver = new("https://example.org/products/");

    [Theory]
    [InlineData("http://example.org")]
    [InlineData("https://user:pwd@example.org")]
    [InlineData("https://example.org?x")]
    [InlineData("https://example.org#fragment")]
    [InlineData("https://example.org/%2e%2e")]
    [InlineData("https://example.org/path/../other")]
    [InlineData("https://example.org//other")]
    [InlineData("https://example.org:8443")]
    [InlineData("https://127.0.0.1")]
    [InlineData("https://example.org/other host")]
    public void Constructor_InvalidBase_RejectsConfiguration(string prefix)
    {
        Assert.Throws<ArgumentException>(() => new Gs1DigitalLink(prefix));
    }

    [Theory]
    [InlineData(Gs1Target.DigitalLinkDataMatrix)]
    [InlineData(Gs1Target.DigitalLinkQr)]
    public void Encode_ReorderedFields_ReturnsReferenceUri(Gs1Target target)
    {
        var data = Gs1Validator.Parse("(17)271231(21)00123" + Product + "(15)261231(10)A/B%?&(11)240229", target);
        const string expected = "https://example.org/products/01/09520123456788/10/A%2FB%25%3F%26/21/00123?11=240229&15=261231&17=271231";
        var result = Gs1Encoder.Encode(data, digitalLink: Resolver);
        Assert.NotNull(result.Geometry);
        Assert.Equal(expected, result.DigitalLinkUri);
        Assert.Empty(data.Tokens);
        Assert.Equal("GS112", Gs1Encoder.Encode(data).ErrorCode);
        Assert.Equal("GS122", Gs1Encoder.Encode(Gs1Validator.Parse(Product + "(10)..", target), digitalLink: Resolver).ErrorCode);
        Assert.Equal("https://example.org/products/01/09520123456788", Resolver.Build(Gs1Validator.Parse(Product, target)));
    }

    [Fact]
    public void Encode_ReservedCharacters_EscapesExactlyOnce()
    {
        var data = Gs1Validator.Validate([new("01", "09520123456788"), new("10", "A%2F+()/&?")], Gs1Target.DigitalLinkQr);
        Assert.EndsWith("/10/A%252F%2B%28%29%2F%26%3F", Resolver.Build(data));
        Assert.Throws<ArgumentException>(() => Resolver.Build(Gs1Validator.Parse(Product)));
    }
}
