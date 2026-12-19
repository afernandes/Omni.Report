using Omni.Localization;
using Reporting.Localization;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect;

/// <summary>
/// Default <see cref="IDesignerDataConnect"/> implementation. Resolves
/// <see cref="DataConnectionKind"/> to build a provider-specific <see cref="DbConnection"/>,
/// then talks to it through <see cref="System.Data.Common"/> only.
/// </summary>
/// <remarks>
/// <para>Register in DI:
/// <code>services.AddSingleton&lt;IDesignerDataConnect, DesignerDataConnect&gt;();</code>
/// </para>
/// <para>Connection strings may contain <c>{secret:NAME}</c> placeholders — when an
/// <see cref="ISecretResolver"/> is registered, the placeholders are expanded before opening
/// the connection. Without an explicitly authorized resolver, secret expansion is denied.</para>
/// <para>Errors never throw out: each method returns a record with a non-null
/// <c>Error</c>/<c>Message</c> string on failure. The dialog renders those inline.</para>
/// </remarks>
public sealed class DesignerDataConnect : IDesignerDataConnect
{
    private readonly IReadOnlyDictionary<DataConnectionKind, DesignerDatabaseProvider> _providers;
    public IReadOnlyList<DesignerProviderInfo> Providers { get; }

    public DataSources.DataSourceRegistry BuildRegistry(IEnumerable<DesignerDataSource> sources,
        IEnumerable<DesignerRelation> relations, IReadOnlyDictionary<string, object?> parameters)
        => DesignerDataSourceFactory.BuildRegistry(sources, relations, parameters, _secretResolver);

    private readonly ISecretResolver _secretResolver;

    private readonly IOmniLocalizer<ReportResource>? _localizer;

    public DesignerDataConnect(ISecretResolver? secretResolver = null) : this(secretResolver, null) { }

    public DesignerDataConnect(ISecretResolver? secretResolver, IOmniLocalizer<ReportResource>? localizer)
        : this([], secretResolver, localizer) { }

    public DesignerDataConnect(IEnumerable<DesignerDatabaseProvider> providers,
        ISecretResolver? secretResolver, IOmniLocalizer<ReportResource>? localizer)
    {
        DesignerDatabaseProvider[] builtIns =
        [
            new SqliteDesignerProvider(), new PostgreSqlDesignerProvider(),
            new SqlServerDesignerProvider(), new MySqlDesignerProvider()
        ];
        var all = builtIns.Concat(providers).ToArray();
        if (all.Any(provider => provider.Info.Kind == DataConnectionKind.InMemory ||
            string.IsNullOrWhiteSpace(provider.Info.DisplayName)))
        {
            throw new ArgumentException("A database provider requires a distinct kind and a display name.", nameof(providers));
        }
        _providers = all.ToDictionary(provider => provider.Info.Kind);
        Providers = Array.AsReadOnly(all.Select(provider => provider.Info).ToArray());
        _localizer = localizer;
        _secretResolver = secretResolver ?? new DeniedSecretResolver();
    }

    private string T(string key, params object?[] arguments) =>
        _localizer?.Format(key, arguments: arguments) ?? string.Format(System.Globalization.CultureInfo.CurrentCulture, key, arguments);

    public async Task<TestConnectionResult> TestConnectionAsync(
        DataConnectionKind kind,
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        if (kind == DataConnectionKind.InMemory)
        {
            return new TestConnectionResult(true, T("In-memory connection (no external database)."), TimeSpan.Zero);
        }
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return new TestConnectionResult(false, T("The connection string is empty."), TimeSpan.Zero);
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var expanded = await ExpandSecretsAsync(connectionString, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var provider = _providers[kind];
            await using var connection = provider.CreateConnection(expanded);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            sw.Stop();
            return new TestConnectionResult(true, T("Connected in {0} ms.", sw.ElapsedMilliseconds), sw.Elapsed);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return new TestConnectionResult(false, T("The data operation failed. Check the connection settings and authorization."), sw.Elapsed);
        }
    }

    public async Task<SchemaDiscoveryResult> DiscoverSchemaAsync(
        DataConnectionKind kind,
        string connectionString,
        string sql,
        IReadOnlyDictionary<string, object?>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        if (kind == DataConnectionKind.InMemory)
        {
            return new SchemaDiscoveryResult(Array.Empty<DiscoveredField>(), TimeSpan.Zero,
                T("For in-memory data, define fields manually or import JSON."));
        }
        if (string.IsNullOrWhiteSpace(sql))
        {
            return new SchemaDiscoveryResult(Array.Empty<DiscoveredField>(), TimeSpan.Zero, T("The SQL query is empty."));
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var expanded = await ExpandSecretsAsync(connectionString, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var provider = _providers[kind];
            await using var connection = provider.CreateConnection(expanded);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            BindParameters(cmd, parameters);

            await using var reader = await cmd.ExecuteReaderAsync(
                CommandBehavior.SchemaOnly | CommandBehavior.SingleResult,
                cancellationToken).ConfigureAwait(false);

            var fields = ExtractSchema(reader);
            sw.Stop();
            return new SchemaDiscoveryResult(fields, sw.Elapsed);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return new SchemaDiscoveryResult(Array.Empty<DiscoveredField>(), sw.Elapsed, T("The data operation failed. Check the connection settings and authorization."));
        }
    }

    public async Task<DataPreviewResult> PreviewAsync(
        DataConnectionKind kind,
        string connectionString,
        string sql,
        IReadOnlyDictionary<string, object?>? parameters = null,
        int maxRows = 50,
        CancellationToken cancellationToken = default)
    {
        if (kind == DataConnectionKind.InMemory)
        {
            return new DataPreviewResult(Array.Empty<DiscoveredField>(),
                Array.Empty<IReadOnlyDictionary<string, object?>>(),
                TimeSpan.Zero,
                T("Preview is unavailable for in-memory data."));
        }
        if (string.IsNullOrWhiteSpace(sql))
        {
            return new DataPreviewResult(Array.Empty<DiscoveredField>(),
                Array.Empty<IReadOnlyDictionary<string, object?>>(),
                TimeSpan.Zero, T("The SQL query is empty."));
        }
        if (maxRows <= 0) maxRows = 50;

        var sw = Stopwatch.StartNew();
        try
        {
            var expanded = await ExpandSecretsAsync(connectionString, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var provider = _providers[kind];
            await using var connection = provider.CreateConnection(expanded);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            BindParameters(cmd, parameters);

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

            var fields = ExtractSchema(reader);
            var rows = new List<IReadOnlyDictionary<string, object?>>(Math.Min(maxRows, 256));
            int read = 0;
            while (read < maxRows && await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var dict = new Dictionary<string, object?>(fields.Count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < fields.Count; i++)
                {
                    dict[fields[i].Name] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }
                rows.Add(dict);
                read++;
            }
            sw.Stop();
            return new DataPreviewResult(fields, rows, sw.Elapsed);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return new DataPreviewResult(Array.Empty<DiscoveredField>(),
                Array.Empty<IReadOnlyDictionary<string, object?>>(),
                sw.Elapsed, T("The data operation failed. Check the connection settings and authorization."));
        }
    }

    public async Task<SchemaExplorerResult> ListSchemaAsync(
        DataConnectionKind kind,
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        if (kind == DataConnectionKind.InMemory)
        {
            return new SchemaExplorerResult(Array.Empty<DatabaseTable>(), TimeSpan.Zero,
                T("In-memory data has no database schema to explore."));
        }
        var sw = Stopwatch.StartNew();
        try
        {
            var expanded = await ExpandSecretsAsync(connectionString, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var provider = _providers[kind];
            await using var connection = provider.CreateConnection(expanded);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            var tables = await provider.ReadSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
            sw.Stop();
            return new SchemaExplorerResult(tables, sw.Elapsed);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return new SchemaExplorerResult(Array.Empty<DatabaseTable>(), sw.Elapsed, T("The data operation failed. Check the connection settings and authorization."));
        }
    }

    public async Task<StoredProcedureSignatureResult> DiscoverProcedureSignatureAsync(
        DataConnectionKind kind,
        string connectionString,
        string procedureName,
        CancellationToken cancellationToken = default)
    {
        if (!_providers.TryGetValue(kind, out var provider) || !provider.SupportsProcedures)
        {
            return new StoredProcedureSignatureResult(Array.Empty<StoredProcedureParameter>(), TimeSpan.Zero,
                kind == DataConnectionKind.InMemory ? T("Unavailable for in-memory data.")
                    : T(provider?.UnsupportedProcedureMessage ?? "Stored procedures are unavailable for this provider."));
        }
        if (string.IsNullOrWhiteSpace(procedureName))
        {
            return new StoredProcedureSignatureResult(Array.Empty<StoredProcedureParameter>(), TimeSpan.Zero,
                T("Enter a procedure name."));
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var expanded = await ExpandSecretsAsync(connectionString, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await using var connection = provider.CreateConnection(expanded);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            var paramList = await provider.ReadProcedureParamsAsync(connection, procedureName, cancellationToken).ConfigureAwait(false);
            sw.Stop();
            return new StoredProcedureSignatureResult(paramList, sw.Elapsed);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return new StoredProcedureSignatureResult(Array.Empty<StoredProcedureParameter>(), sw.Elapsed, T("The data operation failed. Check the connection settings and authorization."));
        }
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private async ValueTask<string> ExpandSecretsAsync(string connectionString, CancellationToken ct)
    {
        if (!SecretTemplate.ContainsPlaceholder(connectionString)) return connectionString;
        return await SecretTemplate.ExpandAsync(connectionString, _secretResolver, missing: null, ct).ConfigureAwait(false);
    }

    private static void BindParameters(DbCommand cmd, IReadOnlyDictionary<string, object?>? parameters)
    {
        if (parameters is null || parameters.Count == 0) return;
        foreach (var kv in parameters)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = kv.Key;
            p.Value = kv.Value ?? DBNull.Value;
            cmd.Parameters.Add(p);
        }
    }

    private static IReadOnlyList<DiscoveredField> ExtractSchema(DbDataReader reader)
    {
        var list = new List<DiscoveredField>(reader.FieldCount);
        for (int i = 0; i < reader.FieldCount; i++)
        {
            var name = reader.GetName(i);
            var clr = reader.GetFieldType(i) ?? typeof(object);
            string? providerType = null;
            try { providerType = reader.GetDataTypeName(i); } catch { /* not every provider supports it */ }
            list.Add(new DiscoveredField(name, clr, providerType));
        }
        return list;
    }
}
