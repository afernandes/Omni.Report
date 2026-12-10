using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;
using Xunit;
using SampleVenda = Reporting.Samples.CodeFirst.Data.Venda;

namespace Reporting.CodeFirst.Tests;

public class SamplesIntegrationTests
{
    [Fact]
    public async Task PaginateAsync_FieldOutsideLabel_ClipsAtCellBoundaryAndKeepsPageHeaderFullWidth()
    {
        var report = ReportBuilder.Create("Label overflow")
            .Page(p => p.A4().Margins(10).Columns(2).Labels(42, 3))
            .PageHeader(b => b.Height(8).Label("Page heading").At(0, 0).Size(180, 7))
            .Detail(b => b.Label("Oversized field").At(80, 39).Size(60, 12))
            .Build();
        var rendered = await report.PaginateAsync();
        var text = Assert.Single(rendered.Pages).Primitives.OfType<DrawTextPrimitive>().ToArray();
        var heading = Assert.Single(text, p => p.Text == "Page heading");
        Assert.Null(heading.ClipBounds);
        var clip = Assert.Single(text, p => p.Text == "Oversized field").ClipBounds;
        Assert.NotNull(clip);
        Assert.Equal(report.Definition.PageSetup.GetColumnWidth(), clip.Value.Width);
        Assert.Equal(report.Definition.PageSetup.Labels!.Height, clip.Value.Height);
    }

    [Fact]
    public async Task PaginateAsync_ExactLabelFit_OnlyReservesGapsBetweenRecordsInTheSameColumn()
    {
        var report = ReportBuilder.Create("Small labels")
            .Page(p => p.CustomPaper("Stock", 50.8, 50.8).Margins(0).Columns(2, spacingMm: 0)
                .Labels(heightMm: 20.32, rowSpacingMm: 10.16))
            .DataSource("Items", Enumerable.Range(1, 5).Select(i => new { Id = i }))
            .DetailDataSet("Items")
            .Detail(d => d.Text("{Fields.Id}").At(0, 0).Size(12, 6))
            .Build();
        var pages = (await report.PaginateAsync()).Pages;
        Assert.Equal(2, pages.Count);
        var first = pages[0].Primitives.OfType<DrawTextPrimitive>().ToArray();
        Assert.Equal(["1", "2", "3", "4"], first.Select(p => p.Text).ToArray());
        Assert.Equal([0, 1200, 0, 1200], first.Select(p => p.Bounds.Y.Mils).ToArray());
        Assert.Equal([0, 0, 1000, 1000], first.Select(p => p.Bounds.X.Mils).ToArray());
        Assert.Equal(0, Assert.Single(pages[1].Primitives.OfType<DrawTextPrimitive>()).Bounds.Y.Mils);
    }

    [Fact]
    public async Task PaginateAsync_InventoryLabels_FillsEachColumnBeforeStartingTheNextPage()
    {
        var report = Sample27_InventoryLabels.Build();
        var rendered = await report.PaginateAsync();
        var frameId = report.Definition.Detail.Elements.OfType<RectangleElement>().Single().Id;

        Assert.Equal(2, rendered.Pages.Count);
        for (int pageIndex = 0; pageIndex < rendered.Pages.Count; pageIndex++)
        {
            var labels = rendered.Pages[pageIndex].Primitives.OfType<DrawTextPrimitive>()
                .Where(text => text.Text.StartsWith("Label ", StringComparison.Ordinal)).ToArray();
            Assert.Equal(pageIndex == 0 ? 12 : 8, labels.Length);
            var frames = rendered.Pages[pageIndex].Primitives.OfType<DrawRectanglePrimitive>()
                .Where(frame => frame.SourceElementId == frameId).Select(frame => frame.Bounds).ToArray();
            Assert.Equal(labels.Length, frames.Length);
            (frames[6].X - frames[0].Right).ToMm().Should().BeApproximately(5, 0.05);
            (frames[1].Y - frames[0].Bottom).ToMm().Should().BeApproximately(3, 0.05);

            for (int index = 0; index < labels.Length; index++)
            {
                var label = labels[index];
                Assert.Equal($"Label {pageIndex * 12 + index + 1:D3}", label.Text);
                // 12.5 mm margin + 4 mm text inset; the next origin adds 90 mm of stock and a 5 mm gutter.
                label.Bounds.X.ToMm().Should().BeApproximately(index < 6 ? 16.5 : 111.5, 0.1);
                label.Bounds.Y.ToMm().Should().BeApproximately(15.5 + index % 6 * 45, 0.1);
            }
        }
    }

    [Fact]
    public async Task Sample01_paginates_and_renders_to_pdf()
    {
        var report = Sample01_VendasPorCliente.Build();
        var rendered = await report.PaginateAsync();
        rendered.Pages.Should().NotBeEmpty();

        using var ctx = new SkiaRenderingContext();
        RenderedReportPlayer.Play(rendered, ctx);
        var pdf = ctx.ToPdfBytes();
        AssertPdfMagic(pdf);
    }

    [Fact]
    public async Task Sample02_paginates_and_renders_to_pdf()
    {
        var report = Sample02_EspelhoProdutos.Build();
        var rendered = await report.PaginateAsync();
        rendered.Pages.Should().NotBeEmpty();

        using var ctx = new SkiaRenderingContext();
        RenderedReportPlayer.Play(rendered, ctx);
        AssertPdfMagic(ctx.ToPdfBytes());
    }

    [Fact]
    public async Task Sample03_paginates_with_multiple_groups()
    {
        var report = Sample03_RelatorioCaixa.Build();
        var rendered = await report.PaginateAsync();
        rendered.Pages.Should().NotBeEmpty();

        using var ctx = new SkiaRenderingContext();
        RenderedReportPlayer.Play(rendered, ctx);
        AssertPdfMagic(ctx.ToPdfBytes());
    }

    /// <summary>
    /// Paginação de um volume grande (10k linhas) produz múltiplas páginas.
    /// </summary>
    /// <remarks>
    /// Este teste já teve uma asserção de wall-clock (&lt; 2 s) que rodava **apenas fora do CI**, para
    /// escapar da variância dos runners compartilhados. O desenho estava invertido: dispensava o runner
    /// e cobrava o orçamento justamente da máquina do dev, que costuma estar no meio de um build —
    /// resultado, a suíte ficava vermelha localmente e verde no CI, que é o pior dos dois mundos.
    /// Um <c>Stopwatch</c> em volta de uma execução fria também não controla JIT nem warmup, então
    /// nunca mediu o que dizia medir. O orçamento de tempo vive agora onde há instrumentação para ele:
    /// <c>PaginationBenchmarks</c>, em <c>benchmarks/Reporting.Benchmarks</c> (linha de base em
    /// <c>docs/benchmarks.md</c>). Aqui fica a correção, que é determinística.
    /// </remarks>
    [Fact]
    public async Task Sample01_with_10k_rows_paginates_into_multiple_pages()
    {
        var rows = SyntheticVendas(10_000).ToList();
        var report = Sample01_VendasPorCliente.Build(rows);

        var rendered = await report.PaginateAsync();

        rendered.Pages.Count.Should().BeGreaterThan(1);
    }

    private static IEnumerable<SampleVenda> SyntheticVendas(int n)
    {
        var clientes = new[] { "Ana", "Beto", "Carla", "Daniel", "Eva", "Fábio" };
        var produtos = new[] { "Caneta", "Caderno", "Lápis", "Borracha", "Régua" };
        var rnd = new Random(42);
        var raw = new List<SampleVenda>(n);
        for (int i = 0; i < n; i++)
        {
            var cliente = clientes[i % clientes.Length];
            var produto = produtos[rnd.Next(produtos.Length)];
            raw.Add(new SampleVenda(cliente, produto, rnd.Next(1, 20), 1.5m + (decimal)rnd.NextDouble() * 50m,
                new DateTime(2026, 5, 1).AddMinutes(i)));
        }
        // Pre-sort by Cliente so grouping forms contiguous blocks.
        return raw.OrderBy(v => v.Cliente);
    }

    private static void AssertPdfMagic(byte[] pdf)
    {
        pdf.Should().NotBeEmpty();
        System.Text.Encoding.ASCII.GetString(pdf, 0, 5).Should().Be("%PDF-");
    }
}
