namespace Reporting.Samples.CodeFirst.Reports.OrderScripts;

/// <summary>A posted order line, with its allocation basis in the original line order.</summary>
internal sealed record OrderScriptLine(string OrderNumber, string Item, int Ordered, int Available,
    decimal UnitPrice, decimal GrossBefore, decimal OrderGross, decimal OrderDiscount);
