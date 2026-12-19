namespace Reporting.Data;

/// <summary>Portable parsing settings for a delimited text resource. The host owns the stream.</summary>
public sealed record DelimitedTextOptions(
    char Delimiter = ',',
    char? Quote = '"',
    bool HasHeader = true,
    string EncodingName = "utf-8");
