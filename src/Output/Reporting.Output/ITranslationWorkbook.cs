using Reporting.Globalization;

namespace Reporting.Output;

/// <summary>Optional XLSX exchange adapter. Importers return data, never executable formulas.</summary>
public interface ITranslationWorkbook
{
    /// <summary>Writes one language or all declared languages.</summary>
    byte[] Export(TranslationCatalog catalog, string? language = null);

    /// <summary>Reads a bounded workbook. Review the result against a local catalog before merging.</summary>
    IReadOnlyList<TranslationRow> Read(ReadOnlyMemory<byte> workbook);
}
