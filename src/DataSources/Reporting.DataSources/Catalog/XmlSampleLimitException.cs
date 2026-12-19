namespace Reporting.DataSources;

/// <summary>The XML sample cannot be inspected safely within the host byte budget.</summary>
public sealed class XmlSampleLimitException(int maxBytes) : IOException($"XML sample exceeds {maxBytes} bytes.");
