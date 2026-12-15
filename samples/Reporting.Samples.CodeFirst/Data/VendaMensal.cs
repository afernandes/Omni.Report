namespace Reporting.Samples.CodeFirst.Data;

/// <summary>Monthly sales with a target — drives the charts, sparkline, gauge and data bars in
/// Sample 12 (visual dashboard).</summary>
public sealed record VendaMensal(string Mes, decimal Total, decimal Meta);
