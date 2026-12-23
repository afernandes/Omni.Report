using Reporting.Elements;

namespace Reporting.CodeFirst;

/// <summary>Composes typed Digital Link fields without concatenating report expressions.</summary>
public sealed class DigitalLinkBuilder
{
    private readonly List<Gs1Field> _fields = [];

    /// <summary>Adds a literal application identifier value.</summary>
    public DigitalLinkBuilder Value(string ai, string value) => Add(ai, value, false);

    /// <summary>Evaluates a single application identifier expression for each record.</summary>
    public DigitalLinkBuilder Bind(string ai, string expression) => Add(ai, expression, true);

    private DigitalLinkBuilder Add(string ai, string value, bool expression)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        if (!Reporting.Barcode.Gs1.Gs1Validator.SupportsIdentifier(ai,
                Reporting.Barcode.Gs1.Gs1Target.DigitalLinkQr, Reporting.Barcode.Gs1.Gs1Profile.None)
            || _fields.Any(f => f.Ai == ai))
        {
            throw new ArgumentException("Unsupported or duplicate Digital Link identifier.", nameof(ai));
        }
        _fields.Add(new(ai, value, expression));
        return this;
    }

    internal Gs1Definition Build(BarcodeApplicationProfile profile)
    {
        if (!_fields.Any(f => f.Ai == "01"))
        {
            throw new InvalidOperationException("Digital Link requires a GTIN (01).");
        }
        return new() { Format = Gs1Format.DigitalLink, Profile = profile, Fields = new(_fields) };
    }
}
