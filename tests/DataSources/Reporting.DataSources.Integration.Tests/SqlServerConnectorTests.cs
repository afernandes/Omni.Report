using FluentAssertions;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

/// <summary>The contract, run against SQL Server.</summary>
public sealed class SqlServerConnectorTests(SqlServerFixture db) : SqlConnectorContractTests<SqlServerFixture>(db)
{
    protected override DataConnectionKind ProviderKind => DataConnectionKind.SqlServer;

    /// <inheritdoc/>
    protected override string LargeQuery =>
        "SELECT TOP 500 v.id, v.produto FROM vendas v CROSS JOIN sys.all_objects";
}
