using Reporting.Layout.Tabular;

namespace Reporting.Viewer.Blazor;

internal sealed class ExcelGroupingSink(IAnalysisSink target, int? key, string name, string[] columns) : IAnalysisSink
{
    public void Start(AnalysisTable schema)
    {
        if (schema.Name != name || !schema.Headers.Take(columns.Length).SequenceEqual(columns))
        {
            throw new InvalidOperationException("The analysis projection changed. Refresh the report.");
        }
        target.Start(schema with { GroupColumn = key });
    }

    public void WriteRow(IReadOnlyList<object?> row) => target.WriteRow(row);
}
