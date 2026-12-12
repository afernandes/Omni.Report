using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Styling;
using Reporting.Designer.Blazor;
using Reporting.Designer.Blazor.Components;
using Reporting.Designer.Blazor.Icons;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Printing;
namespace Reporting.Designer.Blazor.Components;

public partial class TopBar
{
    private readonly string _menuId = $"main-menu-{Guid.NewGuid():N}";
    [Parameter] public EventCallback OnDocuments { get; set; }
    [Parameter] public EventCallback OnMore { get; set; }
    [Parameter] public bool Dirty { get; set; }
    [Parameter] public int DocumentCount { get; set; }
    [Parameter] public string? DocumentName { get; set; }
    [Parameter] public bool IsDarkTheme { get; set; }
    [Parameter] public EventCallback OnToggleTheme { get; set; }
    [Parameter] public EventCallback OnOpenPalette { get; set; }
    [Parameter] public EventCallback OnSave { get; set; }
    [Parameter] public EventCallback<InputFileChangeEventArgs> OnLoad { get; set; }
    [Parameter] public EventCallback<InputFileChangeEventArgs> OnLoadRdl { get; set; }
    [Parameter] public EventCallback<string> OnMenuCommand { get; set; }
    /// <summary>The Designer's command list (menus are rendered from it, grouped by <see cref="Reporting.Designer.Blazor.Services.DesignerCommand.Menu"/>).</summary>
    [Parameter] public IReadOnlyList<Reporting.Designer.Blazor.Services.DesignerCommand> Commands { get; set; } = [];

    /// <summary>An export is running: render exports and print are disabled until it ends, so a second request
    /// cannot start a competing preview whose result would be discarded.</summary>
    [Parameter] public bool IsBusy { get; set; }

    private IEnumerable<Reporting.Designer.Blazor.Services.DesignerCommand> CommandsOf(string menu)
        => Commands.Where(c => c.Menu == menu);

    // The RDL export serializes the definition and does not touch the preview, so it stays available.
    private static bool IsOutputCommand(Reporting.Designer.Blazor.Services.DesignerCommand command)
        => command.Id == "file.print"
           || (command.Id.StartsWith("file.export.", StringComparison.Ordinal) && command.Id != "file.export.rdl");

    private Task OnToggleThemeClicked() => OnToggleTheme.InvokeAsync();
    private Task OnOpenPaletteClicked() => OnOpenPalette.InvokeAsync();
    private Task OnSaveClicked() => OnSave.InvokeAsync();
    private Task OnLoadFile(InputFileChangeEventArgs e) => OnLoad.InvokeAsync(e);
    private Task OnLoadRdlFile(InputFileChangeEventArgs e) => OnLoadRdl.InvokeAsync(e);
    // A managed handler is required for the @onclick:stopPropagation modifier to take effect (the label's
    // real work — opening the file dialog — happens via its wrapped <InputFile>, natively).
    private void NoOp() { }
}
