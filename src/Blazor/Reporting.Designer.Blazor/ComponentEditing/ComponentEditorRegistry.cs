using Reporting.Designer.Blazor.PropertyEditing.Sections;
using Reporting.Elements;

namespace Reporting.Designer.Blazor.ComponentEditing;

/// <summary>Maps a concrete report model to a trusted editor supplied by the application.</summary>
public sealed class ComponentEditorRegistry
{
    private readonly Dictionary<Type, Type> _editors = new()
    {
        [typeof(ImageElement)] = typeof(ImagePropertySection),
        [typeof(BarcodeElement)] = typeof(CodeEditorSection),
        [typeof(TablixElement)] = typeof(TablixPropertySection),
        [typeof(ChartElement)] = typeof(ChartEditorSection),
        [typeof(SubreportElement)] = typeof(SubreportEditorSection)
    };

    public ComponentEditorRegistry Register<TElement, TEditor>()
        where TElement : ReportElement
        where TEditor : PropertySectionComponent
    {
        _editors[typeof(TElement)] = typeof(TEditor);
        return this;
    }

    internal Type? Resolve(ReportElement element) => _editors.GetValueOrDefault(element.GetType());
}
