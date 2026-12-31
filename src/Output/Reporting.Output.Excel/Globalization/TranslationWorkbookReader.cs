using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Reporting.Globalization;

namespace Reporting.Output.Excel;

/// <summary>Reads only the text cells of the exchange sheet, without evaluating an Excel workbook.</summary>
internal static class TranslationWorkbookReader
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string SheetPath = "xl/worksheets/sheet1.xml";
    private const string StringsPath = "xl/sharedStrings.xml";
    private const int MaxExpanded = 32 * 1024 * 1024;

    internal static IReadOnlyList<TranslationRow> Read(ReadOnlyMemory<byte> workbook)
    {
        if (workbook.Length > TranslationJson.MaxBytes) throw new InvalidDataException("Workbook too large.");
        try
        {
            using var buffer = new MemoryStream(workbook.ToArray(), writable: false);
            using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
            ValidatePackage(archive);
            var strings = new List<string>();
            if (archive.GetEntry(StringsPath) is { } shared)
            {
                foreach (var item in Items(shared, "sst", "si", 1))
                {
                    if (strings.Count >= (TranslationCatalog.MaxRows + 1) * 5)
                        throw new InvalidDataException("Too many shared strings.");
                    strings.Add(Text(item));
                }
            }
            var sheet = archive.GetEntry(SheetPath) ?? throw new InvalidDataException("Missing translation sheet.");
            return ReadRows(sheet, strings);
        }
        catch (Exception error) when (error is XmlException or FormatException or OverflowException or
            InvalidOperationException or ArgumentException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid translation workbook.", error);
        }
    }

    private static void ValidatePackage(ZipArchive archive)
    {
        if (archive.Entries.Count > 128) throw new InvalidDataException("Too many workbook parts.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long remaining = MaxExpanded;
        foreach (var entry in archive.Entries)
        {
            string path = entry.FullName;
            if (entry.Length > remaining || !names.Add(path) || path.Contains("..", StringComparison.Ordinal) ||
                path.Contains('\\') || path.StartsWith('/') ||
                !(path.EndsWith(".xml", StringComparison.Ordinal) || path.EndsWith(".rels", StringComparison.Ordinal) ||
                  path.EndsWith('/') || (path.StartsWith("package/services/metadata/core-properties/", StringComparison.Ordinal)
                    && path.EndsWith(".psmdcp", StringComparison.Ordinal))))
            {
                throw new InvalidDataException("Unsupported workbook part.");
            }
            remaining -= entry.Length;
            if (path.EndsWith('/')) continue;
            using var stream = entry.Open();
            using var reader = Open(stream);
            int nodes = 0;
            while (reader.Read())
            {
                if (reader.Depth > 32 || ++nodes > 800000 || reader.AttributeCount > 64)
                    throw new InvalidDataException("Workbook XML is too complex.");
                if (reader.NodeType != XmlNodeType.Element) continue;
                if (reader.LocalName is "f" or "formula" or "formula1" or "formula2" or "externalReference" or
                    "oleObject" or "hyperlink" || reader.GetAttribute("TargetMode") == "External" ||
                    reader.GetAttribute("ContentType")?.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) == true)
                {
                    throw new InvalidDataException("Active content is not allowed.");
                }
            }
        }
        var types = Part(archive, "[Content_Types].xml");
        var workbookType = types.Elements().SingleOrDefault(item => (string?)item.Attribute("PartName") == "/xl/workbook.xml")
            ?? types.Elements().SingleOrDefault(item => (string?)item.Attribute("Extension") == "xml");
        if ((string?)workbookType?.Attribute("ContentType") != "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")
        {
            throw new InvalidDataException("Expected an XLSX workbook.");
        }

        var book = Part(archive, "xl/workbook.xml");
        var sheet = book.Element(Main + "sheets")?.Elements(Main + "sheet").SingleOrDefault();
        if (book.Name != Main + "workbook" || sheet is null ||
            (string?)sheet.Attribute("name") != ExcelTranslationWorkbook.SheetName ||
            (string?)sheet.Attribute("state") is not (null or "visible"))
        {
            throw new InvalidDataException("Expected one visible translation sheet.");
        }

        string id = (string?)sheet.Attribute(Relationships + "id") ?? throw new InvalidDataException("Missing worksheet ID.");
        var links = Part(archive, "xl/_rels/workbook.xml.rels");
        var relation = links.Elements().SingleOrDefault(link => (string?)link.Attribute("Id") == id);
        if ((string?)relation?.Attribute("Target") is not ("worksheets/sheet1.xml" or "/xl/worksheets/sheet1.xml") ||
            (string?)relation.Attribute("Type") != Relationships.NamespaceName + "/worksheet")
        {
            throw new InvalidDataException("Unexpected worksheet location.");
        }
    }

    private static XmlReader Open(Stream stream) => XmlReader.Create(stream, new XmlReaderSettings
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxExpanded
    });

    private static XElement Part(ZipArchive archive, string path)
    {
        if (archive.GetEntry(path) is not { Length: <= 524288 } part)
            throw new InvalidDataException("Missing or oversized workbook metadata.");
        using var stream = part.Open();
        using var reader = Open(stream);
        return XElement.Load(reader);
    }

    private static IEnumerable<XElement> Items(ZipArchiveEntry part, string root, string name, int depth)
    {
        using var stream = part.Open();
        using var reader = Open(stream);
        reader.MoveToContent();
        if (reader.LocalName != root || reader.NamespaceURI != Main.NamespaceName)
            throw new InvalidDataException("Unexpected spreadsheet document.");
        bool data = false;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.NamespaceURI != Main.NamespaceName) continue;
            if (reader.LocalName == "sheetData" && reader.Depth == 1)
            {
                if (data) throw new InvalidDataException("Duplicate sheet data.");
                data = true;
            }
            if (reader.LocalName != name) continue;
            if (reader.Depth != depth || (depth == 2 && !data))
                throw new InvalidDataException("Unexpected spreadsheet item.");
            using var subtree = reader.ReadSubtree();
            yield return XElement.Load(subtree, LoadOptions.PreserveWhitespace);
        }
    }

    private static List<TranslationRow> ReadRows(ZipArchiveEntry sheet, List<string> strings)
    {
        var rows = new List<TranslationRow>();
        int previous = 0;
        int characters = 0;
        foreach (var row in Items(sheet, "worksheet", "row", 2))
        {
            int number = (int?)row.Attribute("r") ?? 0;
            if (number <= previous || number > TranslationCatalog.MaxRows + 1 || (previous == 0 && number != 1))
                throw new InvalidDataException("Invalid row index.");
            previous = number;
            var values = new string?[5];
            foreach (var cell in row.Elements(Main + "c"))
            {
                string address = (string?)cell.Attribute("r") ?? "";
                if (address.Length < 2 || address[0] is < 'A' or > 'E' ||
                    address[1..] != number.ToString(CultureInfo.InvariantCulture))
                {
                    throw new InvalidDataException("Invalid translation column.");
                }
                int column = address[0] - 'A';
                if (values[column] is not null) throw new InvalidDataException("Duplicate cell.");
                string value = Cell(cell, strings);
                characters += value.Length;
                if (characters > ExcelTranslationWorkbook.MaxCharacters)
                    throw new InvalidDataException("Too much translation text.");
                values[column] = value;
            }

            if (number == 1)
            {
                if (!values.SequenceEqual(ExcelTranslationWorkbook.Headers))
                    throw new InvalidDataException("Unexpected translation headers.");
                continue;
            }
            if (values.All(string.IsNullOrEmpty)) continue;
            if (string.IsNullOrWhiteSpace(values[0]) || string.IsNullOrWhiteSpace(values[1]))
                throw new InvalidDataException("Missing language or key.");
            string? translation = string.IsNullOrEmpty(values[3]) ? null : values[3];
            if (translation is null && values[4] == "Blank") translation = "";
            rows.Add(new(values[0]!, values[1]!, values[2] ?? "", translation));
        }
        if (previous == 0) throw new InvalidDataException("Missing translation headers.");
        return rows;
    }

    private static string Cell(XElement cell, List<string> strings)
    {
        string? type = (string?)cell.Attribute("t");
        var value = cell.Elements(Main + "v").SingleOrDefault();
        var inline = cell.Elements(Main + "is").SingleOrDefault();
        if (inline is not null && type == "inlineStr" && value is null) return Text(inline);
        if (inline is null && value is null && type is null or "n" or "inlineStr") return "";
        if (inline is null && type == "s" && int.TryParse(value?.Value, NumberStyles.None,
            CultureInfo.InvariantCulture, out int index) && index >= 0 && index < strings.Count)
        {
            return strings[index];
        }
        throw new InvalidDataException("Expected a text cell.");
    }

    private static string Text(XElement item)
    {
        var text = string.Concat(item.Elements().Select(child => child.Name == Main + "t" ? child.Value :
            child.Name == Main + "r" ? child.Element(Main + "t")?.Value : null));
        if (text.Length > 16384 * 7) throw new InvalidDataException("Text cell too long.");
        return XmlConvert.DecodeName(text);
    }
}
