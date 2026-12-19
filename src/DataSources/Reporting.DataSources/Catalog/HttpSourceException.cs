namespace Reporting.DataSources;

/// <summary>Safe diagnostic without request values, server addresses or response content.</summary>
public sealed class HttpSourceException(string reason) : IOException(reason);
