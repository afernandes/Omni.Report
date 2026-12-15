using FluentAssertions;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

/// <summary>The contract, run against PostgreSQL.</summary>
public sealed class PostgreSqlConnectorTests(PostgreSqlFixture db) : SqlConnectorContractTests<PostgreSqlFixture>(db)
{
    protected override DataConnectionKind ProviderKind => DataConnectionKind.PostgreSql;

    /// <inheritdoc/>
    protected override string LargeQuery =>
        "SELECT v.id, v.produto FROM vendas v CROSS JOIN generate_series(1, 250) LIMIT 500";
}
