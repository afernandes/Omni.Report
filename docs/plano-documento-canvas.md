# Documento físico do Canvas e arquivo .repdoc v1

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

Para imprimir uma página em um contexto GDI, chame `RenderedReportPlayer.PlayPage(report.Pages[index], context)` no evento de impressão da página. Para exibir no Viewer, atribua o documento carregado ao parâmetro `Report`. Os adaptadores oficiais de impressão, os exportadores de alto nível e o Viewer ainda trazem o motor de relatórios.

## Contrato e limites

- JSON UTF-8 com `format` igual a `Omni.Report.Document`, `version` 1, `name`, `pageCount`, `pages` e `diagnostics`. Consulte o [arquivo de referência](../tests/Fixtures/Document/receipt-v1.repdoc) e os [testes de reabertura](../tests/Reporting.Document.Tests/RenderedReportFileTests.cs).
- Medidas em milésimos de polegada. Cada página registra número, papel, orientação, margens, marca-d’água e operações ordenadas. Os identificadores `$type` de 0 a 6 representam texto, linha, retângulo, elipse, imagem, polígono e caminho. As imagens usam Base64. Instale as mesmas fontes no destino para preservar a tipografia.
- `Save(report, stream)` e `Load(stream)` deixam o fluxo aberto. A leitura começa na posição atual e segue até o fim. `Save(report, path)` escreve um temporário na mesma pasta e substitui o destino depois de concluir a escrita.
- A leitura carrega o documento em memória e aceita até 32 MiB por padrão. Use `RenderedReportFile.Load(path, maxBytes: 8 * 1024 * 1024)` para restringir a 8 MiB. O limite mede os bytes de entrada. O consumo total de memória depende também das operações e imagens decodificadas.
- Formato ou versão desconhecidos, conteúdo truncado, contagem inconsistente e operações desconhecidas geram `InvalidDataException`. A versão 1 rejeita fórmulas explícitas de planilha. Grave o valor já calculado. A aplicação é responsável por autorizar links e ações de detalhamento.
- O arquivo contém os dados impressos e pode incluir valores originais e metadados de navegação. Não há criptografia ou assinatura embutida.

## Próximas integrações

A R10D trata da independência dos adaptadores. A R10E trata dos exemplos de segunda via. O quadro abaixo descreve o fluxo planejado para os exemplos.

| Exemplo | Fluxo proposto |
|---|---|
| `Minimal` | Continuar demonstrando o desenho direto com PDF e impressão. O guia indicará quando usar persistência e apontará para o exemplo correspondente. |
| `CanvasDocument` | Console com comandos separados para desenhar e salvar, abrir e exportar para PDF, ou abrir e imprimir no Windows. Os comandos de leitura funcionarão em outro processo e receberão apenas o caminho do documento e o destino. |
| `CanvasViewer` | Permitir baixar as páginas exibidas e abrir um arquivo local, inclusive um criado pelo console. Depois da abertura, navegação, impressão e exportação usarão o documento carregado. Se o arquivo for inválido, manter o documento anterior e mostrar o motivo. |

O exemplo de persistência ficará separado para que o Minimal continue sem a dependência de Document. O console mínimo continuará demonstrando as dependências necessárias para desenho e saída direta.

## Critérios de aceite dos exemplos

- Gravar um documento de várias páginas com texto, imagem, linhas, formas, curvas e recortes aninhados. Fechar o gravador, reabrir o arquivo e comparar a configuração e as operações de cada página. O contador de execuções do desenho deve permanecer em um.
- Abrir no navegador um arquivo gerado pelo console. Navegar entre páginas, selecionar texto e baixar o PDF a partir do documento carregado. Verificar também a mensagem de erro ao tentar abrir um arquivo inválido.
- Exportar em um segundo processo e verificar no PDF quantidade e dimensões das páginas, texto selecionável, imagens e desenho vetorial. Comparar o resultado visual com a exportação do documento original no mesmo ambiente.
- Imprimir o arquivo reaberto pela fila virtual do Windows e conferir o conteúdo e o papel de cada página. Registrar separadamente o que foi validado por testes e pela fila real.
- Ler a amostra fixa da versão 1, rejeitar versões desconhecidas e gravações incompletas, testar os limites de tamanho e verificar que uma falha ao salvar preserva o arquivo anterior.
- Manter código, mensagens de exemplo e testes em inglês, e os guias de uso em português.
