using Microsoft.Data.SqlClient;
using System.Data;
using System.Data.Common;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect;

internal sealed class SqlServerDesignerProvider() : DesignerDatabaseProvider(
    DesignerProviderInfo.Defaults.Single(provider => provider.Kind == DataConnectionKind.SqlServer))
{
    public override DbConnection CreateConnection(string connectionString) => new SqlConnection(connectionString);

    public override bool SupportsProcedures => true;

    protected override void DeriveParameters(DbCommand command)
        => SqlCommandBuilder.DeriveParameters((SqlCommand)command);

    public override async Task<IReadOnlyList<DatabaseTable>> ReadSchemaAsync(DbConnection connection, CancellationToken ct)
    {
        const string sql = @"
SELECT t.TABLE_SCHEMA AS table_schema, t.TABLE_NAME AS table_name, t.TABLE_TYPE AS table_type,
       c.COLUMN_NAME AS column_name, c.DATA_TYPE AS data_type, c.IS_NULLABLE AS is_nullable,
       CASE WHEN kcu.COLUMN_NAME IS NOT NULL THEN 1 ELSE 0 END AS is_pk
FROM INFORMATION_SCHEMA.TABLES t
JOIN INFORMATION_SCHEMA.COLUMNS c
  ON c.TABLE_SCHEMA = t.TABLE_SCHEMA AND c.TABLE_NAME = t.TABLE_NAME
LEFT JOIN (
  SELECT kcu.TABLE_SCHEMA, kcu.TABLE_NAME, kcu.COLUMN_NAME
  FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
  JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE kcu
    ON kcu.CONSTRAINT_NAME = tc.CONSTRAINT_NAME AND kcu.TABLE_SCHEMA = tc.TABLE_SCHEMA
  WHERE tc.CONSTRAINT_TYPE = 'PRIMARY KEY'
) kcu ON kcu.TABLE_SCHEMA = t.TABLE_SCHEMA AND kcu.TABLE_NAME = t.TABLE_NAME AND kcu.COLUMN_NAME = c.COLUMN_NAME
WHERE t.TABLE_SCHEMA NOT IN ('sys','INFORMATION_SCHEMA')
ORDER BY t.TABLE_SCHEMA, t.TABLE_NAME, c.ORDINAL_POSITION";
        return await ReadGroupedSchemaAsync(connection, sql, ct).ConfigureAwait(false);
    }
}
