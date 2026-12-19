using Reporting.Expressions;
using Reporting.Layout.Tabular;

namespace Reporting.Layout.Pagination;

internal interface IAnalysisCollector
{
    void Start(ReportExpressionContext context);
    void Add(ReportExpressionContext context, ExpressionEvaluator evaluator, CancellationToken token);
    AnalysisTable Finish();
}
