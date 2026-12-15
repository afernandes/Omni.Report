using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

internal static class PackageDefinition
{
    internal static PackageEntries Create(JsonObject report, ReportPackageLimits limits)
    {
        var entries = new PackageEntries(limits);
        entries.Add(PackageManifest.FileName, NativeJson.Encode(PackageManifest.Create(report)));
        var stored = new HashSet<string>(StringComparer.Ordinal);
        foreach (var resource in report.Items("resources"))
        {
            var data = Convert.FromBase64String(resource.RequiredText("base64"));
            resource.Remove("base64");
            var extension = resource.RequiredText("mediaType") switch
            {
                "image/png" => ".png",
                "image/jpeg" => ".jpg",
                "image/svg+xml" => ".svg",
                _ => ".bin"
            };
            string path = $"resources/{Convert.ToHexStringLower(SHA256.HashData(data))}{extension}";
            if (stored.Add(path)) entries.Add(path, data);
            resource["path"] = path;
        }

        int index = 0;
        foreach (var module in report.Items("scripts"))
        {
            var data = Encoding.UTF8.GetBytes(module["source"]!.GetValue<string>());
            var extension = module.RequiredText("languageId") == "lua" ? ".lua" : ".txt";
            var id = $"script-{++index:D4}";
            var path = $"scripts/{id}{extension}";
            entries.Add(path, data);
            report["resources"] ??= new JsonArray();
            report["resources"]!.AsArray().Add(new JsonObject
            {
                ["id"] = id, ["mediaType"] = "text/plain", ["path"] = path
            });
            module["source"] = new JsonObject { ["$resource"] = id };
        }
        entries.Add(PackageManifest.EntryPoint, NativeJson.Encode(report));
        return entries;
    }

    internal static JsonObject Read(PackageEntries entries)
    {
        var manifest = NativeJson.Parse(entries.Require(PackageManifest.FileName));
        var report = NativeJson.Parse(entries.Require(PackageManifest.EntryPoint));
        PackageManifest.Validate(manifest, report);
        var used = new HashSet<string>(StringComparer.Ordinal) { PackageManifest.FileName, PackageManifest.EntryPoint };
        foreach (var resource in report.Items("resources"))
        {
            if (!resource.ContainsKey("path")) continue;
            string path = resource.RequiredText("path");
            PackageEntries.ValidatePath(path);
            if (resource.ContainsKey("base64") || path is PackageManifest.EntryPoint or PackageManifest.FileName)
            {
                throw new FormatException($"Invalid resource source '{path}'.");
            }
            if (!used.Add(path)) throw new FormatException($"Duplicate resource path '{path}'.");
            resource.Remove("path");
            resource.Add("base64", Convert.ToBase64String(entries.Require(path)));
        }
        if (entries.Files.Any(pair => !used.Contains(pair.Key)))
        {
            throw new FormatException("The package contains unreferenced files.");
        }
        return report;
    }
}
