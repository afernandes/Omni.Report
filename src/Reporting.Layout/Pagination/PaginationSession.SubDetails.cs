using Reporting.Elements;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Internal;
using Reporting.Rendering;

namespace Reporting.Layout.Pagination;

internal sealed partial class PaginationSession
{
    /// <summary>Emits one or more sub-detail bands after the parent Detail. Each sub-detail
    /// resolves its <c>DataMember</c> first as a relation declared on the parent's source
    /// (master-detail by name), then falls back to a registered data source. Header runs once
    /// before the first child row, the sub-detail's elements once per child, footer once after.</summary>
    private void EmitSubDetails(
        Reporting.Common.EquatableArray<Reporting.Bands.SubDetailBand> subDetails,
        IReadOnlyDictionary<string, IReadOnlyList<KeyValuePair<string, object?>>>? sourceRows,
        Reporting.Data.DataSourceDefinition? primaryDef,
        IReadOnlyDictionary<string, List<IReadOnlyList<KeyValuePair<string, object?>>>> allSources,
        BandEmitter emitter,
        ReportExpressionContext ctx,
        ReportDefinition def,
        string? primarySourceName,
        IReadOnlyList<KeyValuePair<string, object?>> parentRow)
    {
        foreach (var sub in subDetails)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!sub.Visible && !sub.PropertyExpressions.ContainsKey(nameof(IBand.Visible))) continue;

            // Resolve sub-detail rows: relation first, then plain source.
            string? childSourceName = null;
            string? childFieldName = null;
            string? parentFieldName = null;
            if (primaryDef is not null)
            {
                foreach (var r in primaryDef.Relations)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    if (string.Equals(r.Name, sub.DataMember, StringComparison.Ordinal))
                    {
                        childSourceName = r.ChildSource;
                        childFieldName = r.ChildField;
                        parentFieldName = r.ParentField;
                        break;
                    }
                }
            }
            if (childSourceName is null && allSources.ContainsKey(sub.DataMember))
            {
                childSourceName = sub.DataMember;
            }
            if (childSourceName is null || !allSources.TryGetValue(childSourceName, out var allChildRows))
            {
                continue; // unknown data member — nothing to iterate
            }

            // Filter children when this is a relation-bound sub-band.
            List<IReadOnlyList<KeyValuePair<string, object?>>> matchedChildren;
            if (parentFieldName is not null && childFieldName is not null)
            {
                var parentKey = ValueOf(parentRow, parentFieldName);
                matchedChildren = new List<IReadOnlyList<KeyValuePair<string, object?>>>(allChildRows.Count);
                foreach (var row in allChildRows)
                {
                    _cancellationToken.ThrowIfCancellationRequested();
                    if (KeysMatch(parentKey, ValueOf(row, childFieldName))) matchedChildren.Add(row);
                }
            }
            else
            {
                matchedChildren = new List<IReadOnlyList<KeyValuePair<string, object?>>>(allChildRows);
            }

            var filtered = ApplyFilterAndSort(matchedChildren.Select(row => new IterationRow(row)).ToList(),
                sub.FilterExpression, sub.SortExpressions, ctx, childSourceName);
            matchedChildren = filtered.Select(row => row.Fields).ToList();
            ctx.SetCurrentRowNoSnapshot(parentRow);
            if (matchedChildren.Count == 0 && !string.IsNullOrWhiteSpace(sub.NoRowsMessage))
            {
                var empty = new DetailBand(sub.Height, new Reporting.Common.EquatableArray<ReportElement>([
                    new TextBoxElement { Bounds = new Rectangle(Unit.Zero, Unit.Zero, def.PageSetup.ContentWidth, sub.Height), Expression = sub.NoRowsMessage }]));
                emitter.EmitWhole(empty);
            }
            if (matchedChildren.Count == 0 && !sub.PrintIfEmpty) continue;

            // Header (renders once before child rows).
            if (sub.Header is { } header && IsBandVisible(header, ctx))
            {
                emitter.EmitWhole(header);
            }

            // For each child row: set source context + live Fields + render the sub-detail
            // elements via a transient DetailBand (BandRenderer's existing path).
            var childDefinition = def.DataSources.FirstOrDefault(source => source.Name == childSourceName);
            var transient = new DetailBand(sub.Height, sub.Elements, sub.Visible, sub.PropertyExpressions, BackgroundColor: sub.BackgroundColor, ConditionalFormats: sub.ConditionalFormats);
            var calculatedRows = sub.Footer is not null && childDefinition?.CalculatedFields.Count > 0
                ? new List<IReadOnlyList<KeyValuePair<string, object?>>>() : null;
            foreach (var childRow in matchedChildren)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                ctx.SetCurrentRowNoSnapshot(childRow);
                ctx.SetSourceCurrentRow(childSourceName, childRow);
                if (childDefinition is not null) BindCalculatedFields(ctx, childDefinition);
                calculatedRows?.Add(childRow.Concat(childDefinition!.CalculatedFields.Select(field =>
                    new KeyValuePair<string, object?>(field.Name, ctx.Fields[field.Name]))).ToArray());
                if (!IsBandVisible(transient, ctx)) continue;
                // Parent stays available via Fields.<Parent>.X (already published).
                emitter.EmitWhole(transient);
            }

            // Restore parent row before rendering footer so its expressions see parent data.
            ctx.SetCurrentRowNoSnapshot(parentRow);
            if (primarySourceName is not null) ctx.SetSourceCurrentRow(primarySourceName, parentRow);

            if (primaryDef is not null) BindCalculatedFields(ctx, primaryDef);

            // Footer (renders once after child rows).
            if (sub.Footer is { } footer)
            {
                using var items = ctx.UseItemScope(sub.Name, calculatedRows ?? matchedChildren);
                if (IsBandVisible(footer, ctx)) emitter.EmitWhole(footer);
            }
        }
    }
}
