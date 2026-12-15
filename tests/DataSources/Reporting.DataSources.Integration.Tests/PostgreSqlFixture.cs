using System.Data.Common;
using Testcontainers.MsSql;
using Testcontainers.MySql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

/// <summary>PostgreSQL in a container.</summary>
public sealed class PostgreSqlFixture : DbEngineFixture
{
    private readonly PostgreSqlContainer _container =
        new PostgreSqlBuilder("postgres:17.2-alpine").Build();

    /// <inheritdoc/>
    public override async Task InitializeAsync()
    {
        await _container.StartAsync();
        SetConnectionString(_container.GetConnectionString());
        await SeedAsync();
    }

    /// <inheritdoc/>
    public override Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <inheritdoc/>
    protected override DbConnection OpenRaw() => new Npgsql.NpgsqlConnection(ConnectionString);

    /// <inheritdoc/>
    public override IReportDataSource CreateDataSource(string name, string sql,
        IReadOnlyDictionary<string, object?>? parameters = null)
        => new PostgreSql.PostgreSqlDataSource(name, ConnectionString, sql, parameters);

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SeedStatements =>
    [
        """
        CREATE TABLE vendas (
            id          INTEGER        NOT NULL PRIMARY KEY,
            produto     VARCHAR(50)    NOT NULL,
            valor       NUMERIC(12,2)  NULL,
            emitido_em  TIMESTAMP      NULL,
            referencia  UUID           NULL,
            ativo       BOOLEAN        NULL
        )
        """,
        $"""
        INSERT INTO vendas (id, produto, valor, emitido_em, referencia, ativo) VALUES
            (1, 'Teclado', 1450.90, TIMESTAMP '2026-03-14 15:09:26', '{KnownGuid}', TRUE),
            (2, 'Monitor', NULL,    NULL,                            NULL,          NULL)
        """,
        "CREATE PROCEDURE find_product(IN product_id integer) LANGUAGE SQL AS $$ SELECT produto FROM vendas WHERE id = product_id $$",
    ];
}
