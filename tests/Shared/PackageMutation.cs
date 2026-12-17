using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Reporting.Tests;

/// <summary>Recomputes integrity metadata so invalid payloads reach semantic validation.</summary>
internal static class PackageMutation
{
    internal static MemoryStream Rewrite(Stream original, Action<Dictionary<string, JsonNode>> change,
        bool updateHashes = true)
    {
        original.Position = 0;
        using var source = new ZipArchive(original, ZipArchiveMode.Read, leaveOpen: true);
        var entries = new Dictionary<string, JsonNode>();
        foreach (var entry in source.Entries)
        {
            using var content = entry.Open();
            entries.Add(entry.FullName, JsonNode.Parse(content)!);
        }
        change(entries);
        if (updateHashes)
        {
            var index = entries["index.json"].AsArray();
            for (int i = 0; i < index.Count; i++)
            {
                var page = entries[$"pages/{i:D6}.json"];
                index[i]!["length"] = Encode(page).Length;
                index[i]!["sha256"] = Hash(page);
            }
            entries["manifest.json"]["indexHash"] = Hash(index);
            entries["manifest.json"]["sectionsHash"] = Hash(entries["sections.json"]);
        }
        var result = new MemoryStream();
        using (var package = new ZipArchive(result, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in entries)
            {
                using var content = package.CreateEntry(entry.Key).Open();
                content.Write(Encode(entry.Value));
            }
        }
        result.Position = 0;
        return result;
    }

    private static byte[] Encode(JsonNode node) => Encoding.UTF8.GetBytes(node.ToJsonString());
    private static string Hash(JsonNode node) => Convert.ToHexString(SHA256.HashData(Encode(node)));
}
