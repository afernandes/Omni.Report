using Reporting.Data;

namespace Reporting.Authoring;

/// <summary>A selectable field. Captions never replace identifiers in expressions.</summary>
public sealed record BlueprintField(string Name, string Caption, Type? DataType, bool Calculated)
{
    /// <summary>True when the source supplies no concrete type.</summary>
    public bool IsUnknown => DataType is null || DataType == typeof(object);

    /// <summary>True for numeric values that can be suggested for Sum.</summary>
    public bool IsNumeric => DataType is not null && !DataType.IsEnum &&
        Type.GetTypeCode(DataType) is >= TypeCode.SByte and <= TypeCode.Decimal;

    /// <summary>Lists physical and calculated fields with their underlying types.</summary>
    public static IReadOnlyList<BlueprintField> From(DataSourceDefinition source)
    {
        static Type? Unwrap(Type? type) => type is null ? null : Nullable.GetUnderlyingType(type) ?? type;
        return source.Fields.Select(field => new BlueprintField(field.Name,
                string.IsNullOrWhiteSpace(field.DisplayName) ? field.Name : field.DisplayName, Unwrap(field.FieldType), false))
            .Concat(source.CalculatedFields.Select(field =>
                new BlueprintField(field.Name, field.Name, Unwrap(field.ResultType), true)))
            .DistinctBy(field => field.Name).ToArray();
    }
}
