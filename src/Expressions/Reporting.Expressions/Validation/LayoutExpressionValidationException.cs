namespace Reporting.Expressions;

/// <summary>Raised before pagination when a property cannot resolve its declared dependencies.</summary>
public sealed class LayoutExpressionValidationException(LayoutExpressionDiagnostic diagnostic)
    : InvalidOperationException(diagnostic.Format())
{
    /// <summary>The original diagnostic, available for display in the caller's language.</summary>
    public LayoutExpressionDiagnostic Diagnostic { get; } = diagnostic;
}
