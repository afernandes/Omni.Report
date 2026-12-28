using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Text;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;

namespace Reporting.Output.Pdf.Signing.Tests;

public sealed class TimestampTests
{
    [Fact]
    public async Task ExportAsync_TimestampRequested_EmbedsVerifiedTokenOnSignature()
    {
        using var identity = new TestIdentity();
        using var authority = new TestTimestampAuthority();
        identity.Grant = identity.Grant! with { Timestamp = authority.Policy };
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var target = new MemoryStream();
        await new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, target);
        var text = Encoding.ASCII.GetString(target.ToArray());
        var start = text.LastIndexOf("/Contents <", StringComparison.Ordinal) + "/Contents <".Length;
        var signature = Convert.FromHexString(text.AsSpan(start, text.IndexOf('>', start) - start));
        var cms = new SignedCms();
        cms.Decode(signature);
        var signer = cms.SignerInfos[0];
        var token = signer.UnsignedAttributes[0].Values[0].RawData;
        Assert.True(Rfc3161TimestampToken.TryDecode(token, out var stamp, out var consumed));
        Assert.Equal(token.Length, consumed);
        Assert.True(stamp.VerifySignatureForSignerInfo(signer, out var actual));
        Assert.Equal(authority.Certificate, actual);
    }

    [Fact]
    public async Task ExportAsync_UnexpectedTimestampAuthority_RejectsOtherwiseValidToken()
    {
        using var identity = new TestIdentity();
        using var expected = new TestTimestampAuthority();
        using var other = new TestTimestampAuthority();
        var policy = new PdfTimestampPolicy(other, expected.Certificate) { ChainPolicy = expected.Policy.ChainPolicy };
        identity.Grant = identity.Grant! with { Timestamp = policy };
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var target = new MemoryStream();
        await Assert.ThrowsAnyAsync<CryptographicException>(() =>
            new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, target));
        Assert.Equal(0, target.Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportAsync_InvalidTimestamp_DoesNotDeliver(bool wrongNonce)
    {
        using var identity = new TestIdentity();
        using var authority = new TestTimestampAuthority { WrongNonce = wrongNonce, Corrupt = !wrongNonce };
        identity.Grant = identity.Grant! with { Timestamp = authority.Policy };
        var report = await Sample01_VendasPorCliente.Build().PaginateAsync();
        using var target = new MemoryStream();
        await Assert.ThrowsAnyAsync<CryptographicException>(() =>
            new PdfSigningOptions().WithDigitalSignature(identity).ExportAsync(report, target));
        Assert.Equal(0, target.Length);
    }
}
