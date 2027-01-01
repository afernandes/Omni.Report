using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Geometry;
using Reporting.Paper;
using SkiaSharp;

namespace Reporting.Designer.Blazor.Components;

public partial class PageFormEditor : IDisposable
{
    [Parameter, EditorRequired] public PageSetup Setup { get; set; } = null!;
    [Parameter] public DesignerState? State { get; set; }
    [Parameter] public WatermarkDraft? Draft { get; set; }
    [Parameter] public EventCallback<PageForm?> Changed { get; set; }
    [Parameter] public EventCallback<bool> BusyChanged { get; set; }

    private static readonly PageFormDestination[] Targets =
        [PageFormDestination.Preview, PageFormDestination.Export, PageFormDestination.Print];
    private static readonly string[] Dimensions = ["X", "Y", "Width", "Height"];
    private PageFormDestination _target = PageFormDestination.Preview;
    private bool _custom;
    private bool _busy;
    private bool _disposed;
    private string? _error;
    private PageForm? Form => Setup.Form;
    private string Preset => !_custom && Form!.Destinations is PageFormDestination.DesignOnly
        or PageFormDestination.All or PageFormDestination.Digital ? Form!.Destinations.ToString() : "Custom";
    private string SheetStyle => FormattableString.Invariant($"aspect-ratio:{Setup.PageWidth.Mils}/{Setup.PageHeight.Mils};width:min(100%,{146d * Setup.PageWidth.Mils / Setup.PageHeight.Mils}px)");
    private bool CanPreview
    {
        get
        {
            try { Form!.Validate(Setup); return true; }
            catch (InvalidDataException) { return false; }
        }
    }

    private Task Change(PageForm value) => Changed.InvokeAsync(value);

    private async Task Upload(InputFileChangeEventArgs args)
    {
        _error = null;
        _busy = true;
        await BusyChanged.InvokeAsync(true);
        try
        {
            await using var input = args.File.OpenReadStream(4 * 1024 * 1024);
            using var buffer = new MemoryStream();
            await input.CopyToAsync(buffer);
            var image = (Form ?? new PageForm(default)) with { Data = buffer.ToArray() };
            (image with { Area = PageFormArea.Page }).Validate(Setup);
            using var data = SKData.CreateCopy(image.Data.ToArray());
            using var codec = SKCodec.Create(data);
            if (codec?.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg))
                throw new InvalidDataException();
            if (!_disposed) await Change(image);
        }
        catch (InvalidDataException) { _error = "Choose a valid PNG or JPEG image."; }
        catch (IOException) { _error = "Could not read the image. Choose a file up to 4 MB."; }
        finally
        {
            _busy = false;
            if (!_disposed) await BusyChanged.InvokeAsync(false);
        }
    }

    private Task Remove()
    {
        _custom = false;
        _error = null;
        return Changed.InvokeAsync(null);
    }

    private Task SetPreset(ChangeEventArgs args)
    {
        _custom = args.Value?.ToString() == "Custom";
        return _custom ? Task.CompletedTask :
            Change(Form! with { Destinations = Enum.Parse<PageFormDestination>(args.Value!.ToString()!) });
    }

    private Task SetArea(ChangeEventArgs args)
    {
        var area = Enum.Parse<PageFormArea>(args.Value!.ToString()!);
        var form = Form! with { Area = area };
        if (area == PageFormArea.Manual && form.Width == Unit.Zero && form.Height == Unit.Zero)
        {
            form = form with { Width = Setup.PageWidth, Height = Setup.PageHeight };
        }
        return Change(form);
    }

    private string Millimeters(string field)
    {
        var length = field switch
        {
            "X" => Form!.X,
            "Y" => Form!.Y,
            "Width" => Form!.Width,
            _ => Form!.Height
        };
        if (length.Mils < 0) return string.Empty;
        var mm = length.ToMm();
        var rounded = Math.Round(mm, 1);
        return (Unit.FromMm(rounded) == length ? rounded : mm).ToString("0.##", CultureInfo.InvariantCulture);
    }

    private Task SetLength(string field, string? raw)
    {
        var value = double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var mm) && mm is >= 0 and <= 50000
            ? Unit.FromMm(mm) : new Unit(-1);
        return Change(field switch
        {
            "X" => Form! with { X = value },
            "Y" => Form! with { Y = value },
            "Width" => Form! with { Width = value },
            _ => Form! with { Height = value }
        });
    }

    private string[] FormulaFields => Form!.Area == PageFormArea.Manual
        ? ["Visible", "Preserve aspect ratio", .. Dimensions] : ["Visible", "Preserve aspect ratio"];

    private string? Formula(string field) => field switch
    {
        "Visible" => Form!.Expressions?.Visible,
        "X" => Form!.Expressions?.X,
        "Y" => Form!.Expressions?.Y,
        "Width" => Form!.Expressions?.Width,
        "Height" => Form!.Expressions?.Height,
        _ => Form!.Expressions?.PreserveAspectRatio
    };

    private Task SetFormula(string field, string? value)
    {
        var bindings = Form!.Expressions ?? new PageFormExpressions();
        var next = field switch
        {
            "Visible" => bindings with { Visible = value },
            "X" => bindings with { X = value },
            "Y" => bindings with { Y = value },
            "Width" => bindings with { Width = value },
            "Height" => bindings with { Height = value },
            _ => bindings with { PreserveAspectRatio = value }
        };
        return Change(Form with { Expressions = next == new PageFormExpressions() ? null : next });
    }

    public void Dispose() => _disposed = true;
}
