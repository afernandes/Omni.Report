using Reporting.Designer.Blazor.DataConnect;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.DataSources.Integration.Tests;

public abstract partial class SqlConnectorContractTests<TFixture>
{
    protected abstract DataConnectionKind ProviderKind { get; }

    [DockerFact]
    public async Task ListSchemaAsync_LiveDatabase_DiscoversKeysAndPreviewsRows()
    {
        var service = new DesignerDataConnect();
        var schema = await service.ListSchemaAsync(ProviderKind, _db.ConnectionString);
        Assert.Null(schema.Error);
        var table = Assert.Single(schema.Tables, item => item.Name == "vendas");
        Assert.Contains(table.Columns, column => column.Name == "id" && column.IsPrimaryKey);
        Assert.Contains(table.Columns, column => column.Name == "valor" && column.IsNullable);
        const string sql = "SELECT id, produto FROM vendas ORDER BY id";
        var preview = await service.PreviewAsync(ProviderKind, _db.ConnectionString, sql, maxRows: 1);
        Assert.Null(preview.Error);
        Assert.Equal("Teclado", Assert.Single(preview.Rows)["produto"]);
    }

    [DockerFact]
    public async Task DiscoverProcedureSignatureAsync_LiveDatabase_DescribesIntegerInput()
    {
        var service = new DesignerDataConnect();
        var result = await service.DiscoverProcedureSignatureAsync(ProviderKind, _db.ConnectionString, "find_product");
        Assert.Null(result.Error);
        var parameter = Assert.Single(result.Parameters);
        Assert.Equal(typeof(int), parameter.ClrType);
        Assert.False(parameter.IsOutput);
    }
}
