using Reporting.Components;
using Reporting.Serialization.Native;

namespace Reporting.Serialization;

/// <summary>Reads and packages the same manifest and resource tree used in an Omni.Report archive.</summary>
public sealed class ReportProject
{
    private readonly ReportPackageLimits _limits;
    private readonly OmniJsonSerializer _json;

    public ReportProject(ReportComponentCatalog? components = null, ReportPackageLimits? limits = null)
    {
        _limits = limits ?? new();
        _limits.Validate();
        _json = new OmniJsonSerializer(components);
    }

    /// <summary>Loads a project directory without evaluating scripts or opening data sources.</summary>
    public ReportDefinition Open(string directory) => Decode(ReadDirectory(directory));

    /// <summary>Validates a project and writes its original entries in stable order.</summary>
    public void Pack(string directory, string destination)
    {
        var entries = ReadDirectory(directory);
        Decode(entries);
        NativeFiles.Replace(destination, entries.Write);
    }

    /// <summary>Creates a new directory from a validated archive. Existing directories are never merged.</summary>
    public void Unpack(string archive, string directory)
    {
        using var input = File.OpenRead(archive);
        var entries = PackageEntries.Open(input, _limits);
        Decode(entries);
        WriteDirectory(entries, directory);
    }

    /// <summary>Creates an editable directory from a definition, detaching scripts and image resources.</summary>
    public void Create(ReportDefinition definition, string directory) =>
        WriteDirectory(PackageDefinition.Create(_json.Encode(definition), _limits), directory);

    private ReportDefinition Decode(PackageEntries entries) => _json.Decode(PackageDefinition.Read(entries));

    private PackageEntries ReadDirectory(string directory)
    {
        var root = Path.GetFullPath(directory);
        var entries = new PackageEntries(_limits);
        void Read(string path)
        {
            PackageEntries.ValidatePath(path);
            var current = root;
            foreach (var segment in path.Split('/'))
            {
                current = Path.Combine(current, segment);
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new FormatException($"Project links are not allowed: {path}.");
                }
            }
            using var input = File.OpenRead(current);
            entries.Add(path, PackageEntries.ReadBounded(input, _limits.MaxEntryBytes));
        }

        // Only include declared resources. Never bundle unrelated project or repository files.
        Read(PackageManifest.FileName);
        Read(PackageManifest.EntryPoint);
        var report = NativeJson.Parse(entries.Require(PackageManifest.EntryPoint));
        foreach (var path in report.Items("resources").Where(r => r.ContainsKey("path"))
                     .Select(r => r.RequiredText("path")).Distinct(StringComparer.Ordinal))
        {
            Read(path);
        }
        return entries;
    }

    private static void WriteDirectory(PackageEntries entries, string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (Path.Exists(root)) throw new IOException($"Destination already exists: {root}.");
        var staging = Path.Combine(Path.GetDirectoryName(root)!, Path.GetRandomFileName());
        Directory.CreateDirectory(staging);
        try
        {
            foreach (var (path, content) in entries.Files)
            {
                var file = Path.Combine(staging, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using var stream = File.Open(file, FileMode.CreateNew, FileAccess.Write);
                stream.Write(content);
            }
            Directory.Move(staging, root);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }
}
