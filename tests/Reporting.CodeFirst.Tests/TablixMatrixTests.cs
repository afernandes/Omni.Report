using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed record VendaRegional(string Regiao, string Mes, decimal Total);

public sealed record VendaDetalhada(string Regiao, string Cidade, string Mes, decimal Total);

public sealed record VendaUF(string Regiao, string Estado, string Cidade, string Mes, decimal Total);

/// <summary>
/// Covers the Tablix <b>matrix/crosstab</b> path: a row group × column group with a summed body
/// cell, proving the renderer pivots the data (not just a flat table) — code-first
/// (<see cref="TablixBuilder.RowGroup"/>/<see cref="TablixBuilder.ColumnGroup"/>/<see cref="TablixBuilder.Cell"/>).
/// </summary>
public class TablixMatrixTests
{
    private static readonly VendaRegional[] Rows =
    [
        new("Sul",   "Jan", 100m),
        new("Sul",   "Fev", 200m),
        new("Norte", "Jan",  50m),
        new("Norte", "Fev",  70m),
        new("Sul",   "Jan",  25m), // second Sul/Jan → the cell must sum to 125
    ];

    [Fact]
    public async Task Matrix_crosstabs_rows_by_columns_and_sums_the_intersection()
    {
        var report = ReportBuilder.Create("Crosstab")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", Rows)
            .ReportHeader(h => h.Height(60)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total"))
                .At(0, 0).Size(150, 40))
            .Build();

        var prims = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives).ToList();
        var texts = prims.OfType<DrawTextPrimitive>().Select(t => t.Text).ToList();

        // Corner + distinct column values (months) + distinct row values (regions).
        texts.Should().Contain("Região");
        texts.Should().Contain("Jan");
        texts.Should().Contain("Fev");
        texts.Should().Contain("Sul");
        texts.Should().Contain("Norte");

        // Intersections are summed: Sul/Jan = 100 + 25 = 125; Norte/Fev = 70.
        texts.Should().Contain(t => t.Contains("125"), "Sul×Jan sums the two matching rows");
        texts.Should().Contain(t => t.Contains("70"), "Norte×Fev");
    }

    [Fact]
    public async Task Matrix_body_value_cells_honour_the_cell_style()
    {
        // The matrix renderer used to paint body values with a hardcoded colour/font, ignoring the cell style.
        var report = ReportBuilder.Create("Crosstab")
            .DataSource("Vendas", Rows)
            .ReportHeader(h => h.Height(60)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total", s => s with
                    {
                        ForeColor = Color.FromRgb(220, 38, 38),
                        HorizontalAlignment = HorizontalAlignment.Right,
                    }))
                .At(0, 0).Size(150, 40))
            .Build();

        var value = (await report.PaginateAsync()).Pages
            .SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>()
            .First(t => t.Text.Contains("125")); // Sul×Jan body value
        value.Style.ForeColor.Should().Be(Color.FromRgb(220, 38, 38), "the value cell honours the cell ForeColor");
        value.Style.HorizontalAlignment.Should().Be(HorizontalAlignment.Right, "and its alignment");
    }

    [Fact]
    public async Task Matrix_value_cells_render_the_template_background_fill()
    {
        // The cell template's BackgroundColor used to be ignored on value cells (only ForeColor/Font/alignment applied).
        var fill = Color.FromRgb(254, 243, 199); // amber-100 background
        var report = ReportBuilder.Create("Crosstab")
            .DataSource("Vendas", Rows)
            .ReportHeader(h => h.Height(60)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total", s => s with { BackgroundColor = fill }))
                .At(0, 0).Size(150, 40))
            .Build();

        var prims = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives).ToList();
        prims.OfType<DrawRectanglePrimitive>()
            .Where(r => r.Fill is { } b && b.Color == fill)
            .Should().NotBeEmpty("each value cell fills with the body template's BackgroundColor");
    }

    [Fact]
    public async Task Matrix_cell_conditional_format_colours_by_the_cell_aggregate()
    {
        // CF on the body cell evaluates PER intersection against its aggregate, exposed as `Value`.
        VendaRegional[] rows =
        [
            new("Sul",   "Jan", 100m),
            new("Norte", "Jan", -40m), // negative intersection → matches Value < 0
        ];
        var red = Color.FromRgb(220, 38, 38);
        var report = ReportBuilder.Create("Crosstab CF")
            .DataSource("Vendas", rows)
            .ReportHeader(h => h.Height(60)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total")
                    .CellConditionalFormat("Value < 0", Style.Default with { ForeColor = red }))
                .At(0, 0).Size(150, 40))
            .Build();

        var texts = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().ToList();
        texts.First(t => t.Text.Contains("40")).Style.ForeColor.Should().Be(red, "the -40 cell matches Value < 0");
        texts.First(t => t.Text.Contains("100")).Style.ForeColor.Should().NotBe(red, "the +100 cell does not");
    }

    [Fact]
    public async Task Matrix_cell_conditional_format_fills_only_matching_cells_as_a_heat_map()
    {
        VendaRegional[] rows =
        [
            new("Sul",   "Jan", 500m), // >= 100 → amber
            new("Norte", "Jan",  10m), // < 100 → no fill
        ];
        var amber = Color.FromRgb(254, 243, 199);
        var report = ReportBuilder.Create("Heatmap")
            .DataSource("Vendas", rows)
            .ReportHeader(h => h.Height(60)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("R")
                    .Cell("Fields.Total")
                    .CellConditionalFormat("Value >= 100", Style.Default with { BackgroundColor = amber }))
                .At(0, 0).Size(150, 40))
            .Build();

        var prims = (await report.PaginateAsync()).Pages.SelectMany(p => p.Primitives).ToList();
        prims.OfType<DrawRectanglePrimitive>()
            .Where(r => r.Fill is { } b && b.Color == amber)
            .Should().HaveCount(1, "only the >=100 cell (Sul/Jan=500) fills amber — the 10 cell does not");
    }

    [Fact]
    public async Task Nested_row_groups_render_both_levels_and_sum_each_leaf()
    {
        VendaDetalhada[] rows =
        [
            new("Sul",   "Porto Alegre", "Jan", 100m),
            new("Sul",   "Curitiba",     "Jan",  40m),
            new("Sul",   "Porto Alegre", "Fev",  60m),
            new("Norte", "Manaus",       "Jan",  30m),
        ];

        var report = ReportBuilder.Create("NestedCrosstab")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", rows)
            .ReportHeader(h => h.Height(70)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .RowGroup("Fields.Cidade")   // nested under região
                    .ColumnGroup("Fields.Mes")
                    .Corner("Local")
                    .Cell("Fields.Total"))
                .At(0, 0).Size(170, 55))
            .Build();

        var texts = (await report.PaginateAsync()).Pages
            .SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().Select(t => t.Text).ToList();

        // Both group levels surface as headers (outer once, inner per city).
        texts.Should().Contain("Sul").And.Contain("Norte");
        texts.Should().Contain("Porto Alegre").And.Contain("Curitiba").And.Contain("Manaus");
        texts.Should().Contain("Jan").And.Contain("Fev");

        // Leaf intersections sum independently within the nested path.
        texts.Should().Contain(t => t.Contains("100"), "Sul→Porto Alegre→Jan");
        texts.Should().Contain(t => t.Contains("40"), "Sul→Curitiba→Jan");
    }

    [Fact]
    public async Task Row_subtotals_emit_group_totals_and_a_grand_total()
    {
        VendaDetalhada[] rows =
        [
            new("Sul",   "Porto Alegre", "Jan", 100m),
            new("Sul",   "Curitiba",     "Jan",  40m),
            new("Sul",   "Porto Alegre", "Fev",  60m),
            new("Norte", "Manaus",       "Jan",  30m),
        ];

        Report Build(bool subtotals) => ReportBuilder.Create("Subtotais")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", rows)
            .ReportHeader(h => h.Height(90)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .RowGroup("Fields.Cidade")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Local")
                    .Cell("Fields.Total")
                    .RowSubtotals(subtotals))
                .At(0, 0).Size(170, 80))
            .Build();

        // Without subtotals there are no total rows.
        var plain = await TextsOf(Build(false));
        plain.Should().NotContain(t => t.Contains("Total geral"));

        var withTotals = await TextsOf(Build(true));
        withTotals.Should().Contain("Total Sul").And.Contain("Total Norte").And.Contain("Total geral");
        // Sul subtotal: Jan = 100 + 40 = 140; grand total Jan = 140 + 30 = 170.
        withTotals.Should().Contain(t => t.Contains("140"), "Sul subtotal sums its cities for Jan");
        withTotals.Should().Contain(t => t.Contains("170"), "grand total sums all regions for Jan");
    }

    [Fact]
    public async Task Row_subtotals_with_a_single_level_emit_only_the_grand_total()
    {
        var report = ReportBuilder.Create("GrandOnly")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", Rows) // single row level (Regiao)
            .ReportHeader(h => h.Height(70)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total")
                    .RowSubtotals())
                .At(0, 0).Size(150, 60))
            .Build();

        var texts = await TextsOf(report);
        // No inner group to subtotal → only the grand total fires (guard nRowLevels >= 2).
        texts.Should().Contain("Total geral");
        texts.Should().NotContain("Total Sul").And.NotContain("Total Norte");
        // Grand total Jan = Sul(100+25) + Norte(50) = 175.
        texts.Should().Contain(t => t.Contains("175"), "grand total sums every region for Jan");
    }

    [Fact]
    public async Task Row_subtotals_nest_for_three_levels_inner_before_outer()
    {
        VendaUF[] rows =
        [
            new("Sul",   "RS", "Porto Alegre", "Jan", 100m),
            new("Sul",   "RS", "Caxias",       "Jan",  20m),
            new("Sul",   "PR", "Curitiba",     "Jan",  40m),
            new("Norte", "AM", "Manaus",       "Jan",  30m),
        ];

        var report = ReportBuilder.Create("ThreeLevel")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", rows)
            .ReportHeader(h => h.Height(130)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .RowGroup("Fields.Estado")
                    .RowGroup("Fields.Cidade")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Local")
                    .Cell("Fields.Total")
                    .RowSubtotals())
                .At(0, 0).Size(170, 120))
            .Build();

        var texts = await TextsOf(report);
        // Subtotals at both outer levels (Estado, Regiao) + grand total.
        texts.Should().Contain("Total RS").And.Contain("Total PR")
             .And.Contain("Total Sul").And.Contain("Total geral");
        // RS = 100+20 = 120; Sul = 120+40 = 160; grand = 160+30 = 190.
        texts.Should().Contain(t => t.Contains("120")).And.Contain(t => t.Contains("160")).And.Contain(t => t.Contains("190"));
        // Inner subtotal (Estado) renders before the outer one (Regiao).
        texts.IndexOf("Total RS").Should().BeLessThan(texts.IndexOf("Total Sul"));
    }

    public sealed record VendaAnoMes(string Regiao, string Ano, string Mes, decimal Total);

    [Fact]
    public async Task Column_subtotals_emit_per_group_and_grand_total_columns()
    {
        VendaAnoMes[] rows =
        [
            new("Sul",   "2023", "Jan", 100m),
            new("Sul",   "2023", "Fev",  40m),
            new("Sul",   "2024", "Jan",  60m),
            new("Norte", "2023", "Jan",  30m),
        ];

        Report Build(bool colSub) => ReportBuilder.Create("ColSub")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", rows)
            .ReportHeader(h => h.Height(90)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Ano")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total")
                    .ColumnSubtotals(colSub))
                .At(0, 0).Size(180, 80))
            .Build();

        // Without column subtotals, no total columns are added.
        var plain = await TextsOf(Build(false));
        plain.Should().NotContain(t => t.Contains("Total geral"));

        var withTotals = await TextsOf(Build(true));
        // Subtotal column header per outer (Ano) block + a grand-total column header.
        withTotals.Should().Contain("Total 2023").And.Contain("Total 2024").And.Contain("Total geral");
        // Sul: 2023 subtotal = 100 + 40 = 140; grand = 140 + 60 = 200.
        withTotals.Should().Contain(t => t.Contains("140"), "Sul 2023 subtotal sums its months");
        withTotals.Should().Contain(t => t.Contains("200"), "Sul grand total sums all years");
    }

    [Fact]
    public async Task Custom_total_labels_replace_the_defaults()
    {
        var report = ReportBuilder.Create("Labels")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", Rows)
            .ReportHeader(h => h.Height(80)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total")
                    .RowSubtotals()
                    .TotalLabels(subtotal: "Soma {0}", grandTotal: "Geral"))
                .At(0, 0).Size(150, 70))
            .Build();

        var texts = await TextsOf(report);
        texts.Should().Contain("Geral").And.NotContain("Total geral");
    }

    [Fact]
    public async Task Malformed_subtotal_label_does_not_crash_the_render()
    {
        // A bad format template ("Total {1}") must not abort rendering — it falls back to the raw template.
        var report = ReportBuilder.Create("BadLabel")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", Rows)
            .ReportHeader(h => h.Height(70)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao")
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total")
                    .RowSubtotals()
                    .TotalLabels(subtotal: "Total {1}")) // {1} is out of range → would throw if unguarded
                .At(0, 0).Size(150, 60))
            .Build();

        var act = async () => await TextsOf(report);
        await act.Should().NotThrowAsync();
    }

    private static Report SortedMatrix(string? sort, bool descending) =>
        ReportBuilder.Create("Sorted")
            .Page(p => p.A4().Portrait().Margins(10))
            .DataSource("Vendas", Rows) // data order encounters "Sul" before "Norte"
            .ReportHeader(h => h.Height(60)
                .Tablix(t => t
                    .RowGroup("Fields.Regiao", sort, descending)
                    .ColumnGroup("Fields.Mes")
                    .Corner("Região")
                    .Cell("Fields.Total"))
                .At(0, 0).Size(150, 40))
            .Build();

    private static async Task<List<string>> TextsOf(Report report) =>
        (await report.PaginateAsync()).Pages
            .SelectMany(p => p.Primitives).OfType<DrawTextPrimitive>().Select(t => t.Text).ToList();

    [Fact]
    public async Task Row_group_SortExpression_orders_group_instances_ascending()
    {
        // Without a sort the groups keep data order (Sul encountered first)…
        var unsorted = await TextsOf(SortedMatrix(null, false));
        unsorted.IndexOf("Sul").Should().BeLessThan(unsorted.IndexOf("Norte"));

        // …with an ascending SortExpression the instances sort by region (Norte before Sul).
        var sorted = await TextsOf(SortedMatrix("Fields.Regiao", false));
        sorted.IndexOf("Norte").Should().BeGreaterThanOrEqualTo(0);
        sorted.IndexOf("Norte").Should().BeLessThan(sorted.IndexOf("Sul"));
    }

    [Fact]
    public async Task Row_group_SortExpression_descending_reverses_order()
    {
        var desc = await TextsOf(SortedMatrix("Fields.Regiao", true));
        desc.IndexOf("Sul").Should().BeLessThan(desc.IndexOf("Norte"), "descending puts Sul before Norte");
    }
}
