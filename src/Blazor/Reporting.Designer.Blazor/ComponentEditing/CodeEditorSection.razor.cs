using System.Text;
using Microsoft.AspNetCore.Components;
using Reporting.Barcode;
using Reporting.Barcode.Gs1;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Rendering;

namespace Reporting.Designer.Blazor.ComponentEditing;

public partial class CodeEditorSection
{
    private int _dpi = 300;
    private int _index;
    private bool _busy;
    private string? _message;
    private string? _pdfError;
    private bool IsBinaryPdf417 => (_test?.Barcode ?? Draft) is
    { Symbology: Elements.BarcodeSymbology.Pdf417, InputMode: BarcodeInputMode.Base64 };
    private string? _path;
    private string? _box;
    private string? _failure;
    private BarcodeGeometry? _geometry;
    private BarcodePrintAnalysis? _analysis;
    private ExpressionTestResult? _test;
    private CancellationTokenSource? _pending;
    private BarcodeElement Draft => (BarcodeElement)Context.Model;
    private BarcodeElement? _previous;

    private IEnumerable<DataMatrixSize> Sizes => DataMatrixSize.All.Where(s =>
        Draft.MatrixShape == BarcodeMatrixShape.Auto ||
        (Draft.MatrixShape == BarcodeMatrixShape.Square) == (s.Shape == DataMatrixShape.Square));

    private static string Key(DataMatrixSize size) => $"{size.Columns}x{size.Rows}";
    private string SizeKey => Draft.MatrixColumns == 0 && Draft.MatrixRows == 0
        ? "auto" : $"{Draft.MatrixColumns}x{Draft.MatrixRows}";
    private bool ValidSize => SizeKey == "auto" || Sizes.Any(s => Key(s) == SizeKey);
    private bool BoundSize => Draft.PropertyExpressions.ContainsKey(nameof(Draft.MatrixColumns)) ||
        Draft.PropertyExpressions.ContainsKey(nameof(Draft.MatrixRows));

    protected override void OnParametersSet()
    {
        if (_previous == Draft) return;
        // Reuse the resolved value while changing static symbol settings. A binding change
        // always invalidates the result, as does editing the expression itself.
        bool keepValue = Draft.Gs1 is null && _previous?.Gs1 is null && !_busy && _test?.Barcode is not null && Draft.Expression == _previous?.Expression
            && Draft.PropertyExpressions.Count == 0 && _previous.PropertyExpressions.Count == 0;
        _previous = Draft;
        if (keepValue)
        {
            _test = _test! with { Barcode = Draft };
            Refresh();
        }
        else
        {
            Reset();
        }
    }

    private void UpdateContent(ChangeEventArgs args) => Context.Element.Expression = args.Value?.ToString() ?? "";

    private void PickSize(ChangeEventArgs args)
    {
        if (BoundSize) return;
        var size = Sizes.FirstOrDefault(s => Key(s) == args.Value?.ToString());
        Context.Element.MatrixColumns = size?.Columns ?? 0;
        Context.Element.MatrixRows = size?.Rows ?? 0;
    }

    private void Reset()
    {
        _pending?.Cancel();
        _pending = null;
        _busy = false;
        _index = 0;
        _test = null;
        _failure = null;
        Refresh();
    }

    public void Dispose() => _pending?.Cancel();

    private Task SelectRecord(ChangeEventArgs args) =>
        int.TryParse(args.Value?.ToString(), out var index) ? TestAsync(index) : Task.CompletedTask;

    private async Task TestAsync(int index)
    {
        if (_busy || Context.TestBarcode is not { } test) return;
        using var source = new CancellationTokenSource();
        _pending = source;
        _busy = true;
        _failure = null;
        StateHasChanged();
        try
        {
            var result = await test(index, source.Token);
            if (source.IsCancellationRequested) return;
            _index = index;
            _test = result;
            if (result.Barcode is null) _failure = "No visible record is available for this barcode.";
        }
        catch (Exception) when (source.IsCancellationRequested) { }
        catch (Exception)
        {
            _test = null;
            _failure = "Could not test this record. Check the data source and expressions.";
        }
        finally
        {
            if (_pending == source)
            {
                _pending = null;
                _busy = false;
                Refresh();
            }
        }
    }

    private void Refresh()
    {
        _pdfError = null;
        _path = null;
        _analysis = null;
        _geometry = null;
        _preflight = null;
        _uri = null;
        _gs1Code = null;
        _message = _failure;
        if (_failure is not null) return;
        var code = _test?.Barcode ?? Draft;
        if (Pdf417EditorValidation.Check(code, resolved: _test is not null) is { } error)
        {
            _pdfError = "BAR002";
            _message = error;
            return;
        }
        if (code.Gs1 is { } definition)
        {
            if (_test is null && (code.PropertyExpressions.Count > 0 || definition.Fields.Any(f => f.IsExpression)
                || definition.Fields.Count == 0 && !code.Expression.StartsWith('(')))
            {
                _message = "Test with report data to resolve expressions.";
                return;
            }
            _preflight = _test?.Gs1 ?? BarcodeInspector.InspectGs1(code);
            if (!_preflight.IsValid)
            {
                _message = _preflight.Issues[0].Message;
                return;
            }
        }
        var value = _preflight?.HumanReadable ?? _test?.Value ?? code.Expression;
        if (_test is null && _preflight is null)
        {
            if (code.PropertyExpressions.Count > 0 || value.Contains('{') ||
                value.Contains('(') || value.StartsWith("Fields.", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("Parameters.", StringComparison.OrdinalIgnoreCase))
            {
                _message = "Test with report data to resolve expressions.";
                return;
            }
            if (value.Length >= 2 && value[0] == '\'' && value[^1] == '\'') value = value[1..^1];
            _message = "Literal preview. Test to resolve the report value.";
        }
        if (value.Length > 4096)
        {
            _message = "The value is too long for the interactive preview.";
            return;
        }
        var result = _preflight is null ? BarcodeInspector.Encode(code, value) : BarcodeInspector.EncodeGs1(code, _preflight, Resolver);
        _uri = result.DigitalLinkUri;
        if (result.Geometry is not { } geometry)
        {
            if (code.Symbology == Elements.BarcodeSymbology.Pdf417) _pdfError = result.ErrorCode;
            if (_preflight is not null) _gs1Code = result.ErrorCode;
            _message = _preflight is not null ? result.ErrorMessage : result.ErrorCode switch
            {
                "BAR001" => "Enter a barcode value or expression.",
                "BAR003" => "The value exceeds capacity. Choose a larger symbol or automatic sizing.",
                "BAR004" => "Check the symbol dimensions and rotation.",
                _ when IsBinaryPdf417 => "Enter canonical Base64 with padding and no whitespace.",
                _ when code.Symbology == Elements.BarcodeSymbology.Pdf417 && code.Pdf417Compaction == BarcodeCompaction.Numeric =>
                    "Numeric compaction requires digits only.",
                _ when code.Symbology == Elements.BarcodeSymbology.Pdf417 =>
                    "Check PDF417 compaction and text encoding. Try automatic compaction and UTF-8.",
                _ when code.QuietZoneModules < 1 && code.Symbology == Elements.BarcodeSymbology.DataMatrix =>
                    "Allow at least one blank module on every side.",
                _ when code.Symbology == Elements.BarcodeSymbology.DataMatrix =>
                    "Check the matrix dimensions and text encoding.",
                _ => "Check the characters, length and check digit for this format."
            };
            return;
        }
        var bounds = code.Bounds;
        if (bounds.Width.Mils <= 0 || bounds.Height.Mils <= 0 || code.Angle is not (0 or 90 or 180 or 270))
        {
            _message = "Check the symbol dimensions and rotation.";
            return;
        }
        _geometry = geometry;
        var family = result.Family!.Value;
        _analysis = BarcodePrintAnalysis.Measure(geometry, family, bounds.Width.ToMm(), bounds.Height.ToMm(), _dpi, code.Angle);
        var layout = BarcodeInspector.CreateLayout(result, bounds, code.Angle,
            BarcodeInspector.HasCaption(code, result));
        if (_preflight is not null || family == BarcodeFamily.Stacked)
        {
            if (layout.SymbolBounds.Width.Mils <= 0 || layout.SymbolBounds.Height.Mils <= 0)
            {
                _message = "The modules are too small for the document resolution.";
                return;
            }
            _analysis = BarcodeInspector.Measure(result, layout, _dpi, code.Angle);
            if (_preflight is not null && Gs1Encoder.CheckPrint(_preflight, _analysis, code.Angle) is { } issue)
            {
                _gs1Code = issue.Code;
                _message = issue.Message;
                return;
            }
        }
        _box = $"{bounds.X.Mils} {bounds.Y.Mils} {bounds.Width.Mils} {bounds.Height.Mils}";
        var path = new StringBuilder();
        foreach (var rect in layout.Project(geometry.NormalizedBars()))
        {
            if (rect.Width.Mils <= 0 || rect.Height.Mils <= 0)
            {
                _message = "The modules are too small for the document resolution.";
                return;
            }
            path.Append($"M{rect.X.Mils} {rect.Y.Mils}h{rect.Width.Mils}v{rect.Height.Mils}H{rect.X.Mils}Z");
        }
        _path = path.ToString();
    }
}
