namespace Reporting.Output.Pdf;

/// <summary>Optional browser presentation. The server still authorizes every file independently.</summary>
public sealed record PdfProtectionPrompt(bool Required, bool AllowPermissionChanges = true);
