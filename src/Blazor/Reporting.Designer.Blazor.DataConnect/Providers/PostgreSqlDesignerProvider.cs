using Npgsql;
using System.Data;
using System.Data.Common;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect;

internal sealed class PostgreSqlDesignerProvider() : DesignerDatabaseProvider(
    DesignerProviderInfo.Defaults.Single(provider => provider.Kind == DataConnectionKind.PostgreSql))
{
    public override DbConnection CreateConnection(string connectionString) => new NpgsqlConnection(connectionString);

    public override bool SupportsProcedures => true;

    protected override void DeriveParameters(DbCommand command)
        => NpgsqlCommandBuilder.DeriveParameters((NpgsqlCommand)command);

    public override async Task<IReadOnlyList<DatabaseTable>> ReadSchemaAsync(DbConnection connection, CancellationToken ct)
    {
        // information_schema.tables + columns; exclude pg_catalog / information_schema.
        const string sql = @"
SELECT t.table_schema, t.table_name, t.table_type, c.column_name, c.data_type, c.is_nullable,
       (CASE WHEN k.column_name IS NOT NULL THEN 1 ELSE 0 END) AS is_pk
FROM information_schema.tables t
JOIN information_schema.columns c
  ON c.table_schema = t.table_schema AND c.table_name = t.table_name
LEFT JOIN (
  SELECT kcu.table_schema, kcu.table_name, kcu.column_name
  FROM information_schema.table_constraints tc
  JOIN information_schema.key_column_usage kcu
    ON kcu.constraint_name = tc.constraint_name AND kcu.table_schema = tc.table_schema
  WHERE tc.constraint_type = 'PRIMARY KEY'
) k ON k.table_schema = t.table_schema AND k.table_name = t.table_name AND k.column_name = c.column_name
WHERE t.table_schema NOT IN ('pg_catalog','information_schema')
ORDER BY t.table_schema, t.table_name, c.ordinal_position";
        return await ReadGroupedSchemaAsync(connection, sql, ct).ConfigureAwait(false);
    }
}
