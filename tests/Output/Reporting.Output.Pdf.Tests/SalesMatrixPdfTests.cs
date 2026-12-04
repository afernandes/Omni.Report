using System.Globalization;
using FluentAssertions;
using Reporting.Output;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class SalesMatrixPdfTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Export_SalesMatrix_AssociatesEveryAmountWithItsRowPeriodAndMeasure(bool narrow)
    {
        var rendered = await Sample20_SalesMatrix.Build(narrow).PaginateAsync();
        using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(rendered));
        pdf.NumberOfPages.Should().Be(narrow ? 3 : 1);
        string[] periods = ["Jan", "Feb", "Total"];
        string[] stores = ["Central", "North", "Total"];
        decimal[][] expected = [[7, 58.01m, 2, 20, 9, 78.01m], [1, 9.99m, 0, 0, 1, 9.99m], [8, 68, 2, 20, 10, 88]];
        foreach (var page in pdf.GetPages())
        {
            var words = page.GetWords().ToArray();
            var headers = words.Where(w => w.Text is "Units" or "Revenue").OrderBy(w => w.BoundingBox.Left).ToArray();
            headers.Should().HaveCount(narrow ? 2 : 6);
            for (int col = 0; col < headers.Length; col++)
            {
                int physical = narrow ? 2 * (page.Number - 1) + col : col;
                var header = headers[col];
                header.Text.Should().Be(physical % 2 == 0 ? "Units" : "Revenue");
                var period = words.Single(w => w.Text == periods[physical / 2] && w.BoundingBox.Bottom > header.BoundingBox.Top);
                Math.Abs(period.BoundingBox.Left - headers[col - col % 2].BoundingBox.Left).Should().BeLessThan(2);
                for (int row = 0; row < stores.Length; row++)
                {
                    var label = words.Single(w => w.Text == stores[row] && w.BoundingBox.Top < header.BoundingBox.Bottom);
                    double right = col + 1 < headers.Length ? headers[col + 1].BoundingBox.Left - 2 : (double)page.Width;
                    var value = string.Concat(words.Where(w => Math.Abs(w.BoundingBox.Bottom - label.BoundingBox.Bottom) < 2
                        && w.BoundingBox.Left >= header.BoundingBox.Left - 2 && w.BoundingBox.Left < right)
                        .OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
                    decimal.Parse(value, NumberStyles.Currency, CultureInfo.GetCultureInfo("pt-BR")).Should().Be(expected[row][physical]);
                }
            }
        }
    }
}
