using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Xunit;

namespace Reporting.Serialization.Tests;

public sealed class ReportProjectTests
{
    [Fact]
    public void Pack_EditedProject_PreservesScriptsAndExcludesUnrelatedFiles()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var project = new ReportProject();
            string directory = Path.Combine(root.FullName, "Source");
            string archive = Path.Combine(root.FullName, "Sales.omnireport");
            string copy = Path.Combine(root.FullName, "Copy");
            var definition = project.Open(Path.Combine(AppContext.BaseDirectory, "Receipt"));
            project.Create(definition, directory);
            File.WriteAllText(Path.Combine(directory, "private.txt"), "excluded");
            File.WriteAllText(Directory.GetFiles(directory, "*.lua", SearchOption.AllDirectories).Single(), "error('offline')");
            project.Pack(directory, archive);
            using var zip = ZipFile.OpenRead(archive);
            Assert.Null(zip.GetEntry("private.txt"));
            project.Unpack(archive, copy);
            Assert.Throws<IOException>(() => project.Unpack(archive, copy));
            var result = project.Open(copy);
            Assert.Equal("error('offline')", Assert.Single(result.Scripts).Source);
            Assert.Equal(result, ReportFormats.Open(archive));
            Assert.Equal(result, project.Open(directory));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void SaveReport_FailedReplacement_PreservesOriginalAndRemovesTemporaryFile()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            string path = Path.Combine(root.FullName, "Orders.omnireport");
            var report = Fixtures.MinimalReport();
            report.SaveReport(path);
            var bytes = File.ReadAllBytes(path);
            var invalid = report with { SchemaVersion = "2.0" };
            Assert.Throws<FormatException>(() => invalid.SaveReport(path));
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Single(root.GetFiles());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void Save_NestedBindingAndOpaqueExtensions_PreservesLiteralAndPayload()
    {
        var extensions = EquatableDictionary<string, string>.Empty.SetItem("test.vendor", """{"kind":"image","properties":{"data":1}}""");
        var label = new LabelElement
        {
            Text = "Title",
            Extensions = extensions,
            PropertyExpressions = EquatableDictionary<string, string>.Empty.SetItem("Bounds.Width", "500")
        };
        var report = ReportDefinition.Empty("Orders");
        report = report with
        {
            Extensions = extensions,
            Detail = report.Detail with { Elements = EquatableArray.Create<ReportElement>(label) }
        };
        var serializer = new OmniJsonSerializer();
        var data = serializer.SaveToBytes(report);
        var width = JsonNode.Parse(data)!["detail"]!["elements"]![0]!["bounds"]!["width"]!;
        Assert.Equal("500", (string?)width["$expr"]);
        Assert.Equal(0, (int?)width["$literal"]);
        Assert.Equal(report, serializer.LoadFromBytes(data));
        var package = new OmniPackageSerializer();
        Assert.Equal(report, package.LoadFromBytes(package.SaveToBytes(report)));
    }

    [Fact]
    public void Save_ReportExtensions_ReportsLossBeforeStrictRdlWrite()
    {
        var definition = Fixtures.MinimalReport() with
        {
            Extensions = EquatableDictionary<string, string>.Empty.SetItem("vendor.data", "{}")
        };
        var permissive = new RdlExporter();
        permissive.SaveToBytes(definition);
        Assert.Contains(permissive.Warnings, warning => warning.StartsWith("RDL_EXTENSIONS:", StringComparison.Ordinal));
        using var output = new MemoryStream();
        var strict = new RdlExporter { StrictMode = true };
        var error = Assert.Throws<RdlMigrationException>(() => strict.Save(definition, output));
        Assert.Equal(permissive.Warnings, error.Diagnostics);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void Save_ConnectionPassword_RequiresHostSecretReference()
    {
        static ReportDefinition Build(string password) => ReportDefinition.Empty("Orders") with
        {
            DataSources = EquatableArray.Create(new DataSourceDefinition("Orders",
                Parameters: EquatableDictionary<string, string>.Empty.SetItem("_connection", $"Server=test;Pwd={password}")))
        };
        var serializer = new OmniJsonSerializer();
        var error = Assert.Throws<JsonException>(() => serializer.SaveToBytes(Build("plain-password")));
        Assert.DoesNotContain("plain-password", error.Message);
        var safe = Build("{secret:ORDERS}");
        Assert.Equal(safe, serializer.LoadFromBytes(serializer.SaveToBytes(safe)));
    }
}
