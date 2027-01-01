using Reporting.Geometry;

namespace Reporting.Paper;

/// <summary>Page-scoped bindings. Coordinates and dimensions are expressed in millimeters.</summary>
public sealed record PageFormExpressions
{
    /// <summary>Boolean visibility, restricted to the configured destinations.</summary>
    public string? Visible { get; init; }
    /// <summary>Horizontal offset.</summary>
    public string? X { get; init; }
    /// <summary>Vertical offset.</summary>
    public string? Y { get; init; }
    /// <summary>Physical width.</summary>
    public string? Width { get; init; }
    /// <summary>Physical height.</summary>
    public string? Height { get; init; }
    /// <summary>Boolean fit policy.</summary>
    public string? PreserveAspectRatio { get; init; }

    /// <summary>Resolves bindings for a single sheet without changing the original form.</summary>
    public PageForm? Resolve(PageForm form, Func<string, object?> evaluate)
    {
        ArgumentNullException.ThrowIfNull(evaluate);
        if (form.Destinations == PageFormDestination.DesignOnly || !Flag(Visible, true)) return null;
        var resolved = form with
        {
            Expressions = null,
            PreserveAspectRatio = Flag(PreserveAspectRatio, form.PreserveAspectRatio)
        };
        return form.Area != PageFormArea.Manual ? resolved : resolved with
        {
            X = Length(X, form.X),
            Y = Length(Y, form.Y),
            Width = Length(Width, form.Width),
            Height = Length(Height, form.Height)
        };

        bool Flag(string? binding, bool fallback) => binding is null ? fallback :
            evaluate(binding) is bool flag ? flag : throw new InvalidOperationException("Expected a Boolean form expression.");

        Unit Length(string? binding, Unit fallback)
        {
            if (binding is null) return fallback;
            var value = evaluate(binding);
            if (value is not (byte or short or int or long or float or double or decimal or uint or ushort or ulong or sbyte))
                throw new InvalidOperationException("Expected a numeric form expression in millimeters.");
            var mm = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
            if (!double.IsFinite(mm) || mm < 0 || mm > int.MaxValue * 0.0254)
                throw new InvalidOperationException("Invalid form length.");
            return Unit.FromMm(mm);
        }
    }
}
