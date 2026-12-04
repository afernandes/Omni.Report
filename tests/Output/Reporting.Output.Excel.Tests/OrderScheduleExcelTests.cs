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
                if (label.Length > 0) order = label;
                string number = (actions.Count / 2 + 1).ToString();
                order.Should().Be("Order" + number);
                time.Should().Be((actions.Count % 2 == 0 ? "Start" : "End") + number);
                actions.Add(action);
            }
        }
        actions.Should().Equal(Enumerable.Range(1, 5).SelectMany(i => new[] { $"Pick{i}", $"Ship{i}" }));
    }
}
