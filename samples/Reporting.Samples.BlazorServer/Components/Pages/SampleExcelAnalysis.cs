using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.Viewer.Blazor;

namespace Reporting.Samples.BlazorServer.Components.Pages;

/// <summary>Only server-created demo reports can supply an analysis query.</summary>
internal static class SampleExcelAnalysis
{
    internal static Report Build()
    {
        const int count = 100_000;
        var rows = Enumerable.Range(1, count).Select(id => new
        {
            Id = id,
            Product = $"Item {id:D6}",
            Amount = id / 100m
        });

        return ReportBuilder.Create("Sales analysis")
            .DataSource("Sales", rows)
            .DetailDataSet("Sales")
            .ReportHeader(header => header.Height(25)
                .Label("Sales analysis").At(0, 0).Size(150, 10)
                .Label("100,000 records available in Excel").At(0, 12).Size(150, 8))
            .Detail(detail => detail.Height(0))
            .Analysis("Sales", "Sales",
                new AnalysisColumn("Id", "Fields.Id", AnalysisValueType.Integer),
                new AnalysisColumn("Product", "Fields.Product", AnalysisValueType.Text),
                new AnalysisColumn("Amount", "Fields.Amount", AnalysisValueType.Number, "N2"))
            .Build();
    }

    internal static ExcelAnalysis? Create(Report trusted, IReadOnlyDictionary<string, object?>? parameters = null)
    {
        var definition = trusted.Definition;
        if (definition.Analysis is not { } projection) return null;
        return new ExcelAnalysis(definition, trusted.StreamAnalysis(
            (current, column) => ReferenceEquals(current, definition) && projection.Columns.Contains(column), parameters));
    }
}
