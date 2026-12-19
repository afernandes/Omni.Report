namespace Reporting.DataSources;

/// <summary>Per-read inputs. Authorization and tenant identity belong to the host.</summary>
public sealed record SourceRequest(string Collection, IReadOnlyDictionary<string, object?> Arguments,
    SourceOperation Operation, int? RowLimit, int? ByteLimit, string Culture = "", Data.DelimitedTextOptions? DelimitedText = null);
