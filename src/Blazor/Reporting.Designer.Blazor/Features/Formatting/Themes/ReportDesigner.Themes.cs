using Microsoft.AspNetCore.Components;
using Reporting.Layout;
using Reporting.Styling;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    /// <summary>Versioned themes authorized by the host for the current company.</summary>
    [Parameter] public ReportThemeCatalog? ThemeCatalog { get; set; }

    /// <summary>Allows the user to preview local declarative theme files without registering them.</summary>
    [Parameter] public bool AllowThemeImport { get; set; }

    private ReportThemeCatalog? _activeCatalog;
    private bool _allowThemeImport;
    private bool _themeScopeInitialized;
    private bool _themesOpen;

    protected override void OnParametersSet()
    {
        if (_themeScopeInitialized && ReferenceEquals(_activeCatalog, ThemeCatalog) && _allowThemeImport == AllowThemeImport)
        {
            return;
        }

        _themeScopeInitialized = true;
        _activeCatalog = ThemeCatalog;
        _allowThemeImport = AllowThemeImport;
        foreach (var tab in State.Tabs)
        {
            tab.Report.SetPreviewTheme(null);
        }
        ApplyTheme(null);
    }

    private void ApplyTheme(ReportTheme? theme)
    {
        State.Report.SetPreviewTheme(theme);
        _themesOpen = false;
        _layoutDiagnostics = null;
        ResetExcel();
        _preview.Reset();
        State.IsPreviewing = false;
    }

    private ReportDefinition PreviewDefinition()
    {
        var definition = State.BuildDefinition();
        return State.Report.PreviewTheme is null ? definition : definition with { NamedStyles = State.Report.PreviewStyles };
    }
}
