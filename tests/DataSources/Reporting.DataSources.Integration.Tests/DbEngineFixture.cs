using System.Data.Common;
using Testcontainers.MsSql;
using Testcontainers.MySql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

/// <summary>
/// Boots one real database engine in a container and seeds a fixed table, so the connector under test
/// talks to the actual server rather than a stand-in.
/// </summary>
/// <remarks>
/// The table is deliberately awkward: a null in every nullable column, a decimal with real scale, a
/// date with a time component, and a GUID in whatever type the engine calls one. Those are the values
/// a thin ADO.NET shim gets wrong, and they are invisible to a test that only counts rows.
/// </remarks>
public abstract class DbEngineFixture : IAsyncLifetime
{
    /// <summary>Connection string for the running container. Only valid after <see cref="InitializeAsync"/>.</summary>
    public string ConnectionString { get; private set; } = string.Empty;

    /// <summary>The GUID stored in the seeded row, for the type-mapping assertions.</summary>
    public static readonly Guid KnownGuid = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");

    /// <summary>The timestamp stored in the seeded row — with a time component on purpose.</summary>
    public static readonly DateTime KnownDate = new(2026, 3, 14, 15, 9, 26, DateTimeKind.Unspecified);

    /// <summary>Builds the connector under test over this engine.</summary>
    public abstract IReportDataSource CreateDataSource(string name, string sql,
        IReadOnlyDictionary<string, object?>? parameters = null);

    /// <summary>Statements that create and seed the fixture table on this engine.</summary>
    protected abstract IReadOnlyList<string> SeedStatements { get; }

    /// <summary>Opens a raw connection, used only to run the seed statements.</summary>
    protected abstract DbConnection OpenRaw();

    /// <summary>Starts the container and seeds the table.</summary>
    public abstract Task InitializeAsync();

    /// <summary>Stops the container.</summary>
    public abstract Task DisposeAsync();

    /// <summary>Records the connection string once the container is up.</summary>
    protected void SetConnectionString(string value) => ConnectionString = value;

    /// <summary>Runs <see cref="SeedStatements"/> against the freshly started engine.</summary>
    protected async Task SeedAsync()
    {
        await using var cn = OpenRaw();
        await cn.OpenAsync();
        foreach (var sql in SeedStatements)
        {
            await using var cmd = cn.CreateCommand();
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
