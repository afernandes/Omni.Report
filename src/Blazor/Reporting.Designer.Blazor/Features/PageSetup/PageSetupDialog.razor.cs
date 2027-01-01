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
namespace Reporting.Designer.Blazor.Components;

public partial class PageSetupDialog
{
    [Parameter] public DesignerState? State { get; set; }
    private WatermarkDraft? _draft;
    private WatermarkWorkspace? _workspace;
    private string? _policyError;

    [Parameter] public bool Visible { get; set; }
    [Parameter] public PageSetup InitialPageSetup { get; set; } = PageSetup.A4Portrait;
    [Parameter] public EventCallback<PageSetup> OnApplied { get; set; }
    [Parameter] public EventCallback OnClosed { get; set; }

    [Parameter] public Unit PageFooterHeight { get; set; }

    private static readonly Orientation[] Orientations = [Orientation.Portrait, Orientation.Landscape];
    private static readonly PaperSize[] Presets = new[]
    {
        PaperSize.A4, PaperSize.A5, PaperSize.Letter, PaperSize.Legal,
        PaperSize.Thermal58, PaperSize.Thermal80,
    };

    private readonly string _id = $"page-setup-{Guid.NewGuid():N}";
    private string _paperName = "A4";
    private double _widthMm = 210;
    private double _heightMm = 297;
    private Orientation _orientation = Orientation.Portrait;
    private double _marginTop, _marginRight, _marginBottom, _marginLeft;
    private int? _columns = 1;
    private double _columnSpacing;
    private bool _useLabels;
    private double _labelHeight, _rowSpacing;
    [Parameter] public Unit DetailHeight { get; set; }
    [Parameter] public Unit PageHeaderHeight { get; set; }
    private PageWatermark? _watermark;
    private PageForm? _form;
    private bool _editForm;
    private bool _editWatermark;

    private void SelectTab(bool watermark, bool form)
    {
        if (_editWatermark && _workspace?.HasNameError == true) return;
        _editWatermark = watermark;
        _editForm = form;
    }

    private string? FormError
    {
        get
        {
            if (_form is null || PaperError is not null) return null;
            if (IsRoll) return T("Remove the form or choose fixed paper.");
            var setup = BuildPageSetup();
            try
            {
                _form.Validate(setup);
                if (_form.Expressions is not null && _draft is not null)
                    _ = new Reporting.Expressions.WatermarkResolver(_draft.Report with { PageSetup = setup, Watermarks = null });
            }
            catch (InvalidDataException)
            {
                return T("The form must fit inside the sheet with positive dimensions.");
            }
            catch (Exception error) when (WatermarkDraft.IsInvalid(error))
            {
                return T("Check syntax. Use declared parameters, Page.Number or Page.Total.");
            }
            return null;
        }
    }
    private bool _wasVisible;
    private bool _imageLoading;

    protected override void OnParametersSet()
    {
        if (!Visible)
        {
            _wasVisible = false;
            return;
        }
        if (_wasVisible) return;
        _wasVisible = true;
        _imageLoading = false;
        _editWatermark = false;
        var ps = InitialPageSetup;
        _editForm = false;
        _form = ps.Form;
        _watermark = ps.Watermark;
        _policyError = null;
        _workspace = null;
        _draft = State is null ? null : new WatermarkDraft(State.ActiveTab.BuildDefinition());
        _useLabels = ps.Labels is not null;
        _labelHeight = ps.Labels?.Height.ToMm() ?? (DetailHeight > Unit.Zero ? DetailHeight.ToMm() : 42);
        _rowSpacing = ps.Labels?.RowSpacing.ToMm() ?? 0;
        var preset = Array.Find(Presets, p =>
            p == ps.Paper);
        _paperName = preset?.Name ?? "Custom";
        _widthMm = ps.Paper.Width.ToMm();
        _heightMm = ps.Paper.Height.ToMm();
        _orientation = ps.Orientation;
        _marginTop = ps.Margins.Top.ToMm();
        _marginRight = ps.Margins.Right.ToMm();
        _marginBottom = ps.Margins.Bottom.ToMm();
        _marginLeft = ps.Margins.Left.ToMm();
        _columns = ps.Columns;
        _columnSpacing = ps.ColumnSpacing.ToMm();
    }

    private void OnPaperChanged(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return;
        }
        _paperName = name;
        var preset = Array.Find(Presets, p => p.Name == name);
        if (preset is not null)
        {
            _widthMm = preset.Width.ToMm();
            _heightMm = preset.Height.ToMm();
        }
    }

    private static string FormatSize(PaperSize p)
    {
        var w = p.Width.ToMm().ToString("F0", CultureInfo.InvariantCulture);
        if (p.Height == Reporting.Geometry.Unit.Zero)
        {
            return $"{w} × cont. mm";
        }
        var h = p.Height.ToMm().ToString("F0", CultureInfo.InvariantCulture);
        return $"{w} × {h} mm";
    }

    private static string FormatMillimeters(double value)
    {
        if (!double.IsFinite(value))
        {
            return string.Empty;
        }
        // Show the nominal millimeters when they round-trip to the same stored mil (e.g. 20 instead of 19.99).
        double nominal = Math.Round(value, 1);
        double displayed = Unit.FromMm(nominal) == Unit.FromMm(value) ? nominal : value;
        return displayed.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static double ParseMillimeters(ChangeEventArgs args)
        => double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value : double.NaN;

    // Keep the authoring limits while allowing an imported stock size or column count to round-trip.
    private double MinimumPaperWidth => Math.Min(20, InitialPageSetup.Paper.Width.ToMm());
    private double MaximumPaperWidth => Math.Max(2000, InitialPageSetup.Paper.Width.ToMm());
    private double MaximumPaperHeight => Math.Max(2000, InitialPageSetup.Paper.Height.ToMm());
    private int MaximumColumns => Math.Max(6, InitialPageSetup.Columns);

    private bool IsRoll => _heightMm == 0;
    private Orientation EffectiveOrientation => IsRoll ? Orientation.Portrait : _orientation;
    private int? EffectiveColumns => IsRoll ? 1 : _columns;
    private static bool IsValidLength(double mm)
        => double.IsFinite(mm) && mm >= 0 && mm <= new Unit(int.MaxValue).ToMm();

    private string? PaperError
    {
        get
        {
            if (!IsValidLength(_widthMm) || !IsValidLength(_heightMm) || Unit.FromMm(_widthMm) == Unit.Zero
                || (!IsRoll && Unit.FromMm(_heightMm) == Unit.Zero)
                || _widthMm < MinimumPaperWidth || _widthMm > MaximumPaperWidth || _heightMm > MaximumPaperHeight)
            {
                return T("Enter a valid paper width and height.");
            }
            if (!IsValidLength(_marginTop) || !IsValidLength(_marginBottom)
                || !IsValidLength(_marginLeft) || !IsValidLength(_marginRight))
            {
                return T("Enter a non-negative value for each margin.");
            }

            double width = EffectiveOrientation == Orientation.Portrait ? _widthMm : _heightMm;
            double height = EffectiveOrientation == Orientation.Portrait ? _heightMm : _widthMm;
            long usableWidth = (long)Unit.FromMm(width).Mils - Unit.FromMm(_marginLeft).Mils - Unit.FromMm(_marginRight).Mils;
            long usableHeight = (long)Unit.FromMm(height).Mils - Unit.FromMm(_marginTop).Mils
                - Unit.FromMm(_marginBottom).Mils - PageFooterHeight.Mils;
            if (usableWidth <= 0 || (!IsRoll && usableHeight <= 0))
            {
                return T("Leave room for content inside the margins and above the page footer.");
            }
            if (EffectiveColumns is not int count || count < 1 || count > MaximumColumns)
            {
                return T("Choose between 1 and {0} columns.", MaximumColumns);
            }
            if (count > 1 && (!IsValidLength(_columnSpacing) ||
                (usableWidth - (long)Unit.FromMm(_columnSpacing).Mils * (count - 1)) / count <= 0))
            {
                return T("Choose a column count and gap that fit inside the margins.");
            }
            if (_useLabels && (!IsValidLength(_labelHeight) || Unit.FromMm(_labelHeight) <= Unit.Zero
                || !IsValidLength(_rowSpacing)
                || (long)Unit.FromMm(_labelHeight).Mils + Unit.FromMm(_rowSpacing).Mils > int.MaxValue
                || (!IsRoll && Unit.FromMm(_labelHeight).Mils > usableHeight - PageHeaderHeight.Mils)))
            {
                return T("Choose a positive label height that fits on the page and a non-negative row gap.");
            }
            return null;
        }
    }

    private PageSetup BuildPageSetup()
    {
        string name = _paperName == "Custom" && !Presets.Contains(InitialPageSetup.Paper)
            ? InitialPageSetup.Paper.Name : _paperName;
        var paper = new PaperSize(name, Unit.FromMm(_widthMm), Unit.FromMm(_heightMm));
        var margins = new Reporting.Geometry.Thickness(
            Reporting.Geometry.Unit.FromMm(_marginLeft),
            Reporting.Geometry.Unit.FromMm(_marginTop),
            Reporting.Geometry.Unit.FromMm(_marginRight),
            Reporting.Geometry.Unit.FromMm(_marginBottom));
        return new PageSetup(paper, EffectiveOrientation, margins, EffectiveColumns!.Value,
            Unit.FromMm(IsValidLength(_columnSpacing) ? _columnSpacing : 0))
        {
            Form = _form,
            Watermark = _watermark,
            Labels = _useLabels ? new LabelLayout(Unit.FromMm(_labelHeight), Unit.FromMm(_rowSpacing)) : null
        };
    }

    private async Task OnApply()
    {
        if (_imageLoading || PaperError is not null || FormError is not null) return;
        if (_editWatermark && _workspace?.HasNameError == true) return;
        var setup = BuildPageSetup();
        if (State is null || _draft is null)
        {
            await OnApplied.InvokeAsync(setup);
            return;
        }
        WatermarkPolicy? policy;
        try
        {
            policy = _draft.Build();
            _ = new Reporting.Expressions.WatermarkResolver(_draft.Report with { PageSetup = setup, Watermarks = policy });
        }
        catch (Exception error) when (WatermarkDraft.IsInvalid(error))
        {
            _editForm = false;
            _editWatermark = true;
            _policyError = T("Check watermark names, page ranges and expressions.");
            return;
        }
        if (State.Report.PageSetup != setup || State.Report.Watermarks != policy)
            State.History.Push(new PageSetupCommand(State.Report, setup, policy));
        await OnClosed.InvokeAsync();
    }

    private Task OnCancel() => OnClosed.InvokeAsync();
}
