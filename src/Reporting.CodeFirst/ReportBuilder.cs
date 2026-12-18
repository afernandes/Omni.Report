using System.Linq.Expressions;
using Reporting.Authoring;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Parameters;
using Reporting.Styling;

namespace Reporting.CodeFirst;

/// <summary>Entry point of the fluent code-first API. Chains description of a report and
/// produces a <see cref="Report"/> bound to an internal data source registry.</summary>
public static class ReportBuilder
{
    /// <summary>Starts a new fluent report definition with the given report name and returns the
    /// builder root to chain page setup, data sources, and bands.</summary>
    public static ReportBuilderRoot Create(string name) => new(name);

    /// <summary>Binds an independent copy of a ready application layout to runtime data.</summary>
    public static Report FromTemplate(ReportStarter template, DataSourceRegistry dataSources) =>
        new(template.Create(), dataSources);

    /// <summary>Runs a registered application generator with the same inputs as the Designer.</summary>
    public static Report FromWizard(IReportWizard wizard, ReportBlueprint plan, ReportDefinition schema,
        IReadOnlyDictionary<string, string> options, DataSourceRegistry dataSources) =>
        new(wizard.Create(plan, schema, options), dataSources);

    /// <summary>Creates an editable definition from the same blueprint and schema used by the Designer.</summary>
    public static Report FromBlueprint(ReportBlueprint blueprint, ReportDefinition schema, DataSourceRegistry dataSources)
    {
        var definition = blueprint.BuildFrom(schema);
        if (ParameterDependencies.Check(definition.Parameters) is { } issue)
            throw new ArgumentException(issue, nameof(schema));
        return new(definition, dataSources);
    }
}
