using System.Collections.ObjectModel;

namespace Reporting.Styling;

/// <summary>Immutable application colors, scoped to a logical report generation.</summary>
public sealed class ReportPalette
{
    private static readonly AsyncLocal<ReportPalette?> Active = new();

    /// <summary>Copies literal colors into a case-insensitive palette.</summary>
    public ReportPalette(IReadOnlyDictionary<string, Color> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        var copy = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, color) in colors)
        {
            ValidateKey(key);
            if (color.SemanticKey is not null)
                throw new ArgumentException("Palette entries must be literal colors.", nameof(colors));
            copy.Add(key, color);
        }
        Colors = new ReadOnlyDictionary<string, Color>(copy);
    }

    /// <summary>Named colors available for this report.</summary>
    public IReadOnlyDictionary<string, Color> Colors { get; }

    /// <summary>Palette in the current asynchronous flow.</summary>
    public static ReportPalette? Current => Active.Value;

    /// <summary>Applies this palette until the returned scope is disposed.</summary>
    public IDisposable Use()
    {
        var previous = Current;
        Active.Value = this;
        return new PaletteScope(() => Active.Value = previous);
    }

    internal static void ValidateKey(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length > 64 || !char.IsAsciiLetter(key[0]) ||
            key.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.')))
        {
            throw new ArgumentException("Use an ASCII letter followed by up to 63 letters, digits, dots, hyphens or underscores.", nameof(key));
        }
    }
}
