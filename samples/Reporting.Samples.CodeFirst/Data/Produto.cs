namespace Reporting.Samples.CodeFirst.Data;

/// <summary>Product master record used by Sample 02 (espelho de produtos).</summary>
public sealed record Produto(
    string Codigo,
    string Descricao,
    string Ean13,
    decimal PrecoVarejo,
    decimal PrecoAtacado);
