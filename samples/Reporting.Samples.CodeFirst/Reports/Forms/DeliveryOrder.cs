namespace Reporting.Samples.CodeFirst.Reports;

public sealed record DeliveryOrder(string Customer, string Reference, string Route, decimal Value)
{
    public string ValueText => FormattableString.Invariant($"USD {Value:N2}");
}
