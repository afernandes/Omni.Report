using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Elements.Text;

/// <summary>Editable caption or expression with optional text box sizing and immutable runs.</summary>
internal sealed class ElementTextContent : Notifying
{
    private string _text = string.Empty;
    public string Text { get => _text; set => Set(ref _text, value); }

    private string _expression = string.Empty;
    public string Expression { get => _expression; set => Set(ref _expression, value); }

    private double _angle;
    public double Angle { get => _angle; set => Set(ref _angle, value); }

    private bool _canGrow;
    public bool CanGrow { get => _canGrow; set => Set(ref _canGrow, value); }

    private bool _canShrink;
    public bool CanShrink { get => _canShrink; set => Set(ref _canShrink, value); }

    internal bool IsFormatted => Paragraphs.Count > 0 || TextRuns.Count > 0;
    public bool CanBreak { get; set; }
    public EquatableArray<TextParagraph> Paragraphs { get; set; } = EquatableArray<TextParagraph>.Empty;
    public EquatableArray<TextRun> TextRuns { get; set; } = EquatableArray<TextRun>.Empty;

    public void CopyTo(ElementTextContent target)
    {
        target.Angle = Angle;
        target.Text = Text;
        target.Expression = Expression;
        target.CanGrow = CanGrow;
        target.CanShrink = CanShrink;
        target.CanBreak = CanBreak;
        target.Paragraphs = Paragraphs;
        target.TextRuns = TextRuns;
    }
}
