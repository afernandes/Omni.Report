using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.Components;

public partial class RuleComparison
{
    [Parameter] public IReadOnlyList<string> Operands { get; set; } = [];
    [Parameter] public EventCallback<string> OnCreate { get; set; }

    private static readonly string[] Operators = ["=", "<>", ">", ">=", "<", "<="];
    private static readonly string[] Types = ["Number", "Text", "Boolean"];
    private string _operand = "";
    private string _operator = "=";
    private string _type = "Number";
    private string _boolean = "true";
    private string _value = "0";

    protected override void OnParametersSet()
    {
        if (!Operands.Contains(_operand)) _operand = Operands.FirstOrDefault() ?? "";
    }

    private string? Literal => _type switch
    {
        "Text" => "'" + _value.Replace("\\", "\\\\").Replace("'", "\\'") + "'",
        "Boolean" => _boolean,
        _ => decimal.TryParse(_value.Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var number) ? number.ToString(CultureInfo.InvariantCulture) : null
    };

    private Task CreateAsync() => Literal is { } literal
        ? OnCreate.InvokeAsync($"{_operand} {_operator} {literal}") : Task.CompletedTask;
}
