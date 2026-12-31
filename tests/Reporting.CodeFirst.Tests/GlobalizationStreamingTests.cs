using System.Globalization;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed class GlobalizationStreamingTests
{
    [Fact]
    public async Task StreamPagesAsync_OverlappingTenants_IsolatesLocalesValuesAndProviderCaches()
    {
        const int count = 2000;
        var template = ReportBuilder.Create("Sales").Language("en-US")
            .DataSource("Sales", Enumerable.Range(1, count).Select(id => new { Id = id, Amount = 1234.50m }))
            .DetailDataSet("Sales")
            .Message("line", "Line {0} {1:N2}")
            .Detail(band => band.Height(6).Text("Tr('line', Fields.Id, Fields.Amount)")
                .Id("row").Bounds(0, 0, 165, 6)).Build();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int active = 0;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        async Task RunAsync(string tenant, string user, string language, string format)
        {
            int calls = 0;
            var prefix = $"{tenant}/{user}/{language}";
            var request = new PaginationRequest
            {
                Definition = template.TemplateDefinition,
                DataSources = template.DataSources,
                Language = new ReportLanguage(language, format)
                {
                    Lookup = (key, culture) =>
                    {
                        if (key != "line") return null;
                        Assert.Equal(language, culture.Name);
                        Interlocked.Increment(ref calls);
                        return prefix + " {0} {1:N2}";
                    }
                }
            };
            var amount = 1234.50m.ToString("N2", CultureInfo.GetCultureInfo(format));
            int seen = 0;
            await foreach (var page in new ReportPaginator().StreamPagesAsync(request, timeout.Token))
            {
                if (seen == 0)
                {
                    if (Interlocked.Increment(ref active) == 4) gate.TrySetResult();
                    await gate.Task.WaitAsync(timeout.Token);
                }
                foreach (var line in page.Primitives.OfType<DrawTextPrimitive>())
                {
                    Assert.Equal($"{prefix} {++seen} {amount}", line.Text);
                }
            }
            Assert.Equal(count, seen);
            Assert.Equal(1, calls);
        }

        await Task.WhenAll(
            RunAsync("A", "One", "pt-BR", "pt-BR"),
            RunAsync("B", "One", "pt-BR", "en-US"),
            RunAsync("A", "Two", "pt-BR", "en-US"),
            RunAsync("B", "Two", "de-DE", "de-DE"));
        Assert.Equal("Line {0} {1:N2}", template.Definition.Messages["line"]);
    }

    [Theory]
    [InlineData("Tr('line', Fields.Id)")]
    [InlineData("ReportLanguage()")]
    [InlineData("ReportCulture()")]
    public async Task StreamPagesAsync_ContextFunctions_EmitBeforeSourceExhaustion(string expression)
    {
        int read = 0;
        var rows = Enumerable.Range(1, 2000).Select(id =>
        {
            Interlocked.Increment(ref read);
            return new { Id = id };
        });
        var report = ReportBuilder.Create("Rows").DataSource("Rows", rows).DetailDataSet("Rows")
            .Message("line", "Line {0}").Detail(band => band.Height(6)
                .Text(expression).Bounds(0, 0, 100, 6)).Build();
        var request = new PaginationRequest
        {
            Definition = report.Definition,
            DataSources = report.DataSources,
            Language = new ReportLanguage("pt-BR", "en-US")
        };
        await using var pages = new ReportPaginator().StreamPagesAsync(request).GetAsyncEnumerator();
        Assert.True(await pages.MoveNextAsync());
        Assert.InRange(Volatile.Read(ref read), 1, 1999);
    }

    [Fact]
    public void Tr_RepeatedPattern_PreservesEscapesFormattingAndSizeLimit()
    {
        var messages = new ReportLanguage("en-US", "en-US").Bind([], messages: new Dictionary<string, string>
        {
            ["line"] = "{{{1:N2}}} {0} {0}",
            ["limit"] = "{0}!"
        });
        Assert.Equal("{1,234.50} {1} {1}", messages.Tr("line", "{1}", 1234.50m));
        Assert.Equal("{2.00} A A", messages.Tr("line", "A", 2m));
        Assert.Throws<FormatException>(() => messages.Tr("line", "A"));
        Assert.Throws<FormatException>(() => messages.Tr("limit", new string('a', 65536)));
    }

    [Fact]
    public void ForExecution_DynamicKeys_LimitsRetentionAndKeepsCachedMissesLocal()
    {
        int calls = 0;
        var provider = new ReportLanguage("fr") { Lookup = (_, _) => { calls++; return null; } };
        var run = provider.ForExecution();
        for (int i = 0; i < TranslationCatalog.MaxRows; i++)
        {
            run.Lookup!($"row{i}", run.Language);
        }
        run.Lookup!("row0", run.Language);
        run.Lookup("extra", run.Language);
        run.Lookup("extra", run.Language);
        Assert.Equal(TranslationCatalog.MaxRows + 2, calls);
        provider.ForExecution().Lookup!("row0", run.Language);
        Assert.Equal(TranslationCatalog.MaxRows + 3, calls);
    }
}
