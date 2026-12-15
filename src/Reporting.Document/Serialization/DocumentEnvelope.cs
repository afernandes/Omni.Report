using Reporting.Common;

namespace Reporting.Layout.Internal;

internal sealed record DocumentEnvelope(
    string Format,
    int Version,
    string Name,
    int PageCount,
    EquatableArray<RenderedPage> Pages,
    EquatableArray<PaginationDiagnostic> Diagnostics);
