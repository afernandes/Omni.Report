using System.Data;
using System.Data.Common;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect;

/// <summary>Provider-specific ADO.NET operations. The caller owns the returned connection.</summary>
public abstract class DesignerDatabaseProvider(DesignerProviderInfo info)
{
    public DesignerProviderInfo Info { get; } = info ?? throw new ArgumentNullException(nameof(info));

    public abstract DbConnection CreateConnection(string connectionString);

    public abstract Task<IReadOnlyList<DatabaseTable>> ReadSchemaAsync(DbConnection connection, CancellationToken ct);

    public virtual bool SupportsProcedures => false;

    public virtual string UnsupportedProcedureMessage => "Stored procedures are unavailable for this provider.";

    protected virtual void DeriveParameters(DbCommand command)
        => throw new NotSupportedException("This provider does not support stored procedures.");

    public virtual async Task<IReadOnlyList<StoredProcedureParameter>> ReadProcedureParamsAsync(
        DbConnection connection, string procedureName, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = procedureName;
        cmd.CommandType = CommandType.StoredProcedure;
        DeriveParameters(cmd);
        ct.ThrowIfCancellationRequested();

        var list = new List<StoredProcedureParameter>(cmd.Parameters.Count);
        foreach (DbParameter p in cmd.Parameters)
        {
            // The returnvalue parameter (SQL Server) shows up first — skip it.
            if (p.Direction == ParameterDirection.ReturnValue) continue;

            // Try to derive a useful CLR type from DbType. Not always 1:1 but close enough
            // for designer hints.
            var clr = DbTypeToClr(p.DbType);
            var isOutput = p.Direction is ParameterDirection.Output or ParameterDirection.InputOutput;
            list.Add(new StoredProcedureParameter(p.ParameterName, clr, isOutput, p.IsNullable, p.DbType.ToString()));
            ct.ThrowIfCancellationRequested();
        }
        return list;
    }

    private static Type DbTypeToClr(DbType t) => t switch
    {
        DbType.Boolean => typeof(bool),
        DbType.Byte or DbType.SByte => typeof(byte),
        DbType.Int16 or DbType.UInt16 => typeof(short),
        DbType.Int32 or DbType.UInt32 => typeof(int),
        DbType.Int64 or DbType.UInt64 => typeof(long),
        DbType.Single => typeof(float),
        DbType.Double => typeof(double),
        DbType.Decimal or DbType.Currency or DbType.VarNumeric => typeof(decimal),
        DbType.Date or DbType.DateTime or DbType.DateTime2 or DbType.DateTimeOffset => typeof(DateTime),
        DbType.Time => typeof(TimeSpan),
        DbType.Guid => typeof(Guid),
        DbType.Binary => typeof(byte[]),
        _ => typeof(string),
    };

    /// <summary>Common reader: query returns one row per (table, column) ordered by
    /// (schema, table, ordinal). We group into <see cref="DatabaseTable"/> instances on the fly.</summary>
    protected static async Task<IReadOnlyList<DatabaseTable>> ReadGroupedSchemaAsync(
        DbConnection connection, string sql, CancellationToken ct)
    {
        var tables = new List<DatabaseTable>();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);

        string? currentSchema = null;
        string? currentName = null;
        bool currentIsView = false;
        List<DatabaseColumn>? currentCols = null;

        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            var schema = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            var name = reader.GetString(1);
            var tableType = reader.IsDBNull(2) ? "BASE TABLE" : reader.GetString(2);
            var isView = tableType.Contains("VIEW", StringComparison.OrdinalIgnoreCase);

            if (schema != currentSchema || name != currentName)
            {
                FlushTable(tables, currentSchema, currentName, currentIsView, currentCols);
                currentSchema = schema;
                currentName = name;
                currentIsView = isView;
                currentCols = new List<DatabaseColumn>();
            }

            var colName = reader.GetString(3);
            var dataType = reader.IsDBNull(4) ? "unknown" : reader.GetString(4);
            var nullable = !reader.IsDBNull(5) &&
                          (reader.GetValue(5).ToString() is "YES" or "1" or "True");
            var isPk = !reader.IsDBNull(6) && Convert.ToInt32(reader.GetValue(6)) == 1;
            currentCols!.Add(new DatabaseColumn(colName, dataType, nullable, isPk));
        }
        FlushTable(tables, currentSchema, currentName, currentIsView, currentCols);
        return tables;

        static void FlushTable(List<DatabaseTable> sink, string? schema, string? name, bool isView, List<DatabaseColumn>? cols)
        {
            if (name is null) return;
            sink.Add(new DatabaseTable(schema ?? string.Empty, name, isView, cols ?? new List<DatabaseColumn>()));
        }
    }
}
