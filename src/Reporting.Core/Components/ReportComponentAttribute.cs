using System.Xml;

namespace Reporting.Components;

/// <summary>The stable file identifier and toolbox metadata of an external report component.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ReportComponentAttribute : Attribute
{
    /// <summary>Declares a qualified wire ID, localizable label and toolbox icon.</summary>
    public ReportComponentAttribute(string id, string label, string icon)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(icon);
        if (!id.Contains('.')) throw new ArgumentException("Use a qualified component ID, such as vendor.badge.", nameof(id));
        Id = XmlConvert.VerifyNCName(id);
        Label = label;
        Icon = icon;
    }

    /// <summary>The stable XML and JSON identifier.</summary>
    public string Id { get; }
    /// <summary>Version of the component payload in native report files.</summary>
    public string Version { get; init; } = "1.0";
    /// <summary>The default English toolbox label and localization key.</summary>
    public string Label { get; }
    /// <summary>The icon name used in the toolbox and outline.</summary>
    public string Icon { get; }
}
