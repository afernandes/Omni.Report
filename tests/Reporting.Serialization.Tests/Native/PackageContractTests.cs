using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Parameters;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class PackageContractTests
{
    private static readonly OmniJsonSerializer Json = new();
    private static readonly OmniPackageSerializer Package = new();

    [Fact]
    public void Save_SharedImagesAndScript_WritesDetachedResourcesAndRestoresReport()
    {
        var image = new ImageElement { Source = ImageSourceKind.Inline, InlineData = new(new byte[] { 1, 2, 3 }) };
        var definition = ReportDefinition.Empty("Images");
        definition = definition with
        {
            Scripts = EquatableArray.Create(new ReportScript("Main", "lua", "error('never execute this')")),
            Detail = definition.Detail with
            {
                Elements = EquatableArray.Create<ReportElement>(image, image with { Id = "second" })
            }
        };
        var bytes = Package.SaveToBytes(definition);
        using var archive = new ZipArchive(new MemoryStream(bytes));
        Assert.Single(archive.Entries, entry => entry.FullName.StartsWith("resources/", StringComparison.Ordinal));
        Assert.NotNull(archive.GetEntry("scripts/script-0001.lua"));
        using var reader = new StreamReader(archive.GetEntry("report.json")!.Open());
        var text = reader.ReadToEnd();
        Assert.DoesNotContain("never execute this", text);
        Assert.DoesNotContain("base64", text);
        var restored = Package.LoadFromBytes(bytes);
        Assert.Equal(definition, restored);
        Assert.Equal(bytes, Package.SaveToBytes(restored));
    }

    [Fact]
    public void Load_ReceiptProject_ResolvesAttachedLuaWithoutExecuting()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Receipt");
        using var stream = new MemoryStream();
        ZipFile.CreateFromDirectory(directory, stream);
        var definition = Package.LoadFromBytes(stream.ToArray());
        Assert.True(definition.PageSetup.IsContinuous);
        Assert.Contains("function Heading()", Assert.Single(definition.Scripts).Source);
        Assert.Equal(definition, Package.LoadFromBytes(Package.SaveToBytes(definition)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_InvoiceWithWatermark_RestoresPageAndElements(bool dynamicMarks)
    {
        var report = dynamicMarks ? Sample26_WatermarkedInvoice.BuildCopies() : Sample26_WatermarkedInvoice.Build();
        var original = report.Definition;
        Assert.Equal(original, Package.LoadFromBytes(Package.SaveToBytes(original)));
    }

    [Theory]
    [InlineData("../other.json")]
    [InlineData("MANIFEST.JSON")]
    [InlineData("scripts/../other.lua")]
    [InlineData("scripts/CON.txt")]
    [InlineData("resources/unreferenced.png")]
    public void Load_UnexpectedArchiveEntry_RejectsPackage(string name)
    {
        using var stream = new MemoryStream();
        Package.Save(Fixtures.MinimalReport(), stream);
        stream.Position = 0;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            archive.CreateEntry(name);
        }
        Assert.Throws<FormatException>(() => Package.LoadFromBytes(stream.ToArray()));
    }

    [Fact]
    public void Save_TooLarge_LeavesDestinationIntact()
    {
        var limited = new OmniPackageSerializer(limits: new(MaxEntryBytes: 10));
        using var stream = new MemoryStream();
        stream.WriteByte(42);
        Assert.Throws<FormatException>(() => limited.Save(Fixtures.MinimalReport(), stream));
        Assert.Equal(new byte[] { 42 }, stream.ToArray());
        Assert.Throws<FormatException>(() => limited.LoadFromBytes(Package.SaveToBytes(Fixtures.MinimalReport())));
    }

    [Fact]
    public void Save_ExactDefaultsAndVariable_PreservesTypes()
    {
        var definition = Fixtures.MinimalReport() with
        {
            Parameters = EquatableArray.Create(
                new ReportParameter("Money", typeof(decimal), DefaultValue: 123456789012345678.123400m),
                new ReportParameter("Large", typeof(long), DefaultValue: long.MaxValue),
                new ReportParameter("Date", typeof(DateOnly), DefaultValue: new DateOnly(2032, 2, 29))),
            Variables = EquatableArray.Create(new ReportVariable("Counter", "1", InitialValue: 100.50m))
        };
        var bytes = Json.SaveToBytes(definition);
        Assert.DoesNotContain("System.Private", Encoding.UTF8.GetString(bytes));
        Assert.Equal(definition, Json.LoadFromBytes(bytes));
    }

    [Theory]
    [InlineData("schemaVersion", "99.0")]
    [InlineData("unknown", "new option")]
    [InlineData("format", "other")]
    public void Load_UnsupportedDefinition_RejectsInsteadOfDroppingData(string key, string value)
    {
        var root = JsonNode.Parse(Json.SaveToBytes(Fixtures.MinimalReport()))!.AsObject();
        root[key] = value;
        Assert.Throws<FormatException>(() => Json.LoadFromBytes(Encoding.UTF8.GetBytes(root.ToJsonString())));
    }

    [Fact]
    public void Load_DuplicateKeys_RejectsBeforeMapping()
    {
        var text = Encoding.UTF8.GetString(Json.SaveToBytes(Fixtures.MinimalReport()));
        Assert.Throws<FormatException>(() => Json.LoadFromBytes(Encoding.UTF8.GetBytes(text.Insert(1, "\"name\":\"other\","))));
    }

    [Fact]
    public void Load_PreviousVersion_RequiresCompleteIncreasingChain()
    {
        var root = JsonNode.Parse(Json.SaveToBytes(Fixtures.MinimalReport()))!.AsObject();
        root["schemaVersion"] = "0.8";
        var input = Encoding.UTF8.GetBytes(root.ToJsonString());
        var first = new OmniMigration(new(0, 8), new(0, 9), node => node["name"] = "Step");
        var last = new OmniMigration(new(0, 9), new(1, 0), node => node["name"] = (string?)node["name"] + " two");
        Assert.Throws<ArgumentException>(() => new OmniJsonSerializer(migrations: [first, first]));
        Assert.Throws<ArgumentException>(() => new OmniJsonSerializer(migrations: [first with { To = first.From }]));
        Assert.Throws<FormatException>(() => new OmniJsonSerializer(migrations: [first]).LoadFromBytes(input));
        var migrated = new OmniJsonSerializer(migrations: [last, first]).LoadFromBytes(input);
        Assert.Equal("Step two", migrated.Name);
        Assert.Equal("1.0", migrated.SchemaVersion);
    }
}
