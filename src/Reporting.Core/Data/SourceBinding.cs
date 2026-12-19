using Reporting.Common;

namespace Reporting.Data;

/// <summary>Public catalog reference. Maps provider arguments to report parameter names
/// and report field aliases to source paths. Contains no storage location or sample data.</summary>
public sealed record SourceBinding(
    string Provider,
    string Resource,
    string Collection = "",
    EquatableDictionary<string, string> Arguments = default,
    EquatableDictionary<string, string> Paths = default,
    int Version = 1,
    string Culture = "",
    DelimitedTextOptions? DelimitedText = null);
