namespace Reporting.Fonts;

/// <summary>Supplies trusted font streams. The registry disposes each stream after loading it.</summary>
public interface IReportFontProvider
{
    /// <summary>Opens one readable stream per font file.</summary>
    IEnumerable<Stream> OpenFonts();
}
