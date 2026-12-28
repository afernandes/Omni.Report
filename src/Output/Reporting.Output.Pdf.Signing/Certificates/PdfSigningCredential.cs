using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Reporting.Output.Pdf.Signing;

/// <summary>Owns one signing identity and any intermediate certificates loaded with it.</summary>
public sealed class PdfSigningCredential : IDisposable
{
    private readonly X509Certificate2Collection _certificates;
    private bool _disposed;

    private PdfSigningCredential(X509Certificate2 identity, X509Certificate2Collection certificates)
    {
        Identity = identity;
        _certificates = certificates;
    }

    public X509Certificate2 Identity { get; }

    public static PdfSigningCredential FromPfx(ReadOnlySpan<byte> pfx, ReadOnlySpan<char> password)
    {
        var certificates = X509CertificateLoader.LoadPkcs12Collection(pfx, password,
            X509KeyStorageFlags.EphemeralKeySet, Pkcs12LoaderLimits.Defaults);
        try
        {
            var keys = certificates.Where(certificate => certificate.HasPrivateKey).ToArray();
            if (keys.Length != 1) throw new CryptographicException("Expected exactly one private signing key.");
            return new(keys[0], certificates);
        }
        catch
        {
            foreach (var certificate in certificates) certificate.Dispose();
            throw;
        }
    }

    /// <summary>Opens the personal store read-only. Never falls back to a subject-name lookup.</summary>
    public static PdfSigningCredential FromStore(StoreLocation location, string sha256Fingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256Fingerprint);
        var fingerprint = Convert.FromHexString(sha256Fingerprint);
        if (fingerprint.Length != 32) throw new ArgumentException("Expected a SHA-256 certificate fingerprint.", nameof(sha256Fingerprint));
        using var store = new X509Store(StoreName.My, location);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        return SelectCredential(store.Certificates, fingerprint);
    }

    internal static PdfSigningCredential SelectCredential(X509Certificate2Collection certificates, byte[] fingerprint)
    {
        X509Certificate2? selected = null;
        try
        {
            var matches = certificates.Where(c => c.GetCertHash(HashAlgorithmName.SHA256).AsSpan().SequenceEqual(fingerprint)).ToArray();
            if (matches.Length != 1 || !matches[0].HasPrivateKey)
                throw new CryptographicException("Expected one matching certificate with a private key.");
            selected = matches[0];
            return new(selected, new X509Certificate2Collection(selected));
        }
        finally
        {
            foreach (var certificate in certificates)
                if (!ReferenceEquals(selected, certificate)) certificate.Dispose();
        }
    }

    /// <summary>Borrow this credential for the duration of the export. Authority to sign is still granted by the host.</summary>
    public PdfSigningGrant CreateGrant(X509ChainPolicy? policy = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var chain = policy?.Clone() ?? new X509ChainPolicy();
        foreach (var certificate in _certificates)
            if (!certificate.Equals(Identity)) chain.ExtraStore.Add(certificate);
        return new(Identity, new LocalPdfCmsSigner(Identity)) { ChainPolicy = chain };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var certificate in _certificates) certificate.Dispose();
    }
}
