namespace Reporting.Designer.Blazor.Components;

public partial class AboutReportDesigner
{
    /// <summary>Real product version read from the assembly's informational version (build
    /// metadata after '+' stripped) — never a hardcoded string, so the About box can't drift.</summary>
    private static string AppVersion
    {
        get
        {
            var asm = typeof(ReportDesigner).Assembly;
            var attr = (System.Reflection.AssemblyInformationalVersionAttribute?)
                System.Attribute.GetCustomAttribute(asm, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            var info = attr?.InformationalVersion;
            if (!string.IsNullOrEmpty(info))
            {
                var plus = info.IndexOf('+');
                return plus >= 0 ? info[..plus] : info;
            }
            return asm.GetName().Version?.ToString() ?? "—";
        }
    }

    /// <summary>The live .NET runtime description, e.g. ".NET 10.0.0".</summary>
    private static string RuntimeLabel => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
}
