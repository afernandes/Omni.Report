namespace Reporting.Output.Pdf;

/// <summary>Stage transitions for one server-side export. Never carries document data or credentials.</summary>
public enum PdfProtectionStage
{
    Authorizing,
    Waiting,
    Rendering,
    Protecting,
    Verifying,
    Delivering
}
