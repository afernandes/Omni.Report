# Marca-d’água por página

Use uma marca-d’água para identificar uma fatura como **RASCUNHO**, aplicar um timbre ou combinar os dois. Cada página física recebe a configuração de `PageSetup.Watermark`, inclusive as continuações de uma matriz alta ou larga. Texto e imagem têm camada e opacidade independentes. Na mesma camada, a imagem é desenhada primeiro.

## No Designer

1. Abra **Configuração de página → Marca-d’água → Adicionar marca-d’água**. Em inglês, o caminho é **Page setup → Watermark → Add watermark**.
2. Use as guias **Papel** e **Marca-d’água** para alternar entre os ajustes antes de aplicar. Com o foco em uma guia, use as setas para alternar, **Home** para ir à primeira e **End** à última. Em **Texto**, escolha a aparência do aviso. A diagonal acompanha a área disponível em retrato ou paisagem. Para manter a mesma inclinação, escolha **Ângulo personalizado** e digite os graus.
3. Em **Imagem**, selecione um PNG ou JPEG de até 4 MB. Para um logotipo com transparência, use PNG. Escolha a área da folha, o dimensionamento, o alinhamento e a escala. A miniatura exibe a configuração em edição. Para uma bobina, ela usa uma amostra quadrada até que o relatório tenha altura definitiva.
4. Clique em **Aplicar** e abra a prévia do relatório para conferir a sobreposição com os dados. **Cancelar** descarta as alterações do diálogo. Desmarcar **Ativar marca-d’água** conserva a configuração para uso posterior. **Remover marca-d’água** a exclui ao aplicar. Salve em `.repx` para editar o mesmo documento depois.

## No Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Paper;
using Reporting.Styling;

var mark = new PageWatermark
{
    Area = WatermarkArea.Content,
    Image = new WatermarkImage(File.ReadAllBytes("logo.png"))
    {
        Mode = WatermarkImageMode.Center,
        Scale = 1.5,
        Opacity = 0.25
    },
    Text = new WatermarkText("DRAFT")
    {
        Font = new Font("Arial", 48, FontStyle.Bold),
        Rotation = WatermarkRotation.ForwardDiagonal,
        Layer = WatermarkLayer.Foreground,
        Opacity = 0.45
    }
};

var invoice = ReportBuilder.Create("Invoice")
    .Page(page => page.A4().Margins(15).Watermark(mark))
    .Detail(band => band.Height(20).Label("Invoice 1042").At(0, 0).Size(120, 12))
    .Build();
```

| Modo de imagem | Comportamento com escala de 100% |
| --- | --- |
| `Normal` | Tamanho original, no canto superior esquerdo. A referência física é de 96 pixels por polegada. |
| `Center` | Tamanho original, centralizado. |
| `Stretch` | Ocupa toda a área escolhida em ambas as dimensões. |
| `Zoom` | Usa o maior tamanho que cabe na área, preservando a proporção. |
| `Tile` | Repete a imagem nas duas direções e recorta as bordas na área escolhida. |

O alinhamento explícito substitui o posicionamento padrão do modo. A escala é aplicada depois do dimensionamento. Na API, opacidade varia de 0 a 1 e escala 1 equivale a 100%. A opacidade multiplica a transparência já presente na cor ou no PNG. As camadas `Background` e `Foreground` ficam respectivamente atrás e à frente do conteúdo do relatório.

## No Canvas Low Level

Use a mesma variável `mark` com um contexto de gravação, Skia ou GDI. O Canvas direto e o fluente aceitam o mesmo `PageSetup`.

```csharp
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;

var setup = PageSetup.A4Portrait with { Watermark = mark };
var bounds = new Rectangle(20.Mm(), 25.Mm(), 160.Mm(), 12.Mm());
using var canvas = new RecordingRenderingContext(new AverageWidthTextMeasurer());

canvas.BeginPage(setup);
try
{
    canvas.DrawText("Invoice 1042", bounds, TextStyle.Default);
}
finally
{
    canvas.EndPage();
}

canvas.DrawPage(setup, page =>
{
    page.Context.DrawText("Invoice 1043", bounds, TextStyle.Default);
});

var document = canvas.ToRenderedReport("Invoices");
```

Passe `document` ao ReportViewer, à impressão gráfica ou ao exportador PDF. Eles podem reproduzir as páginas várias vezes em memória. Os formatos de definição `.repx` e `.repjson` preservam os bytes originais da imagem e os ajustes editáveis. O [exemplo 26](../samples/Reporting.Samples.CodeFirst/Reports/Sample26_WatermarkedInvoice.cs) mostra a mesma fatura nos três estilos de código.

## Saídas

| Destino | Resultado |
| --- | --- |
| ReportViewer SVG e PNG, SVG, HTML paginado, PDF, PNG/TIFF e impressão gráfica | Texto e imagem são compostos na página. O SVG conserva o texto selecionável. O PDF produzido com Skia conserva o texto vetorial. O driver de impressão pode rasterizar transparências. |
| CSV, Markdown e XLSX | A decoração fica fora da grade de dados. As células e os totais do relatório permanecem independentes da marca. |
| JSON de layout | A propriedade opcional `watermark` fica na página, separada de `primitives`. A opção `TextsOnly` retorna os textos de conteúdo. |
| RDL | O exportador informa a perda com `RDL_WATERMARK`. O modo estrito interrompe a exportação antes de escrever o arquivo. |
| DOCX, XML de primitivas e impressoras em modo texto | Esses caminhos consomem o conteúdo estruturado. Para distribuir a página com a marca visual, escolha uma saída gráfica. |

A seleção de páginas por regra, as marcas dinâmicas e os formulários pré-impressos seguem no [plano das etapas B e C](plano-marca-dagua-p5.md).
