using Microsoft.Data.Sqlite;
using System.Data;
using System.Data.Common;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect;

internal sealed class SqliteDesignerProvider() : DesignerDatabaseProvider(
    DesignerProviderInfo.Defaults.Single(provider => provider.Kind == DataConnectionKind.Sqlite))
{
    public override string UnsupportedProcedureMessage => "SQLite does not support stored procedures.";

    public override DbConnection CreateConnection(string connectionString) => new SqliteConnection(connectionString);

    public override async Task<IReadOnlyList<DatabaseTable>> ReadSchemaAsync(DbConnection connection, CancellationToken ct)
    {
        // sqlite_master gives table+view list; PRAGMA table_info() per object gives columns.
        var tables = new List<DatabaseTable>();
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT name, type FROM sqlite_master WHERE type IN ('table','view') AND name NOT LIKE 'sqlite_%' ORDER BY name";
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var name = reader.GetString(0);
                var type = reader.GetString(1);
                tables.Add(new DatabaseTable(string.Empty, name, type == "view", Array.Empty<DatabaseColumn>()));
            }
        }
        // Now resolve columns for each. PRAGMA returns: cid|name|type|notnull|dflt_value|pk
        var enriched = new List<DatabaseTable>(tables.Count);
        foreach (var t in tables)
        {
            var cols = new List<DatabaseColumn>();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = $"PRAGMA table_info(\"{t.Name.Replace("\"", "\"\"")}\")";
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var cname = reader.GetString(1);
                var ctype = reader.IsDBNull(2) ? "TEXT" : reader.GetString(2);
                var notNull = !reader.IsDBNull(3) && reader.GetInt32(3) != 0;
                var isPk = !reader.IsDBNull(5) && reader.GetInt32(5) != 0;
                cols.Add(new DatabaseColumn(cname, ctype, !notNull, isPk));
            }
            enriched.Add(t with { Columns = cols });
        }
        return enriched;
    }
}
