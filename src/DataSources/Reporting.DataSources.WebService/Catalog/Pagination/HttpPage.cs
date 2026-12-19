namespace Reporting.DataSources.WebService;

internal sealed record HttpPage(JsonTable Table, int Count, string? Continuation);
