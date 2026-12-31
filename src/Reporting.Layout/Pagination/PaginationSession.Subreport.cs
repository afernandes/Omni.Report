using Reporting.Common;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Layout.Primitives;
using Reporting.Paper;
using Reporting.Rendering;

namespace Reporting.Layout.Pagination;

internal sealed partial class PaginationSession
{
    /// <summary>How deep nested subreports may go before we stop recursing — guards a report that
    /// references itself (directly or via a cycle in the resolver).</summary>
    private const int MaxSubreportDepth = 4;
    private readonly Dictionary<ReportDefinition, ReportDefinition> _localizedChildren = new(ReferenceEqualityComparer.Instance);

    /// <summary>Renders a <see cref="SubreportElement"/> by paginating the referenced child report
    /// as a single continuous page at the subreport's width, then offsetting + clipping the child's
    /// primitives into the element's bounds. Child parameters come from the element's bindings
    /// (evaluated in the parent context); the child shares the parent's data sources.</summary>
    private IReadOnlyList<LayoutPrimitive> RenderSubreport(
        SubreportElement sub, Rectangle bounds, IReportExpressionContext parentCtx,
        PaginationRequest request, ITextMeasurer measurer)
    {
        // Resolve the child: inline definition wins; otherwise resolve the id via the host.
        var childDef = sub.InlineDefinition
            ?? (sub.ReportId is { Length: > 0 } id ? ResolveSubreport(id, request) : null);
        if (childDef is null || request.SubreportDepth >= MaxSubreportDepth)
        {
            return [];
        }

        if (request.Language is { } language)
        {
            if (!_localizedChildren.TryGetValue(childDef, out var translated))
                _localizedChildren[childDef] = translated = childDef.Localize(language);
            childDef = translated;
        }

        // Child parameters: inherit the parent's, then apply the bindings. Each binding expression
        // is evaluated in the PARENT context so {Fields.x}/{Parameters.y} resolve against the row
        // that owns the subreport.
        var childParams = new Dictionary<string, object?>(request.Parameters);
        foreach (var binding in sub.ParameterBindings)
        {
            childParams[binding.Key] = SafeEval(binding.Value, parentCtx);
        }

        // Lay the child out as one continuous page at the subreport's width (zero margins) so its
        // bands flow inside the element box; we then translate + clip the result into place.
        var childRequest = new PaginationRequest
        {
            Definition = childDef with { PageSetup = new PageSetup(new PaperSize("Subreport", bounds.Width, Unit.Zero)) },
            Language = request.Language,
            StrictBarcodes = request.StrictBarcodes,
            DataSources = request.DataSources,
            Parameters = childParams,
            Measurer = measurer,
            Functions = request.Functions,
            CodeFunctionResolver = request.CodeFunctionResolver,
            SubreportResolver = request.SubreportResolver,
            MapTileResolver = request.MapTileResolver,
            SubreportDepth = request.SubreportDepth + 1,
        };

        // The child consumes the execution snapshot directly. No provider I/O or blocking async wait occurs here.
        var childPaginator = new PaginationSession(_compiler, _functions, _mapShapes) { _budget = _budget, DigitalLink = DigitalLink };
        childPaginator.ValidateLayoutExpressions(childRequest, _cancellationToken);
        foreach (var resolved in _resolvedSubreports) childPaginator._resolvedSubreports[resolved.Key] = resolved.Value;
        var child = childPaginator.ExecutePrepared(childRequest, _preparedSources, _cancellationToken);
        foreach (var diagnostic in child.Diagnostics)
        {
            if (IsBarcodeDiagnostic(diagnostic))
            {
                RecordDiagnostic(diagnostic);
            }
        }
        if (child.Pages.Count == 0)
        {
            return [];
        }

        var result = new List<LayoutPrimitive>();
        foreach (var prim in child.Pages[0].Primitives)
        {
            var moved = TranslatePrimitive(prim, bounds.X, bounds.Y);
            // Vertical clip: drop primitives that start beyond the element's bottom edge.
            if (moved.Bounds.Y >= bounds.Bottom)
            {
                continue;
            }
            result.Add(moved);
        }
        return result;
    }

    private object? SafeEval(string expression, IReportExpressionContext ctx)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return null;
        }
        try
        {
            return _evaluator.Evaluate(expression, ctx);
        }
        // A bad binding expression shouldn't blow up the whole report — the child just sees null. Filtered by
        // type so a genuine defect still surfaces instead of silently passing null down to the subreport.
        catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException)
        {
            return null;
        }
    }

    /// <summary>Returns a copy of <paramref name="p"/> translated by (dx, dy). Handles the extra
    /// coordinate-bearing primitives (line endpoints, polygon vertices) in addition to Bounds.</summary>
    private static LayoutPrimitive TranslatePrimitive(LayoutPrimitive p, Unit dx, Unit dy)
    {
        var b = p.Bounds;
        var moved = new Rectangle(b.X + dx, b.Y + dy, b.Width, b.Height);
        // A container-rectangle clip inside the child report is in the child's local coords — translate it too,
        // or it would cut the wrong region once the subreport is placed into the parent.
        var movedClip = p.ClipBounds is { } cb
            ? new Rectangle(cb.X + dx, cb.Y + dy, cb.Width, cb.Height)
            : (Rectangle?)null;
        return p switch
        {
            DrawLinePrimitive ln => ln with
            {
                Bounds = moved,
                ClipBounds = movedClip,
                From = new Point(ln.From.X + dx, ln.From.Y + dy),
                To = new Point(ln.To.X + dx, ln.To.Y + dy),
            },
            DrawPolygonPrimitive pg => pg with
            {
                Bounds = moved,
                ClipBounds = movedClip,
                Points = new EquatableArray<Point>(pg.Points.Select(pt => new Point(pt.X + dx, pt.Y + dy)).ToArray()),
            },
            _ => p with { Bounds = moved, ClipBounds = movedClip },
        };
    }
}
