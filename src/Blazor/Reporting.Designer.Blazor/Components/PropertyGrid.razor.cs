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
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Designer.Blazor.PropertyEditing.Sections;
namespace Reporting.Designer.Blazor.Components;

public partial class PropertyGrid
{
    protected override ElementViewModel? EditedElement => Element;
    [Parameter] public ReportDefinitionViewModel? Report { get; set; }
    [Parameter] public ElementViewModel? Element { get; set; }
    [Parameter] public string BandLabel { get; set; } = "Detail";
    [Parameter] public string? MasterDataSet { get; set; }
    [Parameter] public IEnumerable<DesignerRelation>? Relations { get; set; }

    /// <summary>Report-level named-style names for the BasedOn picker (empty = no picker shown).</summary>
    [Parameter] public IReadOnlyList<string>? NamedStyleNames { get; set; }
    /// <summary>Raised when the user saves the selected element's style as a named style; the arg is the chosen name.</summary>
    [Parameter] public EventCallback<string> OnCreateNamedStyle { get; set; }
    /// <summary>Raised to rename a named style (Old → New) — the host re-points every reference.</summary>
    [Parameter] public EventCallback<(string OldName, string NewName)> OnRenameNamedStyle { get; set; }
    /// <summary>Raised to delete a named style by name — the host clears every reference.</summary>
    [Parameter] public EventCallback<string> OnDeleteNamedStyle { get; set; }

    private string? _renamingStyle;   // the named style currently being renamed inline (null = none)
    private string _renameBuffer = string.Empty;

    private void StartRename(string name)
    {
        _renamingStyle = name;
        _renameBuffer = name;
    }

    private async Task CommitRename()
    {
        var from = _renamingStyle;
        var to = _renameBuffer?.Trim();
        _renamingStyle = null;
        if (!string.IsNullOrEmpty(from) && !string.IsNullOrWhiteSpace(to) && !string.Equals(from, to, StringComparison.Ordinal))
        {
            await OnRenameNamedStyle.InvokeAsync((from!, to!));
        }
    }

    // Derives a name (the element's Name if free, else "Estilo N") and asks the host to capture the current style.
    private async Task CreateNamedStyle()
    {
        if (Element is null)
        {
            return;
        }
        var existing = new HashSet<string>(NamedStyleNames ?? Array.Empty<string>(), StringComparer.Ordinal);
        var name = !string.IsNullOrWhiteSpace(Element.Name) && !existing.Contains(Element.Name!)
            ? Element.Name!
            : NextStyleName(existing);
        await OnCreateNamedStyle.InvokeAsync(name);
    }

    private static string NextStyleName(HashSet<string> existing)
    {
        for (var i = 1; ; i++)
        {
            var n = $"Style {i}";
            if (!existing.Contains(n))
            {
                return n;
            }
        }
    }
    /// <summary>Asks the host to open the rich expression editor. A null argument edits the element's
    /// primary Text/Expression (legacy "Data" fx); a non-null property path edits that property's
    /// expression binding (the metadata grid's per-property "fx").</summary>
    /// <summary>Opens the expression editor for the selected matrix measure.</summary>
    [Parameter] public EventCallback<int> OnEditMeasure { get; set; }
    [Parameter] public EventCallback<string?> OnOpenExpressionEditor { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Parameter] public IReadOnlyList<DesignerDataSource> DataSources { get; set; } = [];
    [Parameter] public string? FieldDataSet { get; set; }
    private PropertyEditorRegistry _registry = default!;

    protected override void OnInitialized() =>
        _registry = Services.GetService<IOptions<PropertyEditorRegistry>>()?.Value ?? PropertyEditorRegistry.Default;

    private PropertyOptionContext CreateOptions(ReportElement model)
    {
        var source = FieldDataSet ?? MasterDataSet;
        if (model is TablixElement table)
        {
            var master = Report?.FindBand(DesignerBandKind.Detail)?.DataSetName ?? MasterDataSet;
            var child = string.IsNullOrWhiteSpace(table.MasterRelation) ? null : Relations?.FirstOrDefault(relation =>
                string.Equals(relation.ParentSource, master, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(relation.Name, table.MasterRelation, StringComparison.OrdinalIgnoreCase))?.ChildSource;
            source = table.DataSetName ?? child ?? master ?? DataSources.FirstOrDefault()?.Name;
        }
        return new PropertyOptionContext(model, DataSources, source);
    }

    private Dictionary<string, object> SectionParameters(ElementViewModel element, ReportElement model, PropertyOptionContext options) =>
        new() { [nameof(PropertySectionComponent.Context)] = new PropertySectionContext(element, model, options,
            MasterDataSet, Relations ?? [], OnOpenExpressionEditor, OnEditMeasure) };

    private ElementViewModel? _subscribed;

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_subscribed, Element))
        {
            if (_subscribed is not null)
            {
                _subscribed.Changed -= StateHasChanged;
            }
            _subscribed = Element;
            if (_subscribed is not null)
            {
                _subscribed.Changed += StateHasChanged;
            }
        }
    }

    public void Dispose()
    {
        if (_subscribed is not null)
        {
            _subscribed.Changed -= StateHasChanged;
        }
    }

    private void SetDimension(string property, string? raw)
    {
        if (Element is not null && ParseMm(raw) is { } value)
        {
            BandDesignArea.EditProperty(Report, Element, property, value);
        }
    }

    private static string ToMm(Unit u) => u.ToMm().ToString("F1", CultureInfo.InvariantCulture);

    private static string ColorHex(Color c)
    {
        var h = c.ToHex();
        return h.Length == 9 ? "#" + h[3..] : h; // strip alpha for HTML color picker
    }

    // Single per-element source (the [ToolboxElement] annotation via ToolboxCatalog) drives the header icon.
    private static string KindIcon(ElementViewModel e) => ToolboxCatalog.For(e.Kind).Icon;

    private static Unit? ParseMm(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }
        return double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var mm)
                    ? Unit.FromMm(mm) : null;
    }

    // ─── Conditional formats ───────────────────────────────────────────────────
    private void AddConditionalFormat()
    {
        Element?.ConditionalFormats.Add(new ConditionalFormatRule());
    }

    private static Color? TryColor(string? hex)
    {
        if (string.IsNullOrEmpty(hex))
        {
            return null;
        }
        try { return Color.FromHex(hex); } catch { return null; }
    }

    // ─── RDL interactions (Bookmark / DocumentMap / Action) ────────────────────

    /// <summary>Returns the empty string as null so the PropertyGrid round-trips
    /// "cleared" inputs back to a clean null on the VM — matching how the serializer
    /// treats empty + null identically.</summary>
    private static string? AsNullable(string? v) => string.IsNullOrWhiteSpace(v) ? null : v;

    /// <summary>How many interaction fields are set — used as the section badge count.</summary>
    private static int InteractionCount(ElementViewModel e)
    {
        int n = 0;
        if (!string.IsNullOrWhiteSpace(e.Bookmark))
        {
            n++;
        }
        if (!string.IsNullOrWhiteSpace(e.DocumentMapLabel))
        {
            n++;
        }
        if (e.HasAction)
        {
            n++;
        }
        return n;
    }

    private void AddDrillthroughParameter()
    {
        Element?.DrillthroughParameters.Add(new DrillthroughParameterRule { Name = "Param", Value = "" });
    }
}
