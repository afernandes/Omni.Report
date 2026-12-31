using Reporting.Common;
using Reporting.Globalization;
using Reporting.Parameters;

namespace Reporting.Layout;

/// <summary>Localizes display metadata while preserving typed values and query bindings.</summary>
public static class ParameterContent
{
    /// <summary>Projects the prompt, help, required warning and static options.</summary>
    public static ReportParameter Localize(this ReportParameter parameter, ReportMessages messages) =>
        Project(parameter, message => messages.Text(message.Key, message.Original));

    /// <summary>Resolves a static or query-backed option by its unmodified value.</summary>
    public static string OptionLabel(this ReportParameter parameter, ParameterValue option, ReportMessages messages) =>
        messages.Text(OptionKey(parameter, option), option.Label ?? option.Value);

    internal static ReportParameter Project(ReportParameter parameter, Func<ReportMessage, string> resolve)
    {
        string prefix = Prefix(parameter);
        return parameter with
        {
            Prompt = resolve(new(parameter.PromptKey ?? $"{prefix}.Prompt", parameter.Prompt ?? parameter.Name)),
            Description = string.IsNullOrWhiteSpace(parameter.Description) ? parameter.Description :
                resolve(new($"{prefix}.Description", parameter.Description)),
            ValidationMessage = string.IsNullOrWhiteSpace(parameter.ValidationMessage) ? parameter.ValidationMessage :
                resolve(new($"{prefix}.ValidationMessage", parameter.ValidationMessage)),
            AvailableValues = parameter.AvailableValues is not { IsQuery: false } list ? parameter.AvailableValues :
                list with
                {
                    Values = EquatableArray.From(list.Values.Select(option => option with
                    {
                        Label = resolve(new(OptionKey(parameter, option), option.Label ?? option.Value))
                    }))
                }
        };
    }

    private static string OptionKey(ReportParameter parameter, ParameterValue option) =>
        $"{Prefix(parameter)}.Values.{Uri.EscapeDataString(option.Value)}.Label";

    private static string Prefix(ReportParameter parameter) =>
        parameter.PromptKey is { } key && key.EndsWith(".Prompt", StringComparison.Ordinal)
            ? key[..^7] : $"Parameters.{parameter.Name}";
}
