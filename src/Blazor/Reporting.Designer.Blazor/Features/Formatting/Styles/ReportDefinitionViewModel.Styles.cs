using Reporting.Common;
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Elements;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed partial class ReportDefinitionViewModel
{
    internal IDesignerCommand StyleCommand(ReportDefinition updated)
    {
        const string label = "Edit named styles";
        List<IDesignerCommand> edits =
        [
            new ChangePropertyCommand<EquatableDictionary<string, Style>>(label, () => NamedStyles,
                value => { NamedStyles = value; RaiseChanged(); }, updated.NamedStyles)
        ];
        var draft = FromDefinition(updated);
        static (DesignerBandKind, string?) BandKey(BandViewModel band) =>
            (band.Kind, band.Kind is DesignerBandKind.GroupHeader or DesignerBandKind.GroupFooter ? band.GroupName : null);

        var byBand = draft.Bands.ToLookup(BandKey);
        foreach (var group in Bands.GroupBy(BandKey))
        {
            foreach (var (band, next) in group.Zip(byBand[group.Key]))
            {
                if (!band.ConditionalFormats.Equals(next.ConditionalFormats))
                {
                    edits.Add(new BandRulesCommand(band, next.ConditionalFormats));
                }
            }
        }

        var targets = draft.AllElements().ToDictionary(item => item.Id);
        foreach (var item in AllElements())
        {
            if (!targets.TryGetValue(item.Id, out var next))
                continue;

            var before = item.ToElement();
            var after = next.ToElement();
            if (before is TablixElement table && after is TablixElement changed && !table.Cells.Equals(changed.Cells)
                || before is TextBoxElement text && after is TextBoxElement rich &&
                    (!text.TextRuns.Equals(rich.TextRuns) || !text.Paragraphs.Equals(rich.Paragraphs)))
            {
                edits.Add(new ElementSnapshotCommand(item, before, after));
                continue;
            }

            // Preserve child view models and rule identities referenced by earlier undo commands.
            if (before.Style != after.Style)
            {
                edits.Add(new ChangePropertyCommand<Style>(label, () => item.LocalStyle,
                    value => item.LocalStyle = value, after.Style));
            }
            foreach (var (rule, target) in item.ConditionalFormats.Zip(next.ConditionalFormats))
            {
                if (rule.Declaration != target.Declaration)
                {
                    edits.Add(new ChangePropertyCommand<Style>(label, () => rule.Declaration,
                        value => rule.Declaration = value, target.Declaration));
                }
            }
        }
        return new CompositeCommand(label, edits);
    }
}
