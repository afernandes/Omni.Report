using System.Formats.Asn1;
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Reporting.Output.Pdf.Signing.Tests;

/// <summary>Checks the single revision emitted by this fixture. Not a general PDF parser.</summary>
internal static class SignedOutputCheck
{
    public static void Verify(ReadOnlySpan<byte> file, X509Certificate2 expected)
    {
        var marker = "/ByteRange ["u8;
        int start = file.LastIndexOf(marker);
        if (start < 0) throw new InvalidDataException("Missing byte range.");
        var tail = file[(start + marker.Length)..];
        int end = tail.IndexOf("]\n/Contents <"u8);
        if (end < 0) throw new InvalidDataException("Missing signature contents.");
        var fields = Encoding.ASCII.GetString(tail[..end]).Split(' ');
        int Number(int index) => int.Parse(fields[index], NumberStyles.None, CultureInfo.InvariantCulture);
        if (fields.Length != 4 || Number(0) != 0) throw new InvalidDataException("Invalid range.");
        int first = Number(1);
        int second = Number(2);
        if (first != start + marker.Length + end + "]\n/Contents "u8.Length ||
            second <= first + 2 || second > file.Length || file[second - 1] != '>' ||
            file.Length - second != Number(3) || !file.EndsWith("%%EOF\n"u8))
        {
            throw new InvalidDataException("The signature must cover the entire final revision.");
        }

        var padded = Convert.FromHexString(Encoding.ASCII.GetString(file[(first + 1)..(second - 1)]));
        var reader = new AsnReader(padded, AsnEncodingRules.BER);
        var signature = reader.ReadEncodedValue();
        if (padded.AsSpan(signature.Length).ContainsAnyExcept((byte)0))
            throw new InvalidDataException("Unexpected signature padding.");

        byte[] covered = [.. file[..first], .. file[second..]];
        var cms = new SignedCms(new ContentInfo(covered), detached: true);
        cms.Decode(signature.Span);
        cms.CheckSignature(verifySignatureOnly: true);
        if (cms.SignerInfos.Count != 1 || cms.SignerInfos[0].Certificate is not { } actual ||
            !actual.RawDataMemory.Span.SequenceEqual(expected.RawDataMemory.Span))
        {
            throw new CryptographicException("Unexpected signer.");
        }
    }
}
