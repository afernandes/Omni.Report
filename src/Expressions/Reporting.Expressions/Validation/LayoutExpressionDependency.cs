using Reporting.Metadata;

namespace Reporting.Expressions;

internal readonly record struct LayoutExpressionDependency(string Name, string? Formula,
    string? Source, ReportEvaluationPhase Phase, bool Available = true, bool DeclaredLater = false);
