using MySqlConnector;
using System.Data;
using System.Data.Common;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect;

internal sealed class MySqlDesignerProvider() : DesignerDatabaseProvider(
    DesignerProviderInfo.Defaults.Single(provider => provider.Kind == DataConnectionKind.MySql))
{
    public override DbConnection CreateConnection(string connectionString) => new MySqlConnection(connectionString);

    public override bool SupportsProcedures => true;

    protected override void DeriveParameters(DbCommand command)
        => MySqlCommandBuilder.DeriveParameters((MySqlCommand)command);

    public override async Task<IReadOnlyList<DatabaseTable>> ReadSchemaAsync(DbConnection connection, CancellationToken ct)
    {
        const string sql = @"
SELECT t.table_schema, t.table_name, t.table_type,
       c.column_name, c.data_type, c.is_nullable,
       (c.column_key = 'PRI') AS is_pk
FROM information_schema.tables t
JOIN information_schema.columns c
  ON c.table_schema = t.table_schema AND c.table_name = t.table_name
WHERE t.table_schema = DATABASE()
ORDER BY t.table_schema, t.table_name, c.ordinal_position";
        return await ReadGroupedSchemaAsync(connection, sql, ct).ConfigureAwait(false);
    }
}
