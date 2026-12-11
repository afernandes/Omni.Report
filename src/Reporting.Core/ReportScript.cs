namespace Reporting;

/// <summary>A named, versioned source module owned by the report. Reading it does not execute its source.</summary>
public sealed record ReportScript
{
    /// <summary>Creates a source module with explicit language and format version.</summary>
    public ReportScript(string name, string languageId, string source, int version = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(languageId);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        Name = name;
        LanguageId = languageId;
        Source = source;
        Version = version;
    }

    /// <summary>Module name displayed to authors.</summary>
    public string Name { get; init; }
    /// <summary>Persistent provider identifier.</summary>
    public string LanguageId { get; }
    /// <summary>Verbatim module source.</summary>
    public string Source { get; init; }
    /// <summary>Source contract supported by the provider.</summary>
    public int Version { get; }

    /// <summary>Returns an unused default name within the document.</summary>
    public static string NextName(IEnumerable<ReportScript> modules)
    {
        var names = modules.Select(module => module.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!names.Contains("Main"))
        {
            return "Main";
        }
        int number = 2;
        while (names.Contains($"Module{number}"))
        {
            number++;
        }
        return $"Module{number}";
    }
}
