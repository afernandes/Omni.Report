using FluentAssertions;
using Reporting.Bands;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Parameters;
using Xunit;

namespace Reporting.CodeFirst.Tests;

/// <summary>
/// Coverage for the CodeFirst fluent API surface added for RDL Phase 1 compatibility:
/// element-level <see cref="ReportElement.Bookmark"/>/<see cref="ReportElement.DocumentMapLabel"/>/
/// <see cref="ReportElement.Action"/>/<see cref="ReportElement.ToggleItemId"/>, band-level
/// PageBreak, Detail-level Filter/Sort/NoRowsMessage/PageBreak, DataSource-level
/// CalculatedField/Filter/Sort, Group-level Filter/Sort/Variables/PageBreak. Each test
/// proves that calling the fluent helper produces a <see cref="ReportDefinition"/> whose
/// model carries the expected RDL field — proving the code-first API can express every
/// runtime feature surfaced by the Designer.
/// </summary>
public sealed record Pedido(int Id, string Cliente, decimal Total);
