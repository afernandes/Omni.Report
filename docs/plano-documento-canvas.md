# Documento físico do Canvas e arquivo .repdoc

O leitor reconhece v1 e v2. A descrição abaixo usa o caso básico v1. O gravador seleciona v2 somente quando ao menos uma caixa contém linhas compostas. Cada linha guarda posição, altura e intervalo no texto lógico. Cada fragmento identifica seu intervalo, retângulo relativo, estilo e fundo opcional. A validação rejeita intervalos ausentes, sobrepostos ou fora do texto e versões incompatíveis com o conteúdo. Para reproduzir, o leitor usa as posições gravadas e o recorte da caixa. A disponibilidade das fontes ainda influencia o desenho dos glifos. Consulte [texto formatado](plano-p1-3-texto-formatado.md).

A R10C permite gravar o resultado do desenho uma vez e gerar a segunda via em outra execução. O arquivo contém as páginas prontas. Para editar bandas, expressões ou fontes de dados, guarde a definição `.omnireport` separadamente.

## Dependências e migração

Instale `AndersonN.Omni.Report.Document`. Ele traz apenas Canvas e Drawing do Omni.Report. Para gerar PDF diretamente, adicione `AndersonN.Omni.Report.Rendering.Skia`. Mantenha todos os pacotes na mesma versão e recompile a aplicação. O [guia do Canvas](refatoracao-r10a-r10b.md) explica como evitar a mistura de versões locais.

Os tipos mantêm o namespace `Reporting.Layout`. A DLL `Reporting.Layout` encaminha os tipos movidos para `Reporting.Document`. O construtor, a leitura de `RenderedPage.PageSetup` e a desestruturação de `RenderedPage` passaram a usar `PhysicalPageSetup`. Essas três mudanças estão registradas na comparação com 0.1.1. Consulte colunas e etiquetas na definição original. O cache temporário de `PreparedReport` preserva os dados de fluxo. No arquivo portátil, as posições já estão resolvidas.

## Desenhar e salvar

```csharp
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;

using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
recorder.BeginPage(PhysicalPageSetup.A4Portrait);
recorder.DrawText("Receipt 1042", new Rectangle(20.Mm(), 20.Mm(), 100.Mm(), 10.Mm()), TextStyle.Default);
recorder.EndPage();
RenderedReportFile.Save(recorder.ToRenderedReport("Receipt"), "receipt.repdoc");
```

Use o medidor do renderizador de destino quando o desenho depender de medidas precisas. O exemplo usa um medidor aproximado para dispensar dependências gráficas durante a gravação.

## Reabrir em outro processo e gerar o PDF

```csharp
using System.IO;
using Reporting.Layout;
using Reporting.Rendering.Skia;

var report = RenderedReportFile.Load("receipt.repdoc");
using var output = File.Create("receipt-copy.pdf");
using var pdf = new SkiaPdfRenderingContext(output);
RenderedReportPlayer.Play(report, pdf);
```

Para imprimir uma página em um contexto GDI, chame `RenderedReportPlayer.PlayPage(report.Pages[index], context)` no evento de impressão da página. Para exibir no Viewer, atribua o documento carregado ao parâmetro `Report`. Os [adaptadores de impressão e exportação](refatoracao-r10d.md) podem ser instalados sem o motor de bandas. O Viewer continua dependendo dele.

## Contrato e limites

- JSON UTF-8 com `format` igual a `Omni.Report.Document`, `version` 1, `name`, `pageCount`, `pages` e `diagnostics`. Consulte o [arquivo de referência](../tests/Fixtures/Document/receipt-v1.repdoc) e os [testes de reabertura](../tests/Reporting.Document.Tests/RenderedReportFileTests.cs).
- Medidas em milésimos de polegada. Cada página registra número, papel, orientação, margens, marca-d’água e operações ordenadas. Os identificadores `$type` de 0 a 6 representam texto, linha, retângulo, elipse, imagem, polígono e caminho. As imagens usam Base64. Instale as mesmas fontes no destino para preservar a tipografia.
- `Save(report, stream)` e `Load(stream)` deixam o fluxo aberto. A leitura começa na posição atual e segue até o fim. `Save(report, path)` escreve um temporário na mesma pasta e substitui o destino depois de concluir a escrita.
- A leitura carrega o documento em memória e aceita até 32 MiB por padrão. Use `RenderedReportFile.Load(path, maxBytes: 8 * 1024 * 1024)` para restringir a 8 MiB. O limite mede os bytes de entrada. O consumo total de memória depende também das operações e imagens decodificadas.
- Formato ou versão desconhecidos, conteúdo truncado, contagem inconsistente e operações desconhecidas geram `InvalidDataException`. A versão 1 rejeita fórmulas explícitas de planilha. Grave o valor já calculado. A aplicação é responsável por autorizar links e ações de detalhamento.
- O arquivo contém os dados impressos e pode incluir valores originais e metadados de navegação. Não há criptografia ou assinatura embutida.

## Exemplos existentes

O [Minimal](../samples/Reporting.Samples.Minimal/README.md) desenha diretamente no PDF ou na impressora. O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/README.md) permite gerar, salvar e reabrir as páginas de um arquivo `.repdoc`, inclusive em outro processo, para imprimir ou exportar em PDF sem repetir a rotina de desenho.
