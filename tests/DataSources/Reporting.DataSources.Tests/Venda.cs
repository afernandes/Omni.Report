using FluentAssertions;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Xunit;

namespace Reporting.DataSources.Tests;

public sealed record Venda(string Cliente, string Produto, int Quantidade, decimal Preco)
{
    public decimal Total => Quantidade * Preco;
}
