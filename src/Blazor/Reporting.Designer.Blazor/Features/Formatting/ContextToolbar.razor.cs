using Reporting.Designer.Blazor.Features.Formatting.Colors;
using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting;

public partial class ContextToolbar
{
    [Parameter, EditorRequired] public DesignerState State { get; set; } = default!;
    [Parameter] public IReadOnlyList<DesignerCommand> Commands { get; set; } = [];
    [Parameter] public EventCallback<string> Run { get; set; }
    [Parameter] public EventCallback<string?> EditExpression { get; set; }
    [Parameter] public EventCallback EditComponent { get; set; }
    [Inject] private IEnumerable<IDesignerToolbarProvider> Providers { get; set; } = [];
    private IReadOnlyList<ElementViewModel> Items => State.SelectedElements;
    private ElementViewModel First => Items[0];
    private bool Locked => Items.Any(SelectionCommands.IsProtected);
    private Style? _brush;
    private bool _warning;
    private bool _expanded;


    private bool IsDisabled(string id) =>
        Commands.FirstOrDefault(command => command.Id == id)?.DisabledReason?.Invoke() is not null;

    private IEnumerable<DesignerCommand> AdditionalCommands()
    {
        foreach (var id in Providers.SelectMany(provider => provider.GetCommands(State)).Distinct())
        {
            if (Commands.FirstOrDefault(command => command.Id == id) is { } command) yield return command;
        }
    }

    private string Common(Func<ElementViewModel, string?> get)
    {
        var first = get(First);
        return Items.All(item => get(item) == first) ? first ?? "" : "";
    }

    private string Pressed(Func<ElementViewModel, bool> get) =>
        Items.All(get) ? "true" : Items.Any(get) ? "mixed" : "false";

    private void Change(string path, Action<ElementViewModel> update)
    {
        _warning = !SelectionEdit.Apply(Items, State.History, "Format selection", update, path);
    }

    private static FontStyle StyleOf(ElementViewModel item) =>
        (item.IsBold ? FontStyle.Bold : 0) | (item.IsItalic ? FontStyle.Italic : 0) |
        (item.IsUnderline ? FontStyle.Underline : 0) | (item.IsStrikethrough ? FontStyle.Strikeout : 0);

    private FontStyle CommonStyle => Items.Select(StyleOf).Aggregate((a, b) => a & b);
    private FontStyle MixedStyle => Items.Select(StyleOf).Aggregate((a, b) => a | b) ^ CommonStyle;

    private void ToggleStyle(FontStyle flag)
    {
        var enabled = !CommonStyle.HasFlag(flag);
        Change("Style.Font.Style", item =>
        {
            switch (flag)
            {
                case FontStyle.Bold: item.IsBold = enabled; break;
                case FontStyle.Italic: item.IsItalic = enabled; break;
                case FontStyle.Underline: item.IsUnderline = enabled; break;
                case FontStyle.Strikeout: item.IsStrikethrough = enabled; break;
            }
        });
    }

    [CascadingParameter] private DesignerResources? Resources { get; set; }
    private TextContrast? Contrast => Items.Count == 1 &&
        State.Report.Bands.FirstOrDefault(b => b.Elements.Contains(First)) is { } band
            ? TextContrast.Evaluate(State.Report, band, First, Resources?.Palette) : null;

    private bool Shapes => Items.All(i => i.Kind is DesignerElementKind.Rectangle or DesignerElementKind.Ellipse);
    private string BackgroundPath => Shapes ? "FillColor" : "Style.BackgroundColor";
    private Color? Background(ElementViewModel item) => Shapes ? item.FillColor : item.BackgroundColor;
    private static readonly string[] FillPaths =
        ["Style.BackgroundColor", "Style.BackgroundGradientEndColor", "Style.BackgroundGradient", "Style.BackgroundGradientAngle"];
    private bool CanEditFill => !Shapes && Items.All(i => FillPaths.All(p => !SelectionEdit.IsBound(i, p)));

    private void ChangeBackground(Color? value)
    {
        if (value is null && CanEditFill)
        {
            _warning = !SelectionEdit.Apply(Items, State.History, "Clear fill", item =>
            {
                item.BackgroundColor = null;
                item.BackgroundGradientEndColor = null;
                item.BackgroundGradient = BackgroundGradientType.None;
                item.BackgroundGradientAngle = 0;
            }, FillPaths);
            return;
        }
        var shapes = Shapes;
        Change(BackgroundPath, item =>
        {
            if (shapes) item.FillColor = value;
            else item.BackgroundColor = value;
        });
    }

    private void ChangeFill((Color Start, Color End, BackgroundGradientType Direction, int Angle) fill)
    {
        _warning = !SelectionEdit.Apply(Items, State.History, "Change fill", item =>
        {
            item.BackgroundColor = fill.Start;
            item.BackgroundGradientEndColor = fill.Direction == BackgroundGradientType.None ? null : fill.End;
            item.BackgroundGradient = fill.Direction;
            item.BackgroundGradientAngle = fill.Angle;
        }, FillPaths);
    }

    private void AddMeasure(ChangeEventArgs args)
    {
        if (args.Value?.ToString() is not { Length: > 0 } field || !First.CanEditMatrixMeasures) return;
        Change("Cells", draft =>
        {
            var index = draft.MatrixMeasures.Count;
            draft.AddMatrixMeasure();
            draft.SetMatrixMeasure(index, field, $"Sum(Fields.{field})");
        });
    }

    private void ChangeAxis(ChangeEventArgs args, bool rows)
    {
        if (args.Value?.ToString() is not { Length: > 0 } text) return;
        var axis = string.Join("\n", text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (axis.Length == 0) return;
        if (rows) Change("RowGroups", draft => draft.TablixRowGroupsText = axis);
        else Change("ColumnGroups", draft => draft.TablixColumnGroupsText = axis);
    }

    private void PasteStyle(Style style)
    {
        Change("Style", item => item.LoadFrom(item.ToElement() with { Style = style }));
    }

    private int _expressionVersion;

    private async Task ChooseExpression(ChangeEventArgs args)
    {
        if (args.Value?.ToString() is not { Length: > 0 } path) return;
        _expressionVersion++;
        await EditExpression.InvokeAsync(path);
    }

    protected override void OnParametersSet()
    {
        if (_previous == State.SelectedElement) return;
        _previous = State.SelectedElement;
        _warning = false;
    }

    private ElementViewModel? _previous;
}
