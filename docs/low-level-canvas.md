# Canvas low-level (desenho direto)

[Instalação e migração para o Canvas independente](refatoracao-r10a-r10b.md) · [Exemplo Minimal](../samples/Reporting.Samples.Minimal/README.md)

O OmniReport oferece **três níveis de autoria**, do mais alto ao mais baixo:

1. **Designer visual** (`<ReportDesigner />`) — arrasta-e-solta, salva `.repx`.
2. **Code-first fluente** (`ReportBuilder.Create(...)`) — bandas e elementos imutáveis em C#.
3. **Canvas low-level** (`IRenderingContext`) — você fala **direto** com a superfície de
   desenho, posicionando cada primitivo em milímetros. Sem `ReportDefinition`, sem bandas,
   sem paginador.

Este guia cobre o nível 3 — a "saída de emergência" que dá controle pixel-perfect quando o
modelo bandado não encaixa.

Para combinar timbre e texto em cada folha, consulte o [guia de marca-d’água](marca-dagua.md), com exemplos de desenho direto e fluente.

## Quando usar

- **Artefatos sob medida** que não são "relatórios bandados": certificados, crachás,
  etiquetas, rótulos de envio, diplomas, fichas.
- **Layouts computados proceduralmente**: calendários, mapas de assentos, plantas, agendas —
  onde a posição de cada elemento é calculada, e bandas dariam mais trabalho do que ajudam.
- **Embutir renderização** como primitivo dentro de outro renderer (ex.: um serviço de
  etiquetas que emite a arte direto na superfície).

Para relatórios orientados a dados (listas, agrupamentos, totais), continue no code-first ou
no designer — eles existem exatamente para isso.

## Autoria fluente

O namespace `Reporting.Rendering.Fluent` pertence ao projeto `Reporting.Canvas`. Use
`DrawPage` em qualquer `IRenderingContext` para iniciar uma página. Cada comando desenha
ao terminar sua configuração. Assim, uma linha desenhada por último aparece sobre o conteúdo anterior.

```csharp
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;

using var context = new SkiaRenderingContext();
context.DrawPage(PhysicalPageSetup.A4Portrait, page =>
{
    var frame = new Rectangle(20.Mm(), 35.Mm(), 170.Mm(), 20.Mm());
    var style = new TextStyle(new Font("Arial", 18, FontStyle.Bold), Color.Black);
    var titleSize = page.MeasureText("Certificate", style);
    var titleX = (page.Setup.PageWidth - titleSize.Width) / 2;

    page.Rectangle(box => box.Bounds(frame).Stroke(PenStyle.Default));
    page.Clip(frame, clipped =>
    {
        clipped.Text("Certificate", text => text.At(titleX, 40.Mm()).Size(titleSize).Style(style));
    });
    page.Context.DrawLine(new Point(30.Mm(), 60.Mm()), new Point(180.Mm(), 60.Mm()), PenStyle.Default);
});
File.WriteAllBytes("certificate.png", context.GetPagePng(0));
```

| Operação | Como usar |
|---|---|
| Posicionar e dimensionar | `At(x, y)` e `Size(width, height)` recebem números em milímetros ou valores `Unit`. Também aceitam `Point` e `Size`. Use `Bounds(rectangle)` para reaproveitar uma caixa completa. |
| Escrever e medir | `Text` aceita `Style`, `Font` (tamanho em pontos), `Color`, `Center` e `AlignRight`. `MeasureText` usa o próprio contexto e aceita uma largura máxima para quebra de linha. |
| Desenhar linhas e formas | Em `Line`, defina `From` e `To`. Em `Rectangle` e `Ellipse`, escolha o contorno com `Stroke` e o preenchimento com `Fill`. |
| Inserir imagens e caminhos | `Image` aceita os bytes da imagem e `Sizing`, com `Fit` como padrão. `Path` recebe o `IPathBuilder` existente para desenhar segmentos, curvas e arcos. |
| Recortar | `Clip` limita o desenho às coordenadas absolutas do retângulo. O raio opcional arredonda os cantos. Os escopos podem ser aninhados nos destinos com suporte a recorte. |

`page.Context` é o contexto original e pode ser passado a uma rotina de desenho existente.
Use-o durante a execução síncrona do callback. Deixe `DrawPage` abrir e encerrar a página
e mantenha o descarte do contexto no chamador. Se o desenho lançar uma exceção, os escopos
de recorte são restaurados e a página é encerrada com os comandos já emitidos.

### Reutilizar colunas e estilos

Quando vários textos compartilham as mesmas bordas horizontais, defina uma `CanvasColumn`
com a posição da borda esquerda e a posição da borda direita na página. Por exemplo,
uma coluna que vai de 120 a 150 mm tem 30 mm de largura. Em cada chamada, `At(y, height)`
forma um retângulo com o Y e a altura fornecidos. As medidas podem ser números em milímetros
ou valores de `Unit`, como o resultado de um cálculo com as margens da página.

```csharp
var amount = new CanvasColumn(leftMm: 120, rightMm: 150);
var numberStyle = new TextStyle(new Font("Arial", 10), Color.Black, HorizontalAlignment.Right);
var totalStyle = numberStyle.WithFont(new Font("Arial", 10, FontStyle.Bold));

context.DrawPage(PhysicalPageSetup.A4Portrait, page =>
{
    page.Text("125.00", amount.At(yMm: 45, heightMm: 8), numberStyle);
    page.Text("250.00", amount.At(yMm: 53, heightMm: 8), numberStyle);
    page.Text("375.00", amount.At(yMm: 65, heightMm: 8), totalStyle);
});
```

A sobrecarga `page.Text(text, bounds, style)` desenha imediatamente com o `TextStyle`
fornecido. No certificado do exemplo 05, o nome e o cargo usam as bordas da respectiva
linha de assinatura. Na fatura, o cabeçalho, os itens e o total usam as mesmas colunas,
e o laço que percorre os itens controla o avanço vertical. [Código do exemplo 05](../samples/Reporting.Samples.CodeFirst/Reports/Sample05_CanvasLowLevel.cs)

## O contrato

Tudo passa por três interfaces pequenas em `Reporting.Rendering`:

```csharp
public interface IRenderingContext : IDisposable
{
    void BeginPage(PhysicalPageSetup pageSetup);
    void EndPage();

    void DrawText(string text, Rectangle bounds, TextStyle style);
    void DrawLine(Point from, Point to, PenStyle pen);
    void DrawRectangle(Rectangle bounds, PenStyle? pen, BrushStyle? fill);
    void DrawEllipse(Rectangle bounds, PenStyle? pen, BrushStyle? fill);
    void DrawImage(ReadOnlySpan<byte> imageData, Rectangle bounds, ImageSizing sizing = ImageSizing.Fit);
    void DrawPath(Action<IPathBuilder> build, PenStyle? pen, BrushStyle? fill);
    void PushClip(Rectangle bounds, Unit cornerRadius);
    void PopClip();

    Size MeasureText(string text, TextStyle style, Unit? maxWidth = null);
}

public interface ITextMeasurer            // medir sem possuir um contexto inteiro
{
    Size Measure(string text, TextStyle style, Unit? maxWidth = null);
}

public interface IPathBuilder             // composição de paths vetoriais
{
    IPathBuilder MoveTo(Point point);
    IPathBuilder LineTo(Point point);
    IPathBuilder QuadraticTo(Point control, Point end);
    IPathBuilder CubicTo(Point c1, Point c2, Point end);
    IPathBuilder Arc(Rectangle bounds, double startAngleDegrees, double sweepDegrees);
    IPathBuilder Close();
}
```

| Primitivo | Assinatura | Notas |
|---|---|---|
| Texto | `DrawText(text, bounds, style)` | alinhamento H/V e word-wrap vêm do `TextStyle` |
| Linha | `DrawLine(from, to, pen)` | |
| Retângulo | `DrawRectangle(bounds, pen?, fill?)` | passe `pen: null` p/ só preencher, `fill: null` p/ só contornar |
| Elipse | `DrawEllipse(bounds, pen?, fill?)` | |
| Imagem | `DrawImage(bytes, bounds)` | PNG/JPEG em bytes |
| Path | `DrawPath(build, pen?, fill?)` | `build` recebe um `IPathBuilder`; paths podem ser contornados **e** preenchidos |
| Medição | `MeasureText(text, style)` | devolve `Size` (largura/altura em `Unit`) — use p/ centralizar/alinhar à direita |

Coordenadas são sempre em **`Unit`** (milímetros via `Unit.FromMm`, pontos via
`Unit.FromPoint`). Use `PhysicalPageSetup` para indicar o papel, a orientação, as margens e a marca-d’água. Posicione as primitivas diretamente. A configuração de colunas e etiquetas pertence ao `PageSetup` dos relatórios com fluxo.

## Exemplo mínimo

Um crachá de uma página, desenhado direto no canvas e salvo como PNG:

```csharp
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Styling;

// SkiaRenderingContext é IRenderingContext E ITextMeasurer ao mesmo tempo.
using var ctx = new SkiaRenderingContext();

ctx.BeginPage(PhysicalPageSetup.A4Portrait);            // 210 × 297 mm

// 1) Faixa de cabeçalho (retângulo laranja preenchido, sem contorno)
ctx.DrawRectangle(
    new Rectangle(Unit.FromMm(20), Unit.FromMm(20), Unit.FromMm(170), Unit.FromMm(16)),
    pen: null,
    fill: new BrushStyle(Color.FromRgb(0xC2, 0x41, 0x0C)));

// 2) Título centralizado — meça o texto para centralizar com precisão
var titleStyle = new TextStyle(
    new Font("Arial", 20, FontStyle.Bold), Color.White, HorizontalAlignment.Center);
ctx.DrawText("CRACHÁ DE ACESSO",
    new Rectangle(Unit.FromMm(20), Unit.FromMm(24), Unit.FromMm(170), Unit.FromMm(10)),
    titleStyle);

// 3) Linha divisória
ctx.DrawLine(
    new Point(Unit.FromMm(20), Unit.FromMm(45)),
    new Point(Unit.FromMm(190), Unit.FromMm(45)),
    new PenStyle(Color.Gray, Unit.FromPoint(0.5)));

// 4) Um losango decorativo via path (contornado + preenchido)
ctx.DrawPath(b => b
        .MoveTo(new Point(Unit.FromMm(105), Unit.FromMm(55)))
        .LineTo(new Point(Unit.FromMm(110), Unit.FromMm(60)))
        .LineTo(new Point(Unit.FromMm(105), Unit.FromMm(65)))
        .LineTo(new Point(Unit.FromMm(100), Unit.FromMm(60)))
        .Close(),
    new PenStyle(Color.Black, Unit.FromPoint(0.7)),
    new BrushStyle(Color.FromRgb(0x96, 0x6C, 0x29)));

ctx.EndPage();

File.WriteAllBytes("cracha.png", ctx.GetPagePng(0));   // 1 byte[] por página
```

## Escolha do destino

O exemplo 05 usa a mesma rotina para desenhar o certificado na primeira página e a fatura na segunda.
O método `Render(context)` usa as métricas do próprio destino. A sobrecarga
`Render(context, measurer)` permite que a aplicação forneça um medidor independente.

```csharp
using Reporting.Layout;
using Reporting.Output.Excel;
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;

using var raster = new SkiaRenderingContext();
Sample05_CanvasLowLevel.Render(raster);
File.WriteAllBytes("certificate.png", raster.GetPagePng(0));
File.WriteAllBytes("invoice.png", raster.GetPagePng(1));

using (var stream = File.Create("sample-05.pdf"))
using (var pdf = new SkiaPdfRenderingContext(stream, new SkiaSharp.SKDocumentPdfMetadata()))
{
    Sample05_CanvasLowLevel.Render(pdf);
}

using var recorder = new RecordingRenderingContext(raster);
Sample05_CanvasLowLevel.Render(recorder);
using var spreadsheet = File.Create("sample-05.xlsx");
new ExcelExporter().Export(recorder.ToRenderedReport("sample-05"), spreadsheet);
```

## Exibir o desenho gravado no Viewer e no PDF

O pacote `AndersonN.Omni.Report.Document` contém o gravador e o reprodutor no namespace `Reporting.Layout`. Para armazenar uma segunda via e reabri-la em outra execução, consulte o [guia do .repdoc v4 e v5](plano-documento-canvas.md).

O `RecordingRenderingContext` grava os comandos recebidos por `page.Path` e por
`page.Context.DrawPath`, incluindo curvas de Bézier, arcos, subcaminhos e fechamento.
O callback do caminho é executado uma vez, durante a gravação. O documento guarda
a geometria, o contorno e o preenchimento para reproduzir o desenho depois.

Cada operação guarda os recortes ativos, da região externa até a interna. Um texto ou uma
forma dentro de dois recortes arredondados só aparece onde as duas regiões se intersectam.
Ao sair do recorte interno, o desenho volta a usar apenas o externo. Uma nova página começa
com a área de desenho inteira disponível. Páginas preparadas anteriormente continuam usando
o recorte simples que já continham.

```mermaid
flowchart LR
    A[Canvas fluente ou direto] --> B[RecordingRenderingContext]
    B --> C[RenderedReport]
    C --> D[ReportViewer em SVG]
    C --> E[Exportação PDF vetorial]
```

No exemplo 05, `Sample05_CanvasLowLevel.Record(measurer)` retorna as duas páginas. Passe o
resultado à propriedade `Report` do Viewer. Na galeria Blazor, abra `/report/canvas` e use
o botão **PDF** para exportar o mesmo documento. Os dois traços e o losango dourado aparecem
como vetores na primeira página. O título continua selecionável. Na planilha, a fatura
é representada pela grade de células do exportador.

## Fontes de dados low-level (sem o builder)

O nível baixo do **lado dos dados** é o contrato `IReportDataSource` — útil para alimentar um
dashboard próprio, despejar linhas num console ou qualquer consumidor que não seja um
relatório bandado. Todo provider (in-memory, `DataTable`, JSON, XML, REST, FileSystem, SQL)
expõe o **mesmo** streaming assíncrono, então o código consumidor é idêntico:

```csharp
IReportDataSource source = new JsonDataSource("Pedidos", new JsonDataSourceOptions
{
    FilePath = "pedidos.json",
    RootPath = "data.results",
});

await foreach (var record in source.ReadAsync(ct))
{
    // source.Schema.Fields já está populado após a primeira iteração
    var total = record["total"];
    // ... alimente seu consumidor (dashboard, fila, export custom)
}
```

Veja [`data-sources.md`](data-sources.md) para implementar um provider customizado.

## Exemplos

- [`Sample05_CanvasLowLevel`](../samples/Reporting.Samples.CodeFirst/Reports/Sample05_CanvasLowLevel.cs)
  — certificado e fatura desenhados com a API fluente. O ornamento do certificado é uma rotina
  de desenho direto que recebe `page.Context`.
- [`Sample10_LowLevelProviders`](../samples/Reporting.Samples.CodeFirst/Reports/Sample10_LowLevelProviders.cs)
  — consome JSON/XML/FileSystem pelo contrato `IReportDataSource`, sem o builder.
