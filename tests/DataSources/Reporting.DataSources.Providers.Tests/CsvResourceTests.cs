using System.Text;
using Reporting.Data;
using Reporting.DataSources.Csv;
using Xunit;

namespace Reporting.DataSources.Providers.Tests;

public sealed class CsvResourceTests
{
    private static Task<SourceSnapshot> Sample(string text, DelimitedTextOptions? options = null, string culture = "pt-BR")
        => new CsvResource().SampleAsync(new MemoryStream(Encoding.UTF8.GetBytes(text)),
            options ?? new(';'), culture, 50, 1024 * 1024, default);

    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF")]
    public async Task SampleAsync_QuotedRecords_PreservesCodesAndInfersNullableDecimal(string prefix)
    {
        var sample = await Sample(prefix + "Code;Title;Price;Date\r\n001;\"A; \"\"B\"\"\r\nC\";;31/12/2026\r\n002;Café;12,50;01/01/2027");
        Assert.Equal([typeof(string), typeof(string), typeof(decimal), typeof(DateTime)], sample.Fields.Select(field => field.Type));
        Assert.Equal("001", sample.Rows[0]["Code"]);
        Assert.Equal("A; \"B\"\r\nC", sample.Rows[0]["Title"]);
        Assert.Null(sample.Rows[0]["Price"]);
        Assert.Equal("Café", sample.Rows[1]["Title"]);
    }

    [Fact]
    public async Task SampleAsync_HeaderlessSingleQuotes_KeepsFirstRowAndGeneratesNames()
    {
        var result = await Sample("1|'a|b'|''\n2|'don''t'|", new('|', '\'', false));
        Assert.Equal(["Column1", "Column2", "Column3"], result.Fields.Select(field => field.Name));
        Assert.Equal("a|b", result.Rows[0][1]);
        Assert.Equal("", result.Rows[0][2]);
        Assert.Equal("don't", result.Rows[1][1]);
        Assert.Null(result.Rows[1][2]);
    }

    [Theory]
    [InlineData("A;a\nprivate;2", 1)]
    [InlineData("A;\nprivate;2", 1)]
    [InlineData("A;B\r\n\"x\r\ny\";2\r\nprivate", 4)]
    [InlineData("A\n\"private", 2)]
    [InlineData("A\n\"private\"x", 2)]
    [InlineData("A\npri\"vate", 2)]
    public async Task SampleAsync_InvalidRecord_ReportsLineWithoutPrivateContent(string input, int line)
    {
        var error = await Assert.ThrowsAsync<DelimitedTextException>(() => Sample(input));
        Assert.Equal(line, error.Line);
        Assert.DoesNotContain("private", error.ToString());
    }

    [Fact]
    public async Task SampleAsync_Latin1WithTab_DecodesTextWithoutQuoteProcessing()
    {
        using var stream = new MemoryStream(Encoding.Latin1.GetBytes("Product\tName\n1\t\"Café\""));
        var result = await new CsvResource().SampleAsync(stream, new('\t', null, true, "iso-8859-1"), "", 1, 100, default);
        Assert.Equal("\"Café\"", result.Rows[0]["Name"]);
    }

    [Fact]
    public async Task SampleAsync_SplitUtf8SequenceAndEscapedQuote_PreservesDataAcrossChunks()
    {
        var text = new string('x', 4092) + "é" + new string('y', 4094);
        var sample = await Sample("A\n\"" + text + "\"\"end\"");
        Assert.Equal(text + "\"end", Assert.Single(sample.Rows)["A"]);
    }

    [Fact]
    public async Task SampleAsync_LargeInput_StopsBeforeReadingTheEntireStream()
    {
        var bytes = Encoding.UTF8.GetBytes("Id;Amount\n" + string.Concat(System.Linq.Enumerable.Repeat("001;12,50\n", 100000)));
        using var stream = new MemoryStream(bytes);
        var reader = new CsvResource();
        var sample = await reader.SampleAsync(stream, new(';'), "pt-BR", 50, 8192, default);
        Assert.Equal(50, sample.Rows.Count);
        Assert.InRange(stream.Position, 1, 4096);
        stream.Position = 0;
        await Assert.ThrowsAsync<DelimitedTextException>(() => reader.SampleAsync(stream, new(';'), "", 50, 100, default));
        Assert.Equal(101, stream.Position);
        stream.Position = 0;
        await Assert.ThrowsAsync<OperationCanceledException>(() => reader.SampleAsync(stream, new(';'), "", 50, 100, new(true)));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public async Task Resolve_ExplicitProjection_UsesFreshStreamAndDisposesOnEarlyExit()
    {
        MemoryStream? stream = null;
        var entry = CsvResource.Create("items", "Items", _ => true, _ =>
        {
            stream = new MemoryStream("Id;Amount\n001;12,50\n002;5,25"u8.ToArray());
            return ValueTask.FromResult<Stream>(stream);
        }, new(';'), "pt-BR");
        var catalog = new SourceCatalog([entry]);
        var binding = entry.Bind() with
        {
            Paths = new(new Dictionary<string, string> { ["Cost"] = "Amount" })
        };
        var source = new DataSourceDefinition("Items", Fields: new(new[]
        {
            new DataField("Id", typeof(string)), new DataField("Cost", typeof(decimal))
        }))
        { Binding = binding };
        var registry = new DataSourceRegistry { Catalog = catalog }.Resolve([source], new Dictionary<string, object?>());
        Assert.Null(stream);
        await foreach (var row in registry.Get("Items").ReadAsync())
        {
            Assert.Equal("001", row["Id"]);
            Assert.Equal(12.50m, row["Cost"]);
            break;
        }
        Assert.False(stream!.CanRead);
    }
}
