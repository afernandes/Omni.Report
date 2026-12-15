namespace Reporting.Samples.CodeFirst.Data;

/// <summary>A store branch with geo-coordinates — plotted by the Map element in Sample 14.</summary>
public sealed record Filial(string Nome, string Uf, double Lat, double Lon, decimal Faturamento);
