using Reporting.Elements;

namespace Reporting.Designer.Blazor.Features.Tablix.Data;

internal sealed class MatrixValue
{
    private readonly TablixCell _anchor;
    private readonly TextBoxElement _text;
    private readonly string _initial;

    public MatrixValue(TablixCell anchor)
    {
        _anchor = anchor;
        _text = (TextBoxElement)anchor.Content!;
        Title = anchor.MeasureTitle ?? "";
        Format = _text.Style.Format ?? "";
        Operand = _text.Expression;
        foreach (string function in new[] { "Sum", "Count" })
        {
            if (Operand.StartsWith(function + "(", StringComparison.OrdinalIgnoreCase) && Operand.EndsWith(')'))
            {
                Aggregation = function;
                Operand = Operand[(function.Length + 1)..^1];
                break;
            }
        }
        _initial = Formula;
    }

    public string Title { get; set; }
    public string Operand { get; set; }
    public string Aggregation { get; set; } = "";
    public string Format { get; set; }
    public string Formula => Aggregation.Length == 0 ? Operand : $"{Aggregation}({Operand})";

    public TablixCell Build(int column) => _anchor with
    {
        ColumnIndex = column,
        MeasureTitle = string.IsNullOrWhiteSpace(Title) ? null : Title.Trim(),
        Content = _text with
        {
            Expression = Formula == _initial ? _text.Expression : Formula,
            Style = _text.Style with { Format = string.IsNullOrWhiteSpace(Format) ? null : Format.Trim() }
        }
    };
}
