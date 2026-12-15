namespace Reporting.Samples.CodeFirst.Data;

/// <summary>Sales row used by Sample 01.</summary>
public sealed record Venda(
    string Cliente,
    string Produto,
    int Quantidade,
    decimal PrecoUnitario,
    DateTime DataVenda)
{
    public decimal Total => Quantidade * PrecoUnitario;
}
