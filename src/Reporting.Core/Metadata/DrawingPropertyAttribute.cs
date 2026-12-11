namespace Reporting.Metadata;

/// <summary>Declares that a property's value can be deferred until drawing.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DrawingPropertyAttribute : Attribute;
