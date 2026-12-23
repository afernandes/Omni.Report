namespace Reporting.Barcode.Gs1;

/// <summary>Host-owned HTTPS resolver prefix. No DNS or HTTP calls are made.</summary>
public sealed class Gs1DigitalLink
{
    public string BaseAddress { get; }

    public Gs1DigitalLink(string baseAddress)
    {
        const string scheme = "https://";
        if (string.IsNullOrEmpty(baseAddress) || baseAddress.Length > 512 ||
            !baseAddress.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(baseAddress, UriKind.Absolute, out var uri) || uri.HostNameType != UriHostNameType.Dns ||
            !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            baseAddress.Any(ch => !char.IsAsciiLetterOrDigit(ch) && !"-._:/".Contains(ch)))
            throw new ArgumentException("Expected an HTTPS domain and optional path prefix.", nameof(baseAddress));

        var parts = baseAddress[scheme.Length..].Split('/');
        if (!parts[0].Equals(uri.Host, StringComparison.OrdinalIgnoreCase) ||
            !uri.Host.Contains('.') || uri.Host.Split('.').Any(label => label.Length == 0 ||
                label.StartsWith('-') || label.EndsWith('-') || label.Contains('_')) ||
            parts.Skip(1).Any(segment => segment is "." or ".." || segment.Contains(':')) ||
            baseAddress[scheme.Length..].Contains("//", StringComparison.Ordinal))
            throw new ArgumentException("Invalid resolver domain or path.", nameof(baseAddress));
        BaseAddress = scheme + uri.Host + baseAddress[(scheme.Length + parts[0].Length)..].TrimEnd('/');
    }

    /// <summary>Builds an uncompressed URI from validated GTIN data, independently of authoring order.</summary>
    public string Build(Gs1Data data)
    {
        ArgumentNullException.ThrowIfNull(data);
        data.EnsureValid();
        if (data.Target is not (Gs1Target.DigitalLinkQr or Gs1Target.DigitalLinkDataMatrix))
            throw new ArgumentException("Expected Digital Link data.", nameof(data));
        var fields = data.Fields.ToDictionary(f => f.Ai, f => (string)f.Value!, StringComparer.Ordinal);
        var result = new System.Text.StringBuilder(BaseAddress).Append("/01/").Append(fields["01"]);
        foreach (string ai in new[] { "10", "21" })
        {
            if (fields.TryGetValue(ai, out string? value))
                result.Append('/').Append(ai).Append('/').Append(Uri.EscapeDataString(value));
        }
        char separator = '?';
        foreach (string ai in new[] { "11", "15", "17" })
        {
            if (!fields.TryGetValue(ai, out string? value)) continue;
            result.Append(separator).Append(ai).Append('=').Append(value);
            separator = '&';
        }
        return result.ToString();
    }
}
