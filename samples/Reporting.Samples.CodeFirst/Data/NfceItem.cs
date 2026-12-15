namespace Reporting.Samples.CodeFirst.Data;

/// <summary>Single item line on a NFC-e (Nota Fiscal de Consumidor Eletrônica) receipt.</summary>
public sealed record NfceItem(
    int Numero,
    string Codigo,
    string Descricao,
    decimal Quantidade,
    string Unidade,
    decimal ValorUnitario)
{
    public decimal ValorTotal => Quantidade * ValorUnitario;
}
