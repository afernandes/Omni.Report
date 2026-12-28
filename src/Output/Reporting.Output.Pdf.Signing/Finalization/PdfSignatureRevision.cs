using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Reporting.Output.Pdf.Signing;

/// <summary>Appends an invisible signature without changing the original revision.</summary>
internal sealed class PdfSignatureRevision
{
    private readonly int _start;
    private readonly int _end;
    private readonly byte[] _document;

    internal PdfSignatureRevision(byte[] original, PdfSigningOptions options)
    {
        var layout = SkiaPdfLayout.Read(original, options.Pdf.Profile);
        using var revision = new MemoryStream();
        int Offset() => checked(original.Length + (int)revision.Position);
        void Write(FormattableString value) =>
            revision.Write(Encoding.ASCII.GetBytes(value.ToString(CultureInfo.InvariantCulture)));

        int field = layout.Size;
        int signature = field + 1;
        int rootOffset = Offset();
        Write($"{layout.Root} 0 obj\n{layout.Catalog}\n/AcroForm << /SigFlags 3 /Fields [{field} 0 R] >> >>\nendobj\n");
        int fieldOffset = Offset();
        Write($"{field} 0 obj\n<< /FT /Sig /T (Signature1) /V {signature} 0 R /Type /Annot /Subtype /Widget /F 4 /Rect [0 0 0 0] >>\nendobj\n");
        int signatureOffset = Offset();
        Write($"{signature} 0 obj\n<< /Type /Sig /Filter /Adobe.PPKLite /SubFilter /adbe.pkcs7.detached /M (D:{DateTimeOffset.UtcNow:yyyyMMddHHmmss}Z)\n/ByteRange ");
        long rangePosition = revision.Position;
        Write($"[0 {0:D10} {0:D10} {0:D10}]\n/Contents ");
        _start = Offset();
        Write($"<{new string('0', options.SignatureCapacity * 2)}>");
        _end = Offset();
        Write($" >>\nendobj\n");
        int xref = Offset();
        Write($"xref\n{layout.Root} 1\n{rootOffset:D10} 00000 n \n{field} 2\n{fieldOffset:D10} 00000 n \n{signatureOffset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {signature + 1} /Root {layout.Root} 0 R /Info {layout.Info} 0 R /Prev {layout.Xref}");
        if (layout.Id is { } id)
            Write($" /ID [<{id}> <{Convert.ToHexString(RandomNumberGenerator.GetBytes(16))}>]");
        Write($" >>\nstartxref\n{xref}\n%%EOF\n");
        int length = Offset();
        if (length > options.Limit) throw new InvalidDataException("Signed PDF exceeds the configured size limit.");
        revision.Position = rangePosition;
        Write($"[0 {_start:D10} {_end:D10} {length - _end:D10}]");
        _document = new byte[length];
        original.CopyTo(_document, 0);
        revision.GetBuffer().AsSpan(0, (int)revision.Length).CopyTo(_document.AsSpan(original.Length));
    }

    internal byte[] Content()
    {
        var bytes = new byte[_document.Length - _end + _start];
        _document.AsSpan(0, _start).CopyTo(bytes);
        _document.AsSpan(_end).CopyTo(bytes.AsSpan(_start));
        return bytes;
    }

    internal byte[] Complete(byte[] cms)
    {
        if (cms.Length == 0 || cms.Length > (_end - _start - 2) / 2)
            throw new InvalidDataException("The signature does not fit the reserved PDF space.");
        Encoding.ASCII.GetBytes(Convert.ToHexString(cms), _document.AsSpan(_start + 1));
        return _document;
    }
}
