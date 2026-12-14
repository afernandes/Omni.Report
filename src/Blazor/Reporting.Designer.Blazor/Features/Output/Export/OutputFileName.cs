namespace Reporting.Designer.Blazor.Features.Output;

internal static class OutputFileName
{
    public static string Sanitize(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "report";
        foreach (var character in Path.GetInvalidFileNameChars())
            name = name.Replace(character, '_');
        return name;
    }
}
