using System.Data.Common;
using Microsoft.Data.Sqlite;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.DataConnect.Tests;

internal sealed class ExternalDatabaseProvider() : DesignerDatabaseProvider(
    DesignerProviderInfo.External(1024, "Warehouse", "Data Source=:memory:"))
{
    public int Disposals { get; private set; }
    public Action? OnSchema { get; init; }

    public override DbConnection CreateConnection(string connectionString)
    {
        var connection = new SqliteConnection(connectionString);
        connection.Disposed += (_, _) => Disposals++;
        return connection;
    }

    public override Task<IReadOnlyList<DatabaseTable>> ReadSchemaAsync(DbConnection connection, CancellationToken ct)
    {
        OnSchema?.Invoke();
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<DatabaseTable>>([new DatabaseTable("", "Products", false, [])]);
    }
}
