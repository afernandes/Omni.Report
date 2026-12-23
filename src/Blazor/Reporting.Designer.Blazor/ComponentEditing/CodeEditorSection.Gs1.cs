using Microsoft.AspNetCore.Components;
using Reporting.Barcode.Gs1;
using Reporting.Elements;
using Reporting.Layout;

namespace Reporting.Designer.Blazor.ComponentEditing;

public partial class CodeEditorSection
{
    [Inject] private IServiceProvider Services { get; set; } = default!;
    private Gs1DigitalLink? Resolver => Services.GetService(typeof(Gs1DigitalLink)) as Gs1DigitalLink;
    private string? _uri;
    private readonly List<Gs1Definition?> _undo = [];
    private readonly List<Gs1Definition?> _redo = [];

    private void SetDefinition(Gs1Definition? next)
    {
        if (next == Draft.Gs1) return;
        if (_undo.Count == 64) _undo.RemoveAt(0);
        _undo.Add(Draft.Gs1);
        _redo.Clear();
        Context.Element.Gs1 = next;
    }

    private void RestoreDefinition(List<Gs1Definition?> source, List<Gs1Definition?> destination)
    {
        if (source.Count == 0) return;
        destination.Add(Draft.Gs1);
        Context.Element.Gs1 = source[^1];
        source.RemoveAt(source.Count - 1);
    }

    private void SplitFields()
    {
        if (Draft.Gs1 is not { Fields.Count: 0 } definition || _preflight is not { IsValid: true } data
            || !Draft.Expression.StartsWith('(') || Draft.PropertyExpressions.ContainsKey(nameof(Draft.Expression)))
        {
            return;
        }
        SetDefinition(definition with
        {
            Fields = new(data.Fields.Select(f => new Gs1Field(f.Ai, (string)f.Value!)))
        });
    }

    private void MoveField(Gs1Field field, int step)
    {
        if (Draft.Gs1 is not { } definition) return;
        var fields = definition.Fields.ToList();
        int from = fields.FindIndex(item => item.Id == field.Id);
        int to = from + step;
        if (from < 0 || to < 0 || to >= fields.Count) return;
        (fields[from], fields[to]) = (fields[to], fields[from]);
        SetDefinition(definition with { Fields = new(fields) });
    }

    private Gs1Data? _preflight;
    private string? _gs1Code;

    private void ChangeFormat(ChangeEventArgs args)
    {
        SetDefinition(Enum.TryParse<Gs1Format>(args.Value?.ToString(), out var format)
            ? (Draft.Gs1 ?? new Gs1Definition()) with { Format = format } : null);
    }

    private void ChangeProfile(ChangeEventArgs args)
    {
        if (Draft.Gs1 is { } definition && Enum.TryParse<BarcodeApplicationProfile>(args.Value?.ToString(), out var profile))
        {
            SetDefinition(definition with { Profile = profile });
        }
    }

    private bool CanAddField(Gs1Definition definition, Gs1Identifier identifier) =>
        !definition.Fields.Any(field => field.Ai == identifier.Ai)
        && BarcodeInspector.SupportsIdentifier(Draft.Symbology, definition, identifier.Ai);

    private void AddField(ChangeEventArgs args)
    {
        if (Draft.Gs1 is { } definition && args.Value is string ai && Gs1Catalog.Find(ai) is { } identifier
            && CanAddField(definition, identifier))
        {
            SetDefinition(definition with { Fields = new(definition.Fields.Append(new(ai, ""))) });
        }
    }

    private void EditField(Gs1Field field, Gs1Field? replacement)
    {
        if (Draft.Gs1 is not { } definition) return;
        var fields = definition.Fields.ToList();
        int index = fields.FindIndex(f => f.Id == field.Id);
        if (index < 0) return;
        if (replacement is null) fields.RemoveAt(index);
        else fields[index] = replacement;
        SetDefinition(definition with { Fields = new(fields) });
    }

}
