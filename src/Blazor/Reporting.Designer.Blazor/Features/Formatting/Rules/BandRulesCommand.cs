using Reporting.Common;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.Features.Formatting;

internal sealed class BandRulesCommand(BandViewModel band, EquatableArray<ConditionalFormat> rules) : IDesignerCommand
{
    private readonly EquatableArray<ConditionalFormat> _original = band.ConditionalFormats;
    public string Description => "Edit rules";
    public void Execute() => band.ConditionalFormats = rules;
    public void Undo() => band.ConditionalFormats = _original;
}
