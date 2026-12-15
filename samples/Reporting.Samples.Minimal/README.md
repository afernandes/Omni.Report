# Canvas mínimo com impressão e PDF

O console traz dois relatórios A4. Ambos recebem um `IRenderingContext`. Na exportação, esse contexto desenha no PDF com Skia. Na impressão pelo Windows, ele desenha com GDI na superfície fornecida pela impressora.

| Relatório | Forma de desenhar |
|---|---|
| [Nota de expedição](DispatchNote.cs) | Usa o Canvas fluente para posicionar textos com `page.Text(...)` e acessa `page.Context` para traçar a linha divisória. É o relatório padrão. |
| [Folha de contagem de estoque](StockCountSheet.cs) | Usa diretamente `BeginPage`, `DrawText`, `DrawRectangle`, `DrawLine` e `EndPage`. Um laço avança a coordenada vertical a cada item e deixa uma caixa para anotar a quantidade contada. Selecione este exemplo com `direct`. |

## Gerar o PDF

Na raiz do repositório, com o SDK .NET 10 instalado, execute o comando do exemplo desejado.

```console
dotnet run --project samples/Reporting.Samples.Minimal -- pdf dispatch-note.pdf
dotnet run --project samples/Reporting.Samples.Minimal -- direct pdf stock-count.pdf
```

A execução sem argumentos gera `dispatch-note.pdf` no diretório atual. Com apenas `direct`, gera `stock-count.pdf`. Os dois arquivos contêm texto selecionável e podem ser abertos ou impressos depois por um leitor de PDF.

O `ReportViewer` do Omni.Report recebe páginas do motor (`RenderedReport` ou `PreparedReport`). Para apresentar o mesmo desenho nele durante a execução, use um `RecordingRenderingContext`, como no [exemplo com Viewer](../Reporting.Samples.CanvasViewer/PackingSlipReport.cs). Hoje o motor oferece armazenamento temporário para páginas preparadas. Uma API pública para salvar essas páginas em arquivo e reabri-las em outra execução ainda está pendente.

## Imprimir pelo Windows

Liste as filas instaladas e passe o nome da impressora desejada. Para testar com uma impressora virtual, informe também o nome do arquivo que o driver deve gravar.

```console
dotnet run --project samples/Reporting.Samples.Minimal -- printers
dotnet run --project samples/Reporting.Samples.Minimal -- print "Microsoft Print to PDF" printed-note.pdf
dotnet run --project samples/Reporting.Samples.Minimal -- direct print "Microsoft Print to PDF" printed-stock-count.pdf
```

Para uma impressora física, use `print "Nome da impressora"`. A área do relatório é A4.

## Migrar uma rotina de PrintPage do GDI

Comece pelo corpo do seu manipulador de `PrintDocument.PrintPage`. Mova o desenho para um método que receba `IRenderingContext`, como `StockCountSheet.Draw`. Preserve a ordem das chamadas e o cálculo da posição de cada linha. A mesma rotina poderá ser usada pelo PDF e pela impressora.

| Operação no GDI+ | Equivalente no Canvas direto |
|---|---|
| Desenhar no `e.Graphics` da página | Receber `canvas`, abrir a página com `canvas.BeginPage(PhysicalPageSetup.A4Portrait)` e encerrá-la com `canvas.EndPage()`. |
| `Graphics.DrawString` com `Font`, `Brush` e `StringFormat` | `canvas.DrawText(text, bounds, style)`. O retângulo define a área. `TextStyle` reúne fonte, cor e alinhamento. |
| `Graphics.DrawLine` com `Pen` | `canvas.DrawLine(from, to, pen)`, usando dois pontos e um `PenStyle`. |
| `Graphics.FillRectangle` seguido de `Graphics.DrawRectangle` | `canvas.DrawRectangle(bounds, pen, fill)`. Use `fill: null` para desenhar só o contorno, como nas caixas de contagem. |

Confira a unidade usada pelo relatório original. Se `Graphics.PageUnit` for `Millimeter`, use `Unit.FromMm(valor)`. Para coordenadas em pixels, use `Unit.FromPixels(valor, dpi)` com o DPI do desenho original. Se a rotina usa `PrintPageEventArgs.MarginBounds`, suas medidas estão em centésimos de polegada. Converta cada medida com `Unit.FromInch(valor / 100.0)` e considere a origem das margens ao posicionar o conteúdo. No exemplo, as coordenadas são medidas a partir do canto superior esquerdo do papel.

Por exemplo, a primeira caixa de contagem tem 41 × 9 mm e começa em (145, 69) mm. Uma rotina GDI+ com `GraphicsUnit.Millimeter` pode desenhá-la assim.

```csharp
graphics.DrawRectangle(pen, 145, 69, 41, 9);
```

No Canvas, a posição e o tamanho entram no mesmo retângulo. A caneta define o contorno e o interior fica livre para escrever.

```csharp
var box = new Rectangle(Unit.FromMm(145), Unit.FromMm(69), Unit.FromMm(41), Unit.FromMm(9));
canvas.DrawRectangle(box, rule, fill: null);
```

## Dependências

| Operação | Referência direta | Destino |
|---|---|---|
| Exportação de PDF | `Reporting.Rendering.Skia` | Arquivo PDF vetorial |
| Impressão nativa | `Reporting.Rendering.Gdi`, incluído no build para Windows | Fila do Windows por meio de `PrintDocument` |

O [projeto](Reporting.Samples.Minimal.csproj) usa o SDK de console. Os renderizadores trazem apenas `Reporting.Canvas` e `Reporting.Drawing` como dependências internas. O desenho direto usa `PhysicalPageSetup` e dispensa `Reporting.Core` e `Reporting.Layout`. A impressão usa `PrintDocument` e o PDF usa `SkiaPdfRenderingContext`. O exportador de documentos e o WindowsSpooler oficiais ainda dependem do motor de paginação. Em outros sistemas, o projeto oferece a exportação de PDF com a referência de Skia. Para exibir o relatório dentro da aplicação, consulte o [exemplo CanvasViewer](../Reporting.Samples.CanvasViewer/README.md).
