using Reporting.Common;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.Elements;

/// <summary>A data-bound text cell. <see cref="Expression"/> is either a raw expression
/// (e.g. <c>Fields.Total</c>) or a template containing <c>{expr:format}</c> placeholders.</summary>
/// <remarks>Use paragraphs for structured content or TextRuns for a single formatted paragraph.</remarks>
[TextStyled]
public sealed record TextBoxElement : TextElement
{
    /// <summary>Either a raw expression (<c>Fields.Total</c>) or a template mixing literal text with
    /// <c>{expr:format}</c> placeholders. Ignored when <c>TextRuns</c> is non-empty.</summary>
    public required string Expression { get; init; }

    /// <summary>If true, the element grows vertically to fit wrapped content.</summary>
    [PropertyGrid(Category = "Behavior", Order = 1)]
    public bool CanGrow { get; init; }

    /// <summary>If true, the element shrinks vertically when content is shorter than bounds.</summary>
    [PropertyGrid(Category = "Behavior", Order = 2)]
    public bool CanShrink { get; init; }

    /// <inheritdoc />
    public override string? GetRotationError(bool beforeEvaluation = false)
    {
        if (beforeEvaluation && PropertyExpressions.ContainsKey(nameof(Angle))) return null;
        if (base.GetRotationError(beforeEvaluation) is { } error) return error;
        if (Angle == 0) return null;
        if (CanBreak || TextRuns.Count > 0 || Paragraphs.Count > 0)
        {
            return "Rotated text requires plain text without page breaks.";
        }
        bool grow = CanGrow && !(beforeEvaluation && PropertyExpressions.ContainsKey(nameof(CanGrow)));
        bool shrink = CanShrink && !(beforeEvaluation && PropertyExpressions.ContainsKey(nameof(CanShrink)));
        return Angle is 90 or 270 && (grow || shrink) ? "Turn off CanGrow and CanShrink for vertical text." : null;
    }

    /// <summary>Structured content takes precedence over the flat runs and expression.</summary>
    public EquatableArray<TextParagraph> Paragraphs { get; init; } = EquatableArray<TextParagraph>.Empty;

    /// <summary>Allow a growing text box to continue on a new column at a line boundary.</summary>
    public bool CanBreak { get; init; }

    /// <summary>RDL <c>&lt;TextRuns&gt;</c> — ordered list of formatted runs. Each run
    /// has its own value (expression/literal), optional style override, and optional
    /// inline action. Empty = single-expression mode (legacy).</summary>
    public EquatableArray<TextRun> TextRuns { get; init; } = EquatableArray<TextRun>.Empty;
}
