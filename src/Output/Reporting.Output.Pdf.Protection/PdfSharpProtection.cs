using PdfSharp.Pdf.IO;

namespace Reporting.Output.Pdf.Protection;

internal static class PdfSharpProtection
{
    internal static void Write(Stream source, Stream result, PdfPermissions permissions,
        PdfProtectionDecision authorization, CancellationToken token)
    {
        using var document = PdfReader.Open(source, PdfDocumentOpenMode.Modify);
        if (document.PageCount == 0) throw new InvalidDataException("Empty PDF.");
        var security = document.SecuritySettings;
        security.OwnerPassword = authorization.Owner!;
        security.UserPassword = authorization.User!;
        security.PermitPrint = permissions.Printing != PdfPrintingPermission.None;
        security.PermitFullQualityPrint = permissions.Printing == PdfPrintingPermission.HighQuality;
        security.PermitModifyDocument = permissions.AllowModify;
        security.PermitExtractContent = permissions.AllowCopy;
        security.PermitAnnotations = permissions.AllowAnnotations;
        security.PermitFormsFill = permissions.AllowFormFilling;
        security.PermitAssembleDocument = permissions.AllowAssembly;
        document.SecurityHandler.SetEncryptionToV5(encryptMetadata: true);
        token.ThrowIfCancellationRequested();
        document.Save(result, closeStream: false);
    }

    internal static void Verify(Stream result, PdfProtectionDecision authorization, PdfPermissions permissions)
    {
        using var document = PdfReader.Open(result, authorization.User!, PdfDocumentOpenMode.Import);
        var access = document.SecuritySettings;
        if (access.PermitPrint != (permissions.Printing != PdfPrintingPermission.None) ||
            access.PermitFullQualityPrint != (permissions.Printing == PdfPrintingPermission.HighQuality) ||
            access.PermitModifyDocument != permissions.AllowModify ||
            access.PermitExtractContent != permissions.AllowCopy ||
            access.PermitAnnotations != permissions.AllowAnnotations ||
            access.PermitFormsFill != permissions.AllowFormFilling ||
            access.PermitAssembleDocument != permissions.AllowAssembly)
        {
            throw new InvalidDataException("Unexpected PDF permissions.");
        }

        var settings = document.SecurityHandler.Elements;
        if (document.Version != 20 || settings.GetInteger("/V") != 5 || settings.GetInteger("/R") != 6 ||
            settings.GetInteger("/Length") != 256 ||
            (settings.ContainsKey("/EncryptMetadata") && !settings.GetBoolean("/EncryptMetadata")))
        {
            throw new InvalidDataException("Unexpected PDF security profile.");
        }
    }
}
