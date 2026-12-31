using Reporting.Common;
using Reporting.Globalization;
using Reporting.Parameters;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class TranslationContractTests
{
    [Fact]
    public void Save_ReviewedCatalog_RoundTripsOriginalTextAndEmptyTranslation()
    {
        var definition = ReportDefinition.Empty("Orders") with
        {
            Parameters = EquatableArray.Create(new ReportParameter("Start", typeof(string), "From") { PromptKey = "range.start" }),
            Translations = EquatableArray.Create(new ReportTranslation("es", "range.start", "From", ""))
        };
        var package = new OmniPackageSerializer();
        var bytes = package.SaveToBytes(definition);
        var loaded = package.LoadFromBytes(bytes);
        Assert.Equal(definition, loaded);
        Assert.Equal(bytes, package.SaveToBytes(loaded));
    }

    [Fact]
    public void Save_DuplicateLanguageAndKey_RejectsAmbiguousCatalog()
    {
        var definition = ReportDefinition.Empty("Orders") with
        {
            Translations = EquatableArray.Create(new ReportTranslation("en-US", "price", "Cost", "Rate"),
                new ReportTranslation("en-us", "price", "Cost", "Amount"))
        };
        Assert.Throws<FormatException>(() => new OmniPackageSerializer().SaveToBytes(definition));
    }
}
