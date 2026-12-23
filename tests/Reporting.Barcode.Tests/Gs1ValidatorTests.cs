using System.Globalization;
using Reporting.Barcode.Gs1;
using Xunit;

namespace Reporting.Barcode.Tests;

public sealed class Gs1ValidatorTests
{
    private const string Product = "(01)09520123456788";

    // GS1 Barcode Syntax Engine 1.4.1, setAIdataStr / getDataStr. Carets denote functional tokens.
    [Theory]
    [InlineData(Product, "^0109520123456788")]
    [InlineData(Product + "(17)271231(10)ABC1(21)12345", "^01095201234567881727123110ABC1^2112345")]
    [InlineData(Product + "(11)240229(15)250200(17)251231", "^0109520123456788112402291525020017251231")]
    [InlineData(Product + "(10)A/B%?&", "^010952012345678810A/B%?&")]
    [InlineData(Product + "(10)ABC", "^010952012345678810ABC")]
    [InlineData("(00)106141411234567897", "^00106141411234567897")]
    [InlineData(Product + "(21)007(17)251200", "^010952012345678821007^17251200")]
    [InlineData(Product + "(11)250100", "^010952012345678811250100")]
    public void Parse_ReferenceInput_PreservesFunctionalSeparators(string input, string expected)
    {
        var data = Gs1Validator.Parse(input).EnsureValid();
        Assert.Equal(input, data.HumanReadable);
        Assert.Equal(expected, string.Concat(data.Tokens.Select(t => t.IsFnc1 ? "^" : t.Data)));
    }

    [Theory]
    [InlineData(Product + "(17)250229", "GS109")]
    [InlineData(Product + "(17)251301", "GS109")]
    [InlineData(Product + "(10)A B", "GS108")]
    [InlineData(Product + "(21)XXXXXXXXXXXXXXXXXXXXX", "GS107")]
    [InlineData("(01)09520123456787", "GS110")]
    [InlineData("(00)106141411234567898", "GS110")]
    [InlineData("(10)LOT", "GS111")]
    [InlineData(Product + "(10)A(10)B", "GS105")]
    [InlineData(Product + "(10)A(10)A", "GS105")]
    [InlineData(Product + "(10)", "GS107")]
    [InlineData(Product + "(10)A(B)", "GS101")]
    [InlineData("(3102)000100", "GS103")]
    [InlineData("(9999)INVALID", "GS104")]
    [InlineData("(01)4006381333931", "GS107")]
    public void Parse_InvalidInput_RejectsWholeSymbol(string input, string code)
    {
        var result = Gs1Validator.Parse(input);
        Assert.Equal(code, Assert.Single(result.Issues).Code);
        Assert.Empty(result.Tokens);
        Assert.Empty(result.Fields);
        Assert.Null(result.HumanReadable);
        Assert.Throws<InvalidDataException>(() => result.EnsureValid());
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("ar-SA")]
    public void Validate_TypedValues_PreservesWallDateAndLeadingZeros(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            var date = new DateTimeOffset(2024, 2, 29, 23, 59, 0, TimeSpan.FromHours(-3));
            var data = Gs1Validator.Validate([new("01", "09520123456788"), new("17", date), new("10", "00(A)")],
                referenceYear: 2026).EnsureValid();
            Assert.Equal(Product + "(17)240229(10)00(A)", data.HumanReadable);
            Assert.False(Gs1Validator.Parse(Product + "(17)000229", referenceYear: 2075).IsValid);
            Assert.True(Gs1Validator.Parse(Product + "(17)000229", referenceYear: 2026).IsValid);
            Assert.False(Gs1Validator.Validate([new("01", "09520123456788"), new("17", new DateOnly(2077, 1, 1))],
                referenceYear: 2026).IsValid);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("96385074", "00000096385074")]
    [InlineData("036000291452", "00036000291452")]
    [InlineData("4006381333931", "04006381333931")]
    public void NormalizeGtin_ValidShortKey_PadsOnlyAfterValidation(string value, string expected)
    {
        Assert.Equal(expected, Gs1Validator.NormalizeGtin(value));
        Assert.Throws<FormatException>(() => Gs1Validator.NormalizeGtin(value[..^1] + "9"));
    }

    [Fact]
    public void Validate_DigitalLink_ValidatesFieldsWithoutFnc1()
    {
        Assert.Empty(Gs1Validator.Parse(Product, Gs1Target.DigitalLinkQr).EnsureValid().Tokens);
        Assert.False(Gs1Validator.Parse("(00)106141411234567897", Gs1Target.DigitalLinkDataMatrix).IsValid);
        Assert.False(Gs1Validator.Supports(Gs1Target.Code128, Gs1Profile.RetailPointOfSale));
        Assert.False(Gs1Validator.Supports(Gs1Target.DigitalLinkQr, Gs1Profile.GeneralDistribution));
    }
}
