namespace Reporting.Samples.CodeFirst.Reports.RichText;

internal sealed record ReceiptOrder(int Id, string Customer, string Item, decimal Subtotal, decimal Discount)
{
    public decimal Total => Subtotal - Discount;

    public static IReadOnlyList<ReceiptOrder> All { get; } =
    [
        new(1041, "Maya Chen", "Desk lamp", 159.90m, 20m),
        new(1042, "Leo Silva", "Notebook", 34.90m, 0m),
        new(1043, "Sam Reed", "Laptop stand", 210m, 35.50m),
        new(1044, "Ada Park", "Pen set", 48m, 0m),
        new(1045, "Ina Costa", "Cable kit", 89.50m, 10m)
    ];
}
