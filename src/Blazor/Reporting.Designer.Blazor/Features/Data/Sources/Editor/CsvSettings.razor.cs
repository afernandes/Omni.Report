using Microsoft.AspNetCore.Components;
using Reporting.Data;

namespace Reporting.Designer.Blazor.Components;

public partial class CsvSettings
{
    [Parameter, EditorRequired] public DelimitedTextOptions Options { get; set; } = new();
    [Parameter] public EventCallback<DelimitedTextOptions> OptionsChanged { get; set; }
    [Parameter] public string Culture { get; set; } = "";
    [Parameter] public EventCallback<string> CultureChanged { get; set; }

    private static string Value(ChangeEventArgs args) => args.Value?.ToString() ?? "";
    private Task DelimiterChanged(ChangeEventArgs args)
        => OptionsChanged.InvokeAsync(Options with { Delimiter = Value(args) == "tab" ? '\t' : Value(args)[0] });

    private Task QuoteChanged(ChangeEventArgs args)
        => OptionsChanged.InvokeAsync(Options with
        {
            Quote = Value(args) switch
            {
                "double" => '"',
                "single" => '\'',
                _ => null
            }
        });
}
