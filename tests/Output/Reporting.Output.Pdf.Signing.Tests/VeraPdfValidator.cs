using System.Diagnostics;
using System.Xml.Linq;

namespace Reporting.Output.Pdf.Signing.Tests;

/// <summary>Test-only integration with the external veraPDF CLI.</summary>
internal sealed class VeraPdfValidator(string jar, string directory) : IPdfArchiveValidator
{
    public bool Validate(Stream document, PdfProfile profile, CancellationToken cancellationToken)
    {
        string file = Path.Combine(directory, $"{Guid.NewGuid():N}.pdf");
        try
        {
            using (var output = File.Create(file)) document.CopyTo(output);
            using var process = Process.Start(new ProcessStartInfo("java")
            {
                ArgumentList = { "-Xmx1200m", "-jar", jar, "--flavour", "2b", "--format", "xml", file },
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            })!;
            var read = process.StandardOutput.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            try
            {
                process.WaitForExitAsync(timeout.Token).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill();
                throw;
            }
            var report = XDocument.Parse(read.GetAwaiter().GetResult()).Descendants("validationReport").Single();
            if (process.ExitCode != 0 || (string?)report.Attribute("jobEndStatus") != "normal" ||
                (string?)report.Attribute("profileName") != "PDF/A-2b validation profile" ||
                (string?)report.Attribute("isCompliant") != "true")
            {
                throw new InvalidDataException(report.ToString()[..Math.Min(1800, report.ToString().Length)]);
            }
            return true;
        }
        finally
        {
            File.Delete(file);
        }
    }
}
