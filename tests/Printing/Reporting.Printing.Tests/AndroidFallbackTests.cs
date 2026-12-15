using Reporting.Layout;
using Reporting.Printing.Android;
using Xunit;

namespace Reporting.Printing.Tests;

public sealed class AndroidFallbackTests
{
    [Fact]
    public async Task PrintAsync_PortableTarget_ReportsUnsupportedWithoutSendingPages()
    {
        var driver = new AndroidPrintFrameworkPrinter();
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => driver.ListPrintersAsync());
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => driver.GetCapabilitiesAsync("Test"));
        var result = await driver.PrintAsync(new RenderedReport("Test", default), new PrintOptions("Test"));
        Assert.False(result.Succeeded);
        Assert.Equal(0, result.PagesPrinted);
        Assert.Contains("OMNIREPORT_BUILD_ANDROID", result.ErrorMessage);
    }
}
