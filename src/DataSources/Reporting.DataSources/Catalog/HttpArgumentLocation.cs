namespace Reporting.DataSources;

/// <summary>Public argument positions permitted by the host for a GET resource.</summary>
public enum HttpArgumentLocation
{
    /// <summary>One complete route segment.</summary>
    Route,
    /// <summary>One query string value.</summary>
    Query,
    /// <summary>One public request header.</summary>
    Header
}
