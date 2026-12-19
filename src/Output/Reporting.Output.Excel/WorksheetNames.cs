namespace Reporting.Output.Excel;

/// <summary>Allocates unique names in workbook order after applying Excel's length and character rules.</summary>
internal sealed class WorksheetNames(int limit)
{
    private readonly HashSet<string> _used = new(StringComparer.OrdinalIgnoreCase);

    internal string Claim(string name)
    {
        if (_used.Count >= limit) throw new InvalidOperationException($"Worksheet limit ({limit}) exceeded.");
        var basis = WorksheetLayout.NormalizeName(name);
        if (_used.Add(basis)) return basis;
        for (int i = 2; ; i++)
        {
            string suffix = $" ({i})";
            int length = Math.Min(basis.Length, 31 - suffix.Length);
            if (char.IsHighSurrogate(basis[length - 1])) length--;
            string candidate = basis[..length].TrimEnd() + suffix;
            if (_used.Add(candidate)) return candidate;
        }
    }
}
