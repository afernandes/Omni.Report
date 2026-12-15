using Xunit;

namespace Reporting.Serialization.Tests.Tablix;

public sealed class MatrixDiagnosticsTests
{
    [Fact]
    public void ImportXml_UnsupportedMatrix_ReportsSameOrderedDiagnosticsInBothModes()
    {
        string xml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Tablix", "Fixtures", "unsupported-matrix.rdl"));
        string[] expected =
        [
            "Matrix 'Sales': parallel dynamic group branches cannot be represented by a single nested group path.",
            "Matrix 'Sales': merged body cells cannot be represented as horizontal measures.",
            "Matrix 'Sales': a dynamic measure title cannot be represented as a literal.",
            "Matrix 'Sales': column total at 3 uses custom expressions; totals are recalculated."
        ];

        var report = new RdlImporter().ImportXml(xml);
        Assert.Equal(expected, report.Metadata["ImportWarnings"].Split(" | "));

        var strict = new RdlImporter { StrictMode = true };
        var error = Assert.Throws<RdlMigrationException>(() => strict.ImportXml(xml));
        Assert.Equal(expected, error.Diagnostics);
    }
}
