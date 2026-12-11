using Reporting.Bands;
using Reporting.Common;
using Reporting.Styling;

namespace Reporting.CodeFirst;

/// <summary>Edits the band itself, independently of which element is currently selected.</summary>
public sealed class BandAppearanceBuilder
{
    private readonly BandContent _owner;

    internal BandAppearanceBuilder(BandContent owner) => _owner = owner;

    internal bool IsVisible { get; private set; } = true;
    internal Color? Fill { get; private set; }
    internal EquatableDictionary<string, string> Expressions { get; private set; }

    /// <summary>Sets literal band visibility and clears its binding.</summary>
    public BandContent Visible(bool value)
    {
        IsVisible = value;
        Expressions = Expressions.Remove(nameof(IBand.Visible));
        return _owner;
    }

    /// <summary>Binds the visibility of this band occurrence.</summary>
    public BandContent Visible(string expression) => Bind(nameof(IBand.Visible), expression);

    /// <summary>Sets a solid band background or clears the local fill.</summary>
    public BandContent BackgroundColor(Color? value)
    {
        Fill = value;
        Expressions = Expressions.Remove(nameof(DetailBand.BackgroundColor));
        return _owner;
    }

    /// <summary>Binds the color drawn behind this band occurrence.</summary>
    public BandContent BackgroundColor(string expression) => Bind(nameof(DetailBand.BackgroundColor), expression);

    internal BandContent BindHeight(string expression) => Bind(nameof(DetailBand.Height), expression);

    internal void ClearHeightExpression() => Expressions = Expressions.Remove(nameof(DetailBand.Height));

    private BandContent Bind(string path, string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        Expressions = Expressions.SetItem(path, expression);
        return _owner;
    }
}
