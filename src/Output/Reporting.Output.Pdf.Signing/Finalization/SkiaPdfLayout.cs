using System.Globalization;
using System.Text;

namespace Reporting.Output.Pdf.Signing;

/// <summary>Recognizes only the single classic xref table and catalog emitted by the Skia backend.</summary>
internal sealed record SkiaPdfLayout(int Xref, int Size, int Root, int Info, string? Id, string Catalog)
{
    internal static SkiaPdfLayout Read(byte[] data, PdfProfile profile)
    {
        int position = 0;
        static InvalidDataException Invalid() => new("Unsupported or invalid Skia PDF structure.");

        bool Take(string token)
        {
            if (position < 0 || token.Length > data.Length - position) return false;
            for (int i = 0; i < token.Length; i++)
                if (data[position + i] != token[i]) return false;
            position += token.Length;
            return true;
        }

        void Expect(string token)
        {
            if (!Take(token)) throw Invalid();
        }

        int Number(int width = 0)
        {
            int begin = position;
            long value = 0;
            while (position < data.Length && char.IsAsciiDigit((char)data[position]))
            {
                value = value * 10 + data[position++] - '0';
                if (value > int.MaxValue || position - begin > 10) throw Invalid();
            }
            if (position == begin || (width != 0 && position - begin != width)) throw Invalid();
            return (int)value;
        }

        Expect("%PDF-");
        int start = position = data.AsSpan().LastIndexOf("startxref\n"u8);
        Expect("startxref\n");
        int xref = Number();
        Expect("\n%%EOF\n");
        if (position != data.Length) throw Invalid();
        position = xref;
        Expect("xref\n0 ");
        int size = Number();
        if (size < 3 || size > (start - xref) / 20) throw Invalid();
        Expect("\n0000000000 65535 f \n");
        int entries = position;
        for (int i = 1; i < size; i++)
        {
            int offset = Number(10);
            Expect(" 00000 n \n");
            if (offset < 8 || offset >= xref) throw Invalid();
            int next = position;
            position = offset;
            if (Number() != i) throw Invalid();
            Expect(" 0 obj\n");
            position = next;
        }

        int Reference()
        {
            int id = Number();
            if (id <= 0 || id >= size) throw Invalid();
            Expect(" 0 R");
            return id;
        }

        Expect("trailer\n<</Size ");
        if (Number() != size) throw Invalid();
        Expect("\n/Root ");
        int root = Reference();
        Expect("\n/Info ");
        int info = Reference();
        string? identifier = null;
        if (Take("\n/ID [<"))
        {
            if (data.Length - position < 32) throw Invalid();
            identifier = Encoding.ASCII.GetString(data, position, 32);
            if (!identifier.All(char.IsAsciiHexDigit)) throw Invalid();
            position += 32;
            Expect("> <" + identifier + ">]");
        }
        if (profile == PdfProfile.PdfA2b && identifier is null) throw Invalid();
        Expect(">>\n");
        if (position != start) throw Invalid();

        position = entries + (root - 1) * 20;
        position = Number(10);
        Expect(root.ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
        int catalog = position;
        Expect("<</Type /Catalog");
        if (Take("\n/Metadata "))
        {
            Reference();
            Expect("\n/OutputIntents [<</Type /OutputIntent\n/S /GTS_PDFA1\n/RegistryName (http://www.color.org)\n/OutputConditionIdentifier (Custom)\n/Info (sRGB IEC61966-2.1)\n/DestOutputProfile ");
            Reference();
            Expect(">>]");
        }
        else if (profile == PdfProfile.PdfA2b)
        {
            throw Invalid();
        }
        Expect("\n/Pages ");
        Reference();
        if (Take("\n/Dests ")) Reference();
        Expect("\n/ViewerPreferences <</Type /ViewerPreferences\n/DisplayDocTitle true>>");
        string body = Encoding.ASCII.GetString(data, catalog, position - catalog);
        Expect(">>\nendobj\n");
        return new(xref, size, root, info, identifier, body);
    }
}
