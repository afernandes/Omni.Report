using System.Data.Common;
using Testcontainers.MsSql;
using Testcontainers.MySql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

/// <summary>SQL Server 2022 in a container.</summary>
public sealed class SqlServerFixture : DbEngineFixture
{
    // Imagem pinada: o construtor sem parâmetro está obsoleto no Testcontainers 4.13, e uma tag fixa
    // deixa o CI reproduzível — "latest" faria a suíte mudar de comportamento sem nenhum commit.
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU16-ubuntu-22.04").Build();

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
    protected override DbConnection OpenRaw() => new Microsoft.Data.SqlClient.SqlConnection(ConnectionString);

    /// <inheritdoc/>
    public override IReportDataSource CreateDataSource(string name, string sql,
        IReadOnlyDictionary<string, object?>? parameters = null)
        => new SqlServer.SqlServerDataSource(name, ConnectionString, sql, parameters);

    /// <inheritdoc/>
    protected override IReadOnlyList<string> SeedStatements =>
    [
        """
        CREATE TABLE vendas (
            id          INT              NOT NULL PRIMARY KEY,
            produto     NVARCHAR(50)     NOT NULL,
            valor       DECIMAL(12,2)    NULL,
            emitido_em  DATETIME2        NULL,
            referencia  UNIQUEIDENTIFIER NULL,
            ativo       BIT              NULL
        )
        """,
        $"""
        INSERT INTO vendas (id, produto, valor, emitido_em, referencia, ativo) VALUES
            (1, N'Teclado', 1450.90, '2026-03-14T15:09:26', '{KnownGuid}', 1),
            (2, N'Monitor', NULL,    NULL,                  NULL,         NULL)
        """,
        "CREATE PROCEDURE find_product @product_id INT AS SELECT produto FROM vendas WHERE id = @product_id",
    ];
}
