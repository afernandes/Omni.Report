namespace Reporting.Barcode.Gs1;

/// <summary>Validated data for inspection. Invalid input never exposes a partial payload.</summary>
public sealed class Gs1Data
{
    internal Gs1Data(Gs1Value[] fields, Gs1Token[] tokens, Gs1Issue[] issues, Gs1Target target = default, Gs1Profile profile = default)
    {
        Target = target;
        Profile = profile;
        Fields = Array.AsReadOnly(fields);
        Tokens = Array.AsReadOnly(tokens);
        Issues = Array.AsReadOnly(issues);
    }

    public Gs1Target Target { get; }
    public Gs1Profile Profile { get; }
    public IReadOnlyList<Gs1Issue> Issues { get; }
    public IReadOnlyList<Gs1Value> Fields { get; }
    public IReadOnlyList<Gs1Token> Tokens { get; }
    public bool IsValid => Issues.Count == 0;
    public string? HumanReadable => IsValid ? string.Concat(Fields.Select(f => $"({f.Ai}){f.Value}")) : null;

    public static Gs1Data Failure(Gs1Issue issue) => new([], [], [issue]);

    public Gs1Data EnsureValid()
    {
        if (!IsValid) throw new InvalidDataException($"{Issues[0].Code}: {Issues[0].Message}");
        return this;
    }
}
