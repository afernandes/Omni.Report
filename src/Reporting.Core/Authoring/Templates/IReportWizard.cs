namespace Reporting.Authoring;

/// <summary>Host generator producing regular editable definitions. Options are not runtime report parameters.</summary>
public interface IReportWizard
{
    /// <summary>Gallery metadata.</summary>
    ReportTemplateDescriptor Descriptor { get; }

    /// <summary>Base layout and editing capabilities exposed by the wizard.</summary>
    ReportTemplate Layout => ReportTemplate.Tabular;

    /// <summary>Extra fields to render in the layout step.</summary>
    IReadOnlyList<WizardOption> Options => [];

    /// <summary>Whether the selection must include a numeric field.</summary>
    bool RequiresNumericField => false;

    /// <summary>Transforms a validated draft into a report using trusted application code.</summary>
    ReportDefinition Generate(ReportBlueprint plan, ReportDefinition schema, IReadOnlyDictionary<string, string> values);
}
