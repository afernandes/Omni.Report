using System.Globalization;
using System.Text;

namespace Reporting.Output.Pdf.Protection;

/// <summary>One authorization. Passwords are intentionally absent from the public object graph.</summary>
public sealed class PdfProtectionDecision
{
    private PdfProtectionDecision(PdfProtectionMode mode, string? user = null, string? owner = null)
    {
        Mode = mode;
        User = user;
        Owner = owner;
    }

    public PdfProtectionMode Mode { get; }
    internal string? User { get; }
    internal string? Owner { get; }

    public static PdfProtectionDecision Disabled() => new(PdfProtectionMode.Disabled);
    public static PdfProtectionDecision Optional() => new(PdfProtectionMode.Optional);

    public static PdfProtectionDecision Protect(string userPassword, string ownerPassword,
        PdfProtectionMode mode = PdfProtectionMode.Required)
    {
        if (mode is not (PdfProtectionMode.Required or PdfProtectionMode.Optional))
            throw new ArgumentOutOfRangeException(nameof(mode));
        Validate(userPassword);
        Validate(ownerPassword);
        if (userPassword == ownerPassword)
            throw new ArgumentException("Opening and owner passwords must differ.");
        return new(mode, userPassword, ownerPassword);
    }

    // Reject ambiguous normalization and prohibited characters instead of silently rewriting a secret.
    private static void Validate(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length > 127 ||
            Encoding.UTF8.GetByteCount(password) > 127 || !password.IsNormalized(NormalizationForm.FormKC) ||
            password.EnumerateRunes().Any(rune => Rune.GetUnicodeCategory(rune) is
                UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.OtherNotAssigned or
                UnicodeCategory.PrivateUse or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
        {
            throw new ArgumentException("Invalid PDF password. Use normalized text of up to 127 UTF-8 bytes.");
        }
    }
}
