using FluentAssertions;
using Reporting.Layout.Primitives;
using Reporting.Output;
using Reporting.Samples.CodeFirst.Reports;
using UglyToad.PdfPig;
using Xunit;

namespace Reporting.Output.Pdf.Tests;

public sealed class OrderSchedulePdfTests
{
    [Fact]
    public async Task Export_CompoundTable_PlacesEveryWordInsideItsPreviewCellOnEveryPage()
    {
        var report = await Sample21_OrderSchedule.Build().PaginateAsync();
        using var pdf = PdfDocument.Open(new SkiaPdfExporter().ExportToBytes(report));
        pdf.NumberOfPages.Should().Be(4);
        foreach (var page in pdf.GetPages())
        {
            var words = page.GetWords().ToArray();
            var preview = report.Pages[page.Number - 1].Primitives.OfType<DrawTextPrimitive>().ToArray();
            words.Select(w => w.Text).Should().BeEquivalentTo(preview.Select(p => p.Text));
            foreach (var primitive in preview)
            {
                var word = words.Single(w => w.Text == primitive.Text);
                var cell = primitive.Bounds;
                word.BoundingBox.Left.Should().BeInRange(cell.X.ToPoints() - 1, cell.Right.ToPoints());
                word.BoundingBox.Right.Should().BeLessThanOrEqualTo(cell.Right.ToPoints() + 1);
                double middle = (double)page.Height - (word.BoundingBox.Top + word.BoundingBox.Bottom) / 2;
                middle.Should().BeApproximately((cell.Y.ToPoints() + cell.Bottom.ToPoints()) / 2, 3);
            }
        }
    }
}
