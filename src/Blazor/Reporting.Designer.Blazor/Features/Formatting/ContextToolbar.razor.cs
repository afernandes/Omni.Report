using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Commands;
using Reporting.Designer.Blazor.Services;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;
using System.Globalization;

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

    private readonly string _fonts = $"fonts-{Guid.NewGuid():N}";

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

    private void FontSize(ChangeEventArgs args)
    {
        if (double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var size)
            && size is >= 1 and <= 999)
        {
            Change("Style.Font.Size", item => item.FontSize = size);
        }
    }

    [CascadingParameter] private DesignerResources? Resources { get; set; }
    private readonly string _colors = $"colors-{Guid.NewGuid():N}";

    private async Task SetColor(ChangeEventArgs args, bool background)
    {
        var hex = args.Value?.ToString();
        if (background)
            Change("Style.BackgroundColor", item => item.BackgroundColor = ColorHexUtil.WithRgb(item.BackgroundColor ?? Color.White, hex));
        else
            Change("Style.ForeColor", item => item.ForeColor = ColorHexUtil.WithRgb(item.ForeColor, hex));
        if (!_warning && Resources is not null) await Resources.RememberAsync(ColorHexUtil.WithRgb(Color.Black, hex));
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
