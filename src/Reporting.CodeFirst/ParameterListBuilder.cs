using Reporting.Common;
using Reporting.Parameters;

namespace Reporting.CodeFirst;

/// <summary>Fluent builder for the report's parameter list.</summary>
public sealed class ParameterListBuilder
{
    private readonly List<ReportParameter> _parameters = [];

    /// <summary>Defines a single-valued report parameter of type <typeparamref name="T"/> and returns the builder for chaining.</summary>
    /// <param name="name">Unique parameter name used to reference it in expressions and queries.</param>
    /// <param name="prompt">Label shown to the user when prompting for a value; defaults to the name when omitted.</param>
    /// <param name="defaultValue">Value used when none is supplied at run time.</param>
    /// <param name="required">When true, a non-null value must be provided before the report can run.</param>
    /// <param name="availableValues">Optional set of valid/selectable values to constrain user input.</param>
    /// <param name="nullable">When true, the parameter may hold a null value.</param>
    /// <param name="allowBlank">When true, an empty string is accepted for text parameters.</param>
    /// <param name="hidden">When true, the parameter is not shown in the prompt UI.</param>
    /// <param name="description">Optional help displayed with the prompt.</param>
    /// <param name="validationMessage">Message for a missing required value.</param>
    public ParameterListBuilder Add<T>(string name, string? prompt = null, T? defaultValue = default, bool required = true,
        ParameterAvailableValues? availableValues = null, bool nullable = false, bool allowBlank = false, bool hidden = false,
        string? description = null, string? validationMessage = null)
    {
        _parameters.Add(new ReportParameter(name, typeof(T), prompt, defaultValue, AllowMultiple: false, required, availableValues,
            Nullable: nullable, AllowBlank: allowBlank, Hidden: hidden)
        { Description = description, ValidationMessage = validationMessage });
        return this;
    }

    /// <summary>Defines a multi-select parameter with ordered, typed defaults and optional choices.</summary>
    public ParameterListBuilder AddMultiple<T>(string name, IEnumerable<T>? defaultValues = null,
        string? prompt = null, bool required = true, ParameterAvailableValues? availableValues = null,
        bool nullable = false, bool allowBlank = false, bool hidden = false,
        string? description = null, string? validationMessage = null) =>
        Add(new ReportParameter(name, typeof(T), prompt, defaultValues?.ToArray(), true, required,
            availableValues, nullable, allowBlank, hidden)
        { Description = description, ValidationMessage = validationMessage });

    /// <summary>Defines a parameter whose default is evaluated during preparation.</summary>
    public ParameterListBuilder AddExpression<T>(string name, string expression,
        string? prompt = null, bool required = true, ParameterAvailableValues? availableValues = null,
        bool nullable = false, bool allowBlank = false, bool hidden = false,
        string? description = null, string? validationMessage = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        return Add(new ReportParameter(name, typeof(T), prompt, Required: required,
            AvailableValues: availableValues, Nullable: nullable, AllowBlank: allowBlank, Hidden: hidden)
        {
            Description = description,
            ValidationMessage = validationMessage,
            DefaultValueExpression = expression
        });
    }

    /// <summary>Appends a pre-built <see cref="ReportParameter"/> to the list and returns the builder for chaining.</summary>
    public ParameterListBuilder Add(ReportParameter parameter)
    {
        _parameters.Add(parameter);
        return this;
    }

    internal EquatableArray<ReportParameter> Build() => new(_parameters);
}
