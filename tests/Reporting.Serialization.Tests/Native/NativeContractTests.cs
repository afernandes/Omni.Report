using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class NativeContractTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_ExistingModel_PreservesDefinitionAndBytes(bool minimal)
    {
        var definition = minimal ? Fixtures.MinimalReport() : Fixtures.KitchenSink();
        var serializer = new OmniJsonSerializer();
        var bytes = serializer.SaveToBytes(definition);
        var loaded = serializer.LoadFromBytes(bytes);
        Assert.Equal(definition, loaded);
        Assert.Equal(bytes, serializer.SaveToBytes(loaded));
    }
}
