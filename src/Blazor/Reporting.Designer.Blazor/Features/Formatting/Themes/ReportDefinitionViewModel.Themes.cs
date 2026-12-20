using Reporting.Common;
using Reporting.Layout;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed partial class ReportDefinitionViewModel
{
    // The preview belongs to the open template, never to the serialized definition or its undo stack.
    internal ReportTheme? PreviewTheme { get; private set; }

    internal EquatableDictionary<string, Style> PreviewStyles => PreviewTheme is null
        ? NamedStyles : ReportThemeCatalog.Compose(NamedStyles, PreviewTheme);

    internal void SetPreviewTheme(ReportTheme? theme)
    {
        PreviewTheme = theme;
        _styleResolver = null;
    }
}
