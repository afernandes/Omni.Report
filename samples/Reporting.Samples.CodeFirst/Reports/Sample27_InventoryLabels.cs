using Reporting.CodeFirst;
using Reporting.Styling;

namespace Reporting.Samples.CodeFirst.Reports;

/// <summary>One stock label per detail record, flowing down the page before moving to the next column.</summary>
public static class Sample27_InventoryLabels
{
    public static Report Build()
    {
        string[] products =
        [
            "Grid notebook", "Binder clips", "Packing tape", "Index cards", "Desk organizer",
            "Document tray", "Graphite pencils", "File folders", "Sticky notes", "Whiteboard markers",
            "Staple remover", "Paper clips", "Shipping envelopes", "Archive box", "Letter opener",
            "Pencil sharpener", "Ballpoint pens", "Correction tape", "Pocket calculator", "Desk calendar",
        ];
        var inventory = products.Select((product, index) => new
        {
            Product = product,
            LabelNumber = $"Label {index + 1:D3}",
            Sku = $"ST-{1001 + index}",
            Bin = $"Bin {(char)('A' + index / 5)}-{index % 5 + 1:D2}",
        });

        return ReportBuilder.Create("Inventory labels")
            .Page(page => page.A4().Portrait().Margins(12.5).Columns(2, spacingMm: 5).Labels(heightMm: 42, rowSpacingMm: 3))
            .DataSource("Inventory", inventory)
            .DetailDataSet("Inventory")
            .Detail(detail => detail.Height(42)
                .Rectangle().At(0, 0).Size(90, 42)
                    .Border(BorderLineStyle.Solid, 0.5, Color.FromHex("#9CA9AD"))
                .Text("{Fields.LabelNumber}").At(4, 3).Size(40, 5)
                    .Font("Arial", 9, FontStyle.Bold).Color(Color.FromHex("#345665"))
                .Text("{Fields.Bin}").At(47, 3).Size(39, 5)
                    .Font("Arial", 9).AlignRight()
                .Text("{Fields.Product}").At(4, 10).Size(82, 8)
                    .Font("Arial", 16, FontStyle.Bold)
                .Barcode("Fields.Sku").At(4, 21).Size(54, 17))
            .Build();
    }
}
