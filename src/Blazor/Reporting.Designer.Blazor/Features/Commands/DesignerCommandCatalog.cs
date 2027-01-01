using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Services;

/// <summary>The Designer's command list. Every id here is routed by <c>ReportDesigner.OnMenuCommand</c> (a test runs
/// all of them), and every shortcut listed is one the keyboard handler implements.</summary>
internal static class DesignerCommandCatalog
{
    /// <summary>Top-level menus, left to right.</summary>
    internal static readonly string[] Menus = ["File", "Edit", "View", "Insert", "Arrange", "Report", "Help"];

    /// <summary>Keys handled on the canvas that are not commands of their own, listed in the shortcuts dialog.</summary>
    internal static readonly (string Keys, string Description)[] CanvasKeys =
    [
        ("Arrow keys", "Move selection by 1 mm"),
        ("Shift+Arrow keys", "Move selection by 10 mm"),
        ("Esc", "Exit preview or close dialog"),
        ("Ctrl+O", "Open a report file"),
        ("Ctrl+K", "Command palette"),
    ];

    internal static bool IsOutputCommand(string id) =>
        id == "file.print" || (id.StartsWith("file.export.", StringComparison.Ordinal) && id != "file.export.rdl");

    internal static string InsertId(DesignerElementKind kind) => "insert." + kind.ToString().ToLowerInvariant();

    /// <summary>Builds the list for this host: the fixed commands plus one export per registered exporter.</summary>
    internal static IReadOnlyList<DesignerCommand> Build(IReadOnlyList<ExporterDescriptor> exporters, Func<string, string>? translate = null, bool hasStorage = false, bool hasRdl = false)
    {
        translate ??= static key => key;
        var commands = new List<DesignerCommand>
        {
            new("file.new", translate("New"), "File", "plus"),
            new("file.open", translate("Open report…"), "File", "folder-open", "Ctrl+O"),
            new("file.save", translate("Save"), "File", "save", "Ctrl+S"),
            new("file.copy", translate("Download report package"), "File", "save"),
            new("file.repjson", translate("Download report JSON"), "File", "save"),
            new("file.saveas", translate("Save as…"), "File", "save", "Ctrl+Shift+S"),
        };
        if (hasStorage) commands.Insert(2, new("file.library", translate("Open from library"), "File", "folder-open"));
        for (int i = 0; i < exporters.Count; i++)
        {
            // The definition serializer owns this id even if the host also registers a render exporter.
            if (exporters[i].Format == "rdl") continue;
            commands.Add(new("file.export." + exporters[i].Format, string.Format(System.Globalization.CultureInfo.CurrentCulture, translate("Export {0}"), exporters[i].Label), "File",
                exporters[i].IconName, StartsGroup: i == 0));
        }
        if (hasRdl) commands.Add(new("file.export.rdl", translate("Export RDL (.rdl)"), "File", "file-code", StartsGroup: true));
        commands.Add(new("file.print", translate("Print"), "File", "printer", "Ctrl+P", StartsGroup: true));

        commands.AddRange(
        [
            new("edit.undo", translate("Undo"), "Edit", "undo-2", "Ctrl+Z"),
            new("edit.redo", translate("Redo"), "Edit", "redo-2", "Ctrl+Y"),
            new("edit.cut", translate("Cut"), "Edit", "scissors", "Ctrl+X", StartsGroup: true),
            new("edit.copy", translate("Copy"), "Edit", "copy", "Ctrl+C"),
            new("edit.paste", translate("Paste"), "Edit", "clipboard-paste", "Ctrl+V"),
            new("edit.duplicate", translate("Duplicate"), "Edit", "copy", "Ctrl+D"),
            new("edit.delete", translate("Delete"), "Edit", "trash-2", "Del"),
            new("edit.component", translate("Edit component"), "Edit", "pencil", "F2"),
            new("edit.expression", translate("Open the expression editor"), "Edit", "function-square", "F8"),
            new("edit.lock", translate("Toggle lock"), "Edit", "lock"),
            new("edit.visibility", translate("Toggle visibility"), "Edit", "eye"),
            new("edit.selectall", translate("Select all in band"), "Edit", "box-select", "Ctrl+A", StartsGroup: true),

            new("view.form", translate("Toggle form guide"), "View", "image"),
            new("view.grid", translate("Toggle grid"), "View", "grid-3x3"),
            new("view.snap", translate("Toggle snapping"), "View", "magnet"),
            new("view.rulers", translate("Toggle ruler"), "View", "ruler"),
            new("view.theme", translate("Toggle theme"), "View", "moon", "Ctrl+Shift+L"),
            new("view.zoomin", translate("Zoom in"), "View", "plus", StartsGroup: true),
            new("view.zoomout", translate("Zoom out"), "View", "minus"),
            new("view.zoom100", translate("Zoom 100%"), "View", "search"),
            new("view.fitwidth", translate("Fit width"), "View", "move-horizontal"),
            new("view.fitpage", translate("Fit page"), "View", "square"),
            new("view.fitselection", translate("Zoom to selection"), "View", "search"),
            new("view.maximize", translate("Maximize canvas"), "View", "layout-list", StartsGroup: true),
            new("view.fullscreen", translate("Full screen"), "View", "square"),
            new("view.problems", translate("Problems"), "View", "alert-triangle"),
            new("view.workspace", translate("Workspace preferences"), "View", "settings"),
            new("view.reset", translate("Restore defaults"), "View", "undo-2"),
        ]);

        bool firstGroup = true;
        foreach (var group in ToolboxCatalog.Groups)
        {
            for (int i = 0; i < group.Items.Count; i++)
            {
                var item = group.Items[i];
                commands.Add(new(InsertId(item.Kind), translate(item.Label), "Insert", item.Icon,
                    StartsGroup: i == 0 && !firstGroup));
            }
            firstGroup = false;
        }

        commands.AddRange(
        [
            new("arrange.group", translate("Group components"), "Arrange", "layers", "Ctrl+G"),
            new("arrange.ungroup", translate("Ungroup"), "Arrange", "layers", "Ctrl+Shift+G"),
            new("arrange.enter", translate("Edit group"), "Arrange", "chevron-right"),
            new("arrange.align.left", translate("Align left"), "Arrange", "align-start-vertical"),
            new("arrange.align.centerh", translate("Center horizontally"), "Arrange", "align-center-vertical"),
            new("arrange.align.right", translate("Align right"), "Arrange", "align-end-vertical"),
            new("arrange.align.top", translate("Align top"), "Arrange", "align-start-horizontal", StartsGroup: true),
            new("arrange.align.middlev", translate("Center vertically"), "Arrange", "align-center-horizontal"),
            new("arrange.align.bottom", translate("Align bottom"), "Arrange", "align-end-horizontal"),
            new("arrange.distribute.h", translate("Distribute horizontally"), "Arrange", "columns-3", StartsGroup: true),
            new("arrange.distribute.v", translate("Distribute vertically"), "Arrange", "rows-3"),
            new("arrange.size.width", translate("Match width"), "Arrange", "move-horizontal", StartsGroup: true),
            new("arrange.size.height", translate("Match height"), "Arrange", "move-vertical"),
            new("arrange.size.both", translate("Match size"), "Arrange", "square"),
            new("arrange.band.horizontal", translate("Center in band (horizontal)"), "Arrange", "align-center-vertical"),
            new("arrange.band.vertical", translate("Center in band (vertical)"), "Arrange", "align-center-horizontal"),
            new("arrange.order.front", translate("Bring to front"), "Arrange", "chevrons-up", StartsGroup: true),
            new("arrange.order.forward", translate("Bring forward"), "Arrange", "chevron-up"),
            new("arrange.order.backward", translate("Send backward"), "Arrange", "chevron-down"),
            new("arrange.order.back", translate("Send to back"), "Arrange", "chevrons-down"),

            new("report.parameters", translate("Parameters"), "Report", "settings"),
            new("report.themes", translate("Report themes…"), "Report", "palette"),
            new("report.styles", translate("Style manager…"), "Report", "layers"),
            new("report.colors", translate("Replace colors…"), "Report", "replace"),
            new("report.globalization", translate("Globalization…"), "Report", "languages"),
            new("report.pagesetup", translate("Page setup…"), "Report", "file-cog"),
            new("view.preview", translate("Preview"), "Report", "play", "F5"),
            new("report.code", translate("Report code"), "Report", "file-code"),
            new("report.validate", translate("Validate expressions"), "Report", "check-circle-2"),

            new("help.shortcuts", translate("Keyboard shortcuts"), "Help", "keyboard", "Ctrl+/"),
            new("help.about", translate("About OmniReport…"), "Help", "info"),
        ]);
        return commands;
    }
}
