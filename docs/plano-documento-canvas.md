# Documento físico do Canvas e arquivo .repdoc

O REPDOC v3 é o único formato de documento físico aceito. Arquivos JSON experimentais v1 e v2 são rejeitados. Cada linha guarda posição, altura e intervalo no texto lógico. Cada fragmento identifica seu intervalo, retângulo relativo, estilo e fundo opcional. A validação rejeita intervalos ausentes, sobrepostos ou fora do texto e versões incompatíveis com o conteúdo. Para reproduzir, o leitor usa as posições gravadas e o recorte da caixa. A disponibilidade das fontes ainda influencia o desenho dos glifos. Consulte [texto formatado](plano-p1-3-texto-formatado.md).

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

## Leitura por página

Use o pacote diretamente para relatórios grandes. Este exemplo grava uma fonte preparada e verifica uma seleção antes de percorrê-la. A posição inicial é zero, independentemente do número impresso.

```csharp
using Reporting.Layout;

static void CheckPages(IPreparedPageSource prepared, string path, CancellationToken token)
{
    RenderedReportFile.SavePackage(prepared, path, cancellationToken: token);
    using var package = RenderedReportFile.OpenPackage(path, cancellationToken: token);
    if (package.PageCount == 0) return;

    int[] selection = [package.PageCount - 1, 0];
    package.Validate(selection, token);
    using var pages = package.OpenPages(selection, token);
    foreach (var page in pages)
    {
        Console.WriteLine(page.PageNumber);
    }
}
```

`GetPage(i)` carrega uma página. `OpenPages` respeita ordem e repetições. Cada acesso decodifica a página novamente. `Sections` fornece o mapa sem percorrer todas as páginas. `Validate()` confere as páginas em sequência e compara o mapa reconstruído. `Validate(selection)` verifica apenas as páginas pedidas. Para imprimir um lote, mantenha a mesma origem imutável durante a validação e a impressão. A abertura isolada não detecta corrupção em páginas ainda não lidas.

Descarte o pacote e cada seleção com `using`. Seleções já abertas continuam funcionando após o descarte do pacote. O último leitor libera o arquivo. O acesso concorrente ao ZIP é serializado. Um fluxo fornecido pelo chamador permanece aberto. Se permitir busca e estiver no início, mantenha-o aberto, sem reposicioná-lo ou alterá-lo durante o uso. Nos demais casos, o leitor copia da posição atual até o fim para um arquivo temporário privado, removido no descarte ou falha. Essa cópia lê toda a entrada.

## Contrato e limites

- ZIP clássico de um volume, sem senha ou comentário de arquivo. Use entradas armazenadas ou Deflate, com nomes exatos e únicos. O diretório central tem orçamento total de 128 bytes multiplicados pela quantidade de entradas. O leitor não extrai arquivos para o disco.
- JSON UTF-8 com propriedades em camelCase. `manifest.json` guarda `format` igual a `Omni.Report.Document`, `version` 3, `name`, `pageCount`, `diagnostics`, `indexHash` e `sectionsHash`. Os dois últimos são SHA-256 dos bytes expandidos de `index.json` e `sections.json`, em hexadecimal maiúsculo.
- `index.json` contém um vetor ordenado com `length` em bytes expandidos, `width`, `height` e `sha256` de cada página. A posição determina o nome, a partir de `pages/000000.json`. A altura zero identifica papel contínuo em retrato. `sections.json` contém o vetor de destinos e a hierarquia. Consulte o [comprovante de referência](../tests/Fixtures/Document/receipt-v3.repdoc) e os [testes do pacote](../tests/Reporting.Document.Tests/RepDocPageSourceTests.cs).
- Medidas em milésimos de polegada. Cada página registra número, papel, orientação, margens, marca-d’água e operações ordenadas. Os identificadores `$type` de 0 a 6 representam texto, linha, retângulo, elipse, imagem, polígono e caminho. As imagens usam Base64. Instale as mesmas fontes no destino para preservar a tipografia.
- `Save(report, stream)` e `Load(stream)` deixam o fluxo aberto. A leitura começa na posição atual e segue até o fim. `Save(report, path)` escreve um temporário na mesma pasta e substitui o destino depois de concluir a escrita.
- Use um fluxo de saída novo ou vazio. Descarte seu conteúdo em caso de falha. Para personalizar limites e cancelamento use `SavePackage` e `OpenPackage`.
- Os limites de `RepDocLimits` são independentes. `Load(path, maxBytes)` ajusta apenas a entrada física e chama `Materialize()`. Se o pacote exceder o limite de materialização, use leitura por página. Os tamanhos de JSON não medem a memória dos objetos ou das imagens decodificadas.

| Propriedade | Padrão | Escopo |
|---|---:|---|
| MaxBytes | 32 MiB | Pacote completo |
| MaxExpandedBytes | 256 MiB | Soma de todas as entradas expandidas |
| MaxMetadataBytes | 4 MiB | Manifesto, índice e mapa juntos |
| MaxPageBytes | 8 MiB | Cada página expandida |
| MaxPages | 10.000 | Páginas ou posições na seleção, máximo configurável de 65.531 |
| MaxMaterializedBytes | 32 MiB | Total expandido permitido para carregar o documento inteiro |

- Formato ou versão desconhecidos, conteúdo truncado, contagem inconsistente e operações desconhecidas geram `InvalidDataException`. A versão 3 rejeita fórmulas explícitas de planilha. Grave o valor já calculado. A aplicação é responsável por autorizar links e ações de detalhamento.
- O arquivo contém os dados impressos e pode incluir valores originais e metadados de navegação. Os hashes detectam inconsistências, sem autenticar a origem. Não há criptografia ou assinatura embutida.

## Exemplos existentes

O [Minimal](../samples/Reporting.Samples.Minimal/README.md) desenha diretamente no PDF ou na impressora. O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/README.md) permite gerar, salvar e reabrir as páginas de um arquivo `.repdoc`, inclusive em outro processo, para imprimir ou exportar em PDF sem repetir a rotina de desenho.
