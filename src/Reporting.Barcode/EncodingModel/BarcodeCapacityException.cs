namespace Reporting.Barcode;

/// <summary>The payload does not fit the selected symbol.</summary>
public sealed class BarcodeCapacityException() : ArgumentException("Data exceeds the selected symbol capacity.");
