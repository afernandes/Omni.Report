using System.Data.Common;
using Testcontainers.MsSql;
using Testcontainers.MySql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

/// <summary>MySQL in a container.</summary>
public sealed class MySqlFixture : DbEngineFixture
{
    private readonly MySqlContainer _container =
        new MySqlBuilder("mysql:8.4.3").Build();

    /// <inheritdoc/>
    public override async Task InitializeAsync()
    {
        await _container.StartAsync();
        // AllowUserVariables/UseAffectedRows stay at their defaults; GuidFormat=Char36 is what makes
        // MySqlConnector surface CHAR(36) as a Guid, which is how MySQL stores one.
        SetConnectionString(_container.GetConnectionString() + ";GuidFormat=Char36");
        await SeedAsync();
    }

    /// <inheritdoc/>
    public override Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <inheritdoc/>
    protected override DbConnection OpenRaw() => new MySqlConnector.MySqlConnection(ConnectionString);

    /// <inheritdoc/>
    public override IReportDataSource CreateDataSource(string name, string sql,
        IReadOnlyDictionary<string, object?>? parameters = null)
        => new MySql.MySqlDataSource(name, ConnectionString, sql, parameters);

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SeedStatements =>
    [
        """
        CREATE TABLE vendas (
            id          INT            NOT NULL PRIMARY KEY,
            produto     VARCHAR(50)    NOT NULL,
            valor       DECIMAL(12,2)  NULL,
            emitido_em  DATETIME       NULL,
            referencia  CHAR(36)       NULL,
            ativo       TINYINT(1)     NULL
        )
        """,
        $"""
        INSERT INTO vendas (id, produto, valor, emitido_em, referencia, ativo) VALUES
            (1, 'Teclado', 1450.90, '2026-03-14 15:09:26', '{KnownGuid}', 1),
            (2, 'Monitor', NULL,    NULL,                  NULL,          NULL)
        """,
        "CREATE PROCEDURE find_product(IN product_id INT) SELECT produto FROM vendas WHERE id = product_id",
    ];
}
