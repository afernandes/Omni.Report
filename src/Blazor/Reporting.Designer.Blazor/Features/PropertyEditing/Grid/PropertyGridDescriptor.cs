using System.Collections.Concurrent;
using System.Reflection;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Services;

/// <summary>One editable property surfaced to the metadata-driven PropertyGrid. <c>Get</c> reads the
/// current value; <c>Set</c> returns a NEW element with the property changed (immutable
/// <c>record with</c>) without mutating the input.</summary>
public sealed record PropertyGridDescriptor(
    string Name,
    string Label,
    string? Placeholder,
    Type Type,
    string Editor,
    string Category,
    int Order,
    Func<object, object?> Get,
    Func<object, object?, object> Set,
    bool Bindable = false,
    string? PropertyPath = null,
    bool HasDefault = false,
    object? DefaultValue = null)
{
    /// <summary>The dotted path used to bind this property to an expression in
    /// <see cref="ReportElement.PropertyExpressions"/>. Equals <see cref="Name"/> for a direct property
    /// (e.g. <c>"Direction"</c>, <c>"FillColor"</c>); a nested-record property would carry a dotted path
    /// (e.g. <c>"Style.ForeColor"</c>).</summary>
    public string Path => PropertyPath ?? Name;

    /// <summary>True when the model selected an editor by ID.</summary>
    public bool ExplicitEditor { get; init; }

    /// <summary>Optional help text provided by the model.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the member accepts null according to its CLR type and nullable annotations.</summary>
    public bool IsNullable { get; init; } = Nullable.GetUnderlyingType(Type) is not null || !Type.IsValueType;
}
