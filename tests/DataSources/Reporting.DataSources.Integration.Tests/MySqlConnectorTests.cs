using FluentAssertions;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

/// <summary>The contract, run against MySQL.</summary>
public sealed class MySqlConnectorTests(MySqlFixture db) : SqlConnectorContractTests<MySqlFixture>(db)
{
    protected override DataConnectionKind ProviderKind => DataConnectionKind.MySql;

    /// <inheritdoc/>
    protected override string LargeQuery =>
        "SELECT v.id, v.produto FROM vendas v, information_schema.columns LIMIT 500";
}
