namespace Reporting.Styling;

/// <summary>Conditional format rule. When <see cref="Condition"/> evaluates to <c>true</c>
/// for the current row context, <see cref="Style"/> is layered over the element's base style.</summary>
[method: System.Text.Json.Serialization.JsonConstructor]
public sealed record ConditionalFormat(string Condition, Style Style, bool Enabled = true, bool StopIfTrue = false)
{
    /// <summary>Creates an enabled rule that allows subsequent rules to run.</summary>
    public ConditionalFormat(string Condition, Style Style) : this(Condition, Style, true, false) { }

    /// <summary>Extracts the expression and the appearance declaration.</summary>
    public void Deconstruct(out string condition, out Style style)
    {
        condition = Condition;
        style = Style;
    }
}
