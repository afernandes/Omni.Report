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

                // A portable document must not turn untrusted text into an executable spreadsheet formula.
                if (primitive is DrawTextPrimitive { SpreadsheetFormula: not null })
                {
                    throw new InvalidDataException("Portable documents cannot contain spreadsheet formulas.");
                }
            }
        }
    }
}
