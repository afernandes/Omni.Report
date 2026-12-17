using Reporting.Layout.Primitives;

namespace Reporting.Layout.Internal;

internal static class DocumentValidator
{
    internal static void Validate(RenderedReport report)
    {
        if (report.Name is null || report.Diagnostics.Any(item => item is null))
        {
            throw new InvalidDataException("Invalid document metadata.");
        }

        for (int i = 0; i < report.Pages.Count; i++)
        {
            var page = report.Pages[i];
            if (page is null || page.PageNumber <= 0 || page.PageSetup?.Paper is not { } paper
                || paper.Width.Mils <= 0 || paper.Height.Mils < 0 || !Enum.IsDefined(page.PageSetup.Orientation))
            {
                throw new InvalidDataException($"Invalid physical page at index {i}.");
            }

            foreach (var primitive in page.Primitives)
            {
                if (primitive is null || primitive is DrawPathPrimitive path && path.Commands.Any(command => command is null))
                {
                    throw new InvalidDataException($"Missing drawing operation on page {page.PageNumber}.");
                }

                if (primitive is DrawTextPrimitive { Lines.Count: > 0 } text)
                {
                    ValidateLines(text);
                }

                // A portable document must not turn untrusted text into an executable spreadsheet formula.
                if (primitive is DrawTextPrimitive { SpreadsheetFormula: not null })
                {
                    throw new InvalidDataException("Portable documents cannot contain spreadsheet formulas.");
                }
            }
        }
    }

    private static void ValidateLines(DrawTextPrimitive text)
    {
        foreach (var item in text.Navigation)
        {
            if (item is null || item.LinkTarget is not null && !Reporting.Elements.ReportLinkPolicy.IsAllowed(item.LinkTarget) ||
                item.Drillthrough is { } detail && (string.IsNullOrWhiteSpace(detail.ReportName) || detail.Parameters is null))
            {
                throw new InvalidDataException("Invalid inline navigation.");
            }
        }
        int next = 0;
        foreach (var line in text.Lines)
        {
            if (line is null || text.Text is null || line.Start != next || line.Length < 0 ||
                line.Length > text.Text.Length - next || line.Height.Mils <= 0)
            {
                throw new InvalidDataException("Invalid formatted line.");
            }
            next += line.Length;
            int offset = line.Start;
            foreach (var fragment in line.Fragments)
            {
                if (fragment is null || fragment.NavigationId < 0 || fragment.NavigationId > text.Navigation.Count ||
                    fragment.Style?.Font is not { } font || !double.IsFinite(font.Size) ||
                    font.Size <= 0 || fragment.Start != offset || fragment.Length <= 0 ||
                    fragment.Length > next - fragment.Start || fragment.Bounds.Width.Mils < 0 ||
                    fragment.Bounds.Height.Mils < 0)
                {
                    throw new InvalidDataException("Invalid formatted text interval.");
                }
                offset = fragment.Start + fragment.Length;
            }
            if (offset != next && (offset + 1 != next || text.Text[offset] != '\n'))
            {
                throw new InvalidDataException("Unmapped text in a formatted line.");
            }
        }
        if (next != text.Text.Length) throw new InvalidDataException("Incomplete formatted text.");
    }
}
