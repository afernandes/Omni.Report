using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed partial class SignedArchiveTests
{
    private const string Identifier = "414243444528295C464748494A8000FF";
    private const string Hex = "<" + Identifier + ">";
    private const string LowerHex = "<414243444528295c464748494a8000ff>";
    // Skia uses this shorter PDF byte-string form for printable data, escaping
    // the delimiters and backslash and emitting other bytes as three octal digits.
    private const string Literal = @"(ABCDE\(\)\\FGHIJ\200\000\377)";

    [Theory]
    [InlineData(Hex, Hex)]
    [InlineData(Literal, Literal)]
    [InlineData(Hex, Literal)]
    [InlineData(Literal, Hex)]
    [InlineData(LowerHex, Hex)]
    public void Read_PdfA_TrailerId_AcceptsEquivalentByteStrings(string first, string second)
    {
        byte[] original = WithTrailerId(ReadLiteralFixture(), $"[{first} {second}]");
        Assert.Equal(Identifier, SkiaPdfLayout.Read(original, PdfProfile.PdfA2b).Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("[() ()]")]
    [InlineData("[<4142> <4142>]")]
    [InlineData("[<414243444528295C464748494A8000FG> " + Hex + "]")]
    [InlineData("[" + Hex + " <414243444528295C464748494A8000FE>]")]
    [InlineData("[" + Literal + " (ABCDE\\(\\)\\\\FGHIJ\\200\\000\\376)]")]
    [InlineData("[(ABCDE\\(\\)\\\\FGHIJ\\200\\000\\400) " + Literal + "]")]
    [InlineData("[(ABCDE\\(\\)\\\\FGHIJ\\200\\000\\37) " + Literal + "]")]
    [InlineData("[(ABCDE\\(\\)\\\\FGHIJ\\200\\000\\q) " + Literal + "]")]
    [InlineData("[(ABCDEFGHIJKLMNOPQ) (ABCDEFGHIJKLMNOPQ)]")]
    [InlineData("[(ABCDEFGHIJKLMNO) (ABCDEFGHIJKLMNO)]")]
    [InlineData("[" + Hex + " " + Hex + " " + Hex + "]")]
    [InlineData("[" + Literal + " " + Hex)]
    public void Read_PdfA_TrailerId_RejectsInvalidOrUnsupportedIds(string? idArray)
    {
        byte[] original = WithTrailerId(ReadLiteralFixture(), idArray);
        Assert.Throws<InvalidDataException>(() => SkiaPdfLayout.Read(original, PdfProfile.PdfA2b));
    }

    [Fact]
    public void Read_Standard_NoId_RemainsSupported()
    {
        byte[] original = WithTrailerId(ReadLiteralFixture(), null);
        Assert.Null(SkiaPdfLayout.Read(original, PdfProfile.Standard).Id);
    }

    [Fact]
    public void SignatureRevision_NativeLiteralId_PreservesOriginalAndSignsCompleteRevision()
    {
        // Actual, unchanged SkiaSharp 4.159.0 output for a synthetic blank A4
        // archive; its IDs and XMP metadata therefore remain consistent.
        const string nativeId = "63AC28753C343A23BA95D63C325E4D96";
        byte[] original = ReadLiteralFixture();
        byte[] before = original.ToArray();
        Assert.Equal(nativeId, SkiaPdfLayout.Read(original, PdfProfile.PdfA2b).Id);
        using var identity = new TestIdentity();
        var options = new PdfSigningOptions { Pdf = new PdfExportOptions { Profile = PdfProfile.PdfA2b } };
        var revision = new PdfSignatureRevision(original, options);
        var signer = new LocalPdfCmsSigner(identity.Certificate);
        var signed = revision.Complete(signer.SignContent(revision.Content(), CancellationToken.None));

        Assert.Equal(before, original);
        Assert.True(signed.AsSpan(0, original.Length).SequenceEqual(before));
        SignedOutputCheck.Verify(signed, identity.Certificate);
        string appended = Encoding.ASCII.GetString(signed, original.Length, signed.Length - original.Length);
        var id = Regex.Match(appended, @"/ID \[<([0-9A-F]{32})> <([0-9A-F]{32})>\]");
        Assert.True(id.Success);
        Assert.Equal(nativeId, id.Groups[1].Value);
        Assert.NotEqual(nativeId, id.Groups[2].Value);
        Assert.Throws<InvalidDataException>(() => SkiaPdfLayout.Read(signed, PdfProfile.PdfA2b));

        if (Environment.GetEnvironmentVariable("OMNI_SIGNING_JAR") is { } jar)
        {
            var validator = new VeraPdfValidator(jar, Path.GetTempPath());
            using var unsignedStream = new MemoryStream(original, writable: false);
            using var signedStream = new MemoryStream(signed, writable: false);
            Assert.True(validator.Validate(unsignedStream, PdfProfile.PdfA2b, CancellationToken.None));
            Assert.True(validator.Validate(signedStream, PdfProfile.PdfA2b, CancellationToken.None));
        }
    }

    private static byte[] ReadLiteralFixture()
    {
        using var input = typeof(SignedArchiveTests).Assembly.GetManifestResourceStream(
            "Reporting.Output.Pdf.Signing.Tests.Fixtures.skia-literal-id.pdf")
            ?? throw new InvalidOperationException("Missing native Skia PDF fixture.");
        using var output = new MemoryStream();
        input.CopyTo(output);
        return output.ToArray();
    }

    // The xref and all referenced objects precede the trailer, so replacing the
    // ID here preserves all offsets. This is a parser fixture, not a claim of
    // archival compliance after editing the ID independently of XMP.
    private static byte[] WithTrailerId(byte[] original, string? idArray)
    {
        string text = Encoding.Latin1.GetString(original);
        int trailer = text.LastIndexOf("trailer\n<</Size ", StringComparison.Ordinal);
        int id = text.IndexOf("\n/ID [", trailer, StringComparison.Ordinal);
        int end = text.LastIndexOf(">>\nstartxref\n", StringComparison.Ordinal);
        Assert.True(trailer >= 0 && id > trailer && end > id);
        return Encoding.Latin1.GetBytes(text[..id] + (idArray is null ? "" : "\n/ID " + idArray) + text[end..]);
    }
}
