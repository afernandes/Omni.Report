namespace Reporting.Authoring;

/// <summary>Validates the same source selection and options for visual and programmatic creation.</summary>
public static class ReportWizard
{
    /// <summary>Checks the source requirement without reading records.</summary>
    public static bool AcceptsSelection(this IReportWizard wizard, IEnumerable<BlueprintField> fields,
        IEnumerable<string> selection) =>
        !wizard.RequiresNumericField || fields.Any(field => field.IsNumeric && selection.Contains(field.Name));

    /// <summary>Returns localizable issues before invoking the generator.</summary>
    public static IEnumerable<BlueprintIssue> CheckOptions(this IReportWizard wizard, ReportBlueprint plan,
        ReportDefinition schema, IReadOnlyDictionary<string, string> values)
    {
        if (plan.Template != wizard.Layout)
            yield return new("wizard.layout", "Template", "Choose the layout required by the generator.");
        var source = schema.DataSources.FirstOrDefault(item => item.Name == plan.Source);
        if (source is not null && !wizard.AcceptsSelection(BlueprintField.From(source), plan.Fields ?? []))
            yield return new("wizard.numeric", "Fields", "Select at least one numeric field for this template.");
        foreach (var option in wizard.Options)
        {
            var value = values.GetValueOrDefault(option.Key, option.DefaultValue);
            if (option.Required && string.IsNullOrWhiteSpace(value))
                yield return new("wizard.required", option.Key, "Enter a value for {0}.", option.Label);
            if (option.ToggleDefault.HasValue && !bool.TryParse(value, out _))
                yield return new("wizard.boolean", option.Key, "Choose a valid value for {0}.", option.Label);
        }
        foreach (var key in values.Keys.Where(key => !wizard.Options.Any(option => option.Key == key)))
            yield return new("wizard.unknown", key, "Unknown template option: {0}.", key);
    }

    /// <summary>Generates a definition from the supplied options, filling omitted defaults.</summary>
    public static ReportDefinition Create(this IReportWizard wizard, ReportBlueprint plan, ReportDefinition schema,
        IReadOnlyDictionary<string, string> values)
    {
        var issue = plan.Validate(schema.DataSources).Concat(wizard.CheckOptions(plan, schema, values))
            .FirstOrDefault(item => item.IsError);
        if (issue is not null)
            throw new ArgumentException(string.Format(issue.Message, issue.Field), issue.Path);
        var options = wizard.Options.ToDictionary(option => option.Key,
            option => values.GetValueOrDefault(option.Key, option.DefaultValue).Trim(), StringComparer.Ordinal);
        var definition = wizard.Generate(plan, schema, options);
        if (Parameters.ParameterDependencies.Check(definition.Parameters) is { } error)
            throw new ArgumentException(error, nameof(schema));
        return definition;
    }
}
