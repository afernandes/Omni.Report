using Reporting.Common;

namespace Reporting.Layout.Internal;

internal sealed record PackageManifest(
    string Format, int Version, string Name, int PageCount,
    EquatableArray<PaginationDiagnostic> Diagnostics, string IndexHash, string SectionsHash);
