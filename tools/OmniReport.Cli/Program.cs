using Reporting.Expressions;
using Reporting.Serialization;

const string usage = """
    dotnet omni-report validate <project-directory|report-file>
    dotnet omni-report pack <project-directory> <output.omnireport>
    dotnet omni-report unpack <input.omnireport> <new-directory>
    dotnet omni-report convert <input-file> <output.omnireport|output.omnireport.json>
    """;

var project = new ReportProject();
try
{
    switch (args)
    {
        case ["--help"] or ["-h"]:
            Console.WriteLine(usage);
            return 0;
        case ["validate", var input]:
            var definition = Directory.Exists(input) ? project.Open(input) : ReportFormats.Open(input);
            var validator = new LayoutExpressionValidator(definition, new Dictionary<string, object?>(), new ExpressionCompiler());
            var errors = validator.Validate().ToArray();
            foreach (var diagnostic in errors)
            {
                Console.Error.WriteLine(diagnostic.Format());
            }
            if (errors.Length != 0) return 1;
            Console.WriteLine($"Valid report: {definition.Name}");
            return 0;
        case ["pack", var folder, var archive] when archive.EndsWith(ReportFormats.PackageExtension, StringComparison.OrdinalIgnoreCase):
            EnsureNew(archive);
            project.Pack(folder, archive);
            return 0;
        case ["unpack", var source, var directory]:
            project.Unpack(source, directory);
            return 0;
        case ["convert", var path, var output] when ReportFormats.ForFile(output) is OmniJsonSerializer or OmniPackageSerializer:
            EnsureNew(output);
            var original = ReportFormats.Open(path);
            var serializer = ReportFormats.ForFile(output);
            var bytes = serializer.SaveToBytes(original);
            var reopened = serializer.LoadFromBytes(bytes);
            if (!bytes.AsSpan().SequenceEqual(serializer.SaveToBytes(reopened)))
            {
                throw new FormatException("The converted definition did not round-trip deterministically.");
            }
            using (var file = File.Open(output, FileMode.CreateNew, FileAccess.Write)) file.Write(bytes);
            return 0;
        default:
            Console.Error.WriteLine(usage);
            return 2;
    }
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static void EnsureNew(string path)
{
    if (Path.Exists(path)) throw new IOException($"Output already exists: {path}.");
}
