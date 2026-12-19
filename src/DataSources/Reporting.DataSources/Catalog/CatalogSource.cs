using Reporting.Data;

namespace Reporting.DataSources;

/// <summary>A scoped host resource with separate authorization, discovery and reading capabilities.</summary>
public sealed record CatalogSource(string Provider, string Id, string Title,
    Func<SourceOperation, bool> Authorize,
    Func<SourceRequest, CancellationToken, ValueTask<IReportDataSource>> Open)
{
    /// <summary>Optional local sample capability advertised by this resource.</summary>
    public SourceSampleFormat SampleFormat { get; init; }

    /// <summary>Display a GET action and transient argument inputs for network-backed discovery.</summary>
    public bool UsesHttpGet { get; init; }

    /// <summary>Public GET arguments, without endpoint or authentication information.</summary>
    public IReadOnlyList<HttpSourceArgument> HttpArguments { get; init; } = [];

    /// <summary>Preferred record path when creating a new binding.</summary>
    public string DefaultCollection { get; init; } = "";

    /// <summary>Default format for a host-provided delimited resource.</summary>
    public DelimitedTextOptions? DelimitedText { get; init; }

    /// <summary>Default culture of textual input values.</summary>
    public string Culture { get; init; } = "";

    /// <summary>Optional public parameter contract. Each argument requires a report parameter mapping.</summary>
    public IReadOnlyList<ReportField> Arguments { get; init; } = [];

    /// <summary>Optional schema-only discovery without retrieving application records.</summary>
    public Func<SourceRequest, CancellationToken, ValueTask<SourceSnapshot>>? Inspect { get; init; }

    /// <summary>Creates a persistent reference without invoking the provider.</summary>
    public SourceBinding Bind(string? collection = null) => new(Provider, Id, collection ?? DefaultCollection, Culture: Culture, DelimitedText: DelimitedText);

    /// <summary>Registers a tabular application source with a known schema.</summary>
    public static CatalogSource Application(string id, string title, Func<SourceOperation, bool> authorize,
        IReadOnlyList<ReportField> fields, Func<SourceRequest, CancellationToken, ValueTask<IReportDataSource>> open)
        => new("application", id, title, authorize, open)
        {
            Inspect = (_, _) => ValueTask.FromResult(new SourceSnapshot(fields, [], []))
        };
}
