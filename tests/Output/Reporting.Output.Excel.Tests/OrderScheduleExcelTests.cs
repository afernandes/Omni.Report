using ClosedXML.Excel;
using FluentAssertions;
using Reporting.Output;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Excel.Tests;

public sealed class OrderScheduleExcelTests
{
    [Fact]
    public async Task Export_CompoundTable_KeepsEveryActionAndTimeUnderItsOrder()
    {
        var report = await Sample21_OrderSchedule.Build().PaginateAsync();
        using var workbook = new XLWorkbook(new MemoryStream(new ExcelExporter().ExportToBytes(report)));
        var sheet = workbook.Worksheet(1);
        Assert.Equal(2, sheet.SheetView.SplitRow);
        var title = sheet.Cell("B1");
        title.IsMerged().Should().BeTrue();
        title.Style.Fill.BackgroundColor.Color.ToArgb().Should().Be(XLColor.FromHtml("#164E63").Color.ToArgb());
        title.Style.Alignment.Horizontal.Should().Be(XLAlignmentHorizontalValues.Center);
        title.Style.Font.Bold.Should().BeTrue();
        var first = sheet.Cell("A3");
        first.IsMerged().Should().BeTrue();
        first.Style.Border.RightBorder.Should().Be(XLBorderStyleValues.Medium);
        first.Style.Border.LeftBorder.Should().Be(XLBorderStyleValues.None);
        first.Style.Alignment.Indent.Should().BePositive();
        var actions = new List<string>();
        string order = string.Empty;
        foreach (var row in sheet.RowsUsed())
        {
            string label = row.Cell(1).GetString();
            string action = row.Cell(2).GetString();
            string time = row.Cell(3).GetString();
            if (label == "Order")
            {
                action.Should().Be("Schedule");
                order = string.Empty;
            }
            else if (action == "Action")
            {
                time.Should().Be("Time");
            }
            else
            {
                if (label.Length > 0)
                {
                    order = label;
                    var expected = order == "Order2" ? "#FEF3C7" : "#CFFAFE";
                    row.Cell(1).Style.Fill.BackgroundColor.Color.ToArgb().Should().Be(XLColor.FromHtml(expected).Color.ToArgb());
                }
                string number = (actions.Count / 2 + 1).ToString();
                order.Should().Be("Order" + number);
                time.Should().Be((actions.Count % 2 == 0 ? "Start" : "End") + number);
                actions.Add(action);
            }
        }
        actions.Should().Equal(Enumerable.Range(1, 5).SelectMany(i => new[] { $"Pick{i}", $"Ship{i}" }));
    }
}
