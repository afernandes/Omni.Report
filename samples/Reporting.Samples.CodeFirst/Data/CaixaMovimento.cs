namespace Reporting.Samples.CodeFirst.Data;

/// <summary>Cashier movement row used by Sample 03 (movimento de caixa).</summary>
public sealed record CaixaMovimento(
    DateTime Data,
    string Documento,
    string FormaPagamento,
    decimal Valor);
