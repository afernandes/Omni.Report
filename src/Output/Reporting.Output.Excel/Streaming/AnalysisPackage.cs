using System.IO.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Reporting.Output.Excel;

/// <summary>Creates each OPC part once. Read/write ZIP mode would buffer the uncompressed sheet.</summary>
internal sealed class AnalysisPackage
{
    private const string Relationship = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
    private const string Spreadsheet = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
    private readonly Package _package;
    private readonly Dictionary<string, Uri> _sheets = [];

    internal AnalysisPackage(Package package)
    {
        _package = package;
    }

    private PackagePart Part(string path, string type) =>
        _package.CreatePart(new Uri(path, UriKind.Relative), Spreadsheet + type + "+xml", CompressionOption.Normal);

    internal Stream OpenSheet(uint index, out string id)
    {
        var sheet = Part($"/xl/worksheets/sheet{index}.xml", "worksheet");
        id = $"sheet{index}";
        _sheets.Add(id, sheet.Uri);
        return sheet.GetStream(FileMode.Create, FileAccess.Write);
    }

    internal void Save(Workbook workbook, Stylesheet styles)
    {
        var stylePart = Part("/xl/styles.xml", "styles");
        using (var stream = stylePart.GetStream(FileMode.Create, FileAccess.Write)) styles.Save(stream);
        var main = Part("/xl/workbook.xml", "sheet.main");
        _package.CreateRelationship(main.Uri, TargetMode.Internal, Relationship + "officeDocument");
        main.CreateRelationship(stylePart.Uri, TargetMode.Internal, Relationship + "styles");
        foreach (var (id, uri) in _sheets)
        {
            main.CreateRelationship(uri, TargetMode.Internal, Relationship + "worksheet", id);
        }
        using (var stream = main.GetStream(FileMode.Create, FileAccess.Write)) workbook.Save(stream);
    }
}
