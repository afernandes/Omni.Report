namespace Reporting.DataSources;

/// <summary>Public parameter contract. Authentication is supplied separately by the host.</summary>
public sealed record HttpSourceArgument(string Name, Type Type, HttpArgumentLocation Location);
