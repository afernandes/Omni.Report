# P1.3 · Texto formatado no Omni.Report

**A a G implementadas localmente · 16/12/2026** — [base analisada após a P1.2](https://github.com/afernandes/Omni.Report/tree/7e3a513ad9ca914cf35ab396504f4c9058deae64). A revisão do Stimulsoft reforçou a separação entre texto nativo, importação de marcação e renderização de um documento HTML completo.

## Decisão de produto

Evoluir a caixa de texto existente. Quem escreve um recibo pode selecionar apenas o valor, aplicar negrito e cor e conservar o restante da frase. Quem escreve um contrato pode misturar parágrafos, campos e condições sem posicionar caixas adjacentes. Manter a inserção rápida de texto simples e uma única ferramenta para caixa de texto.

Exemplo de aceite em pt-BR, com o campo de cliente, o valor e a data resolvidos pelo motor:

> Recebemos de **Loja Central** a quantia de **R$ 1.250,00** em *16/12/2026*.

Trocar o cliente por um nome longo deve deslocar o restante da frase, recalcular as linhas e preservar a posição relativa da data. O valor é decimal. Mudar a cultura deve alterar sua representação antes da medição.

## Referências e escolhas

| Motor | Comportamento documentado | O que aproveitar |
|---|---|---|
| FastReport .NET | [TextRenderType](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/ReportObjectsFundamentals/TextObjectFundamentals/TextRenderType.html) admite marcação no texto. O [RichObject](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/ReportObjectsFundamentals/RichObject.html) lê RTF e admite expressões. A documentação alerta para saída como imagem em alguns formatos. | Edição leve para casos frequentes. Exigir texto pesquisável como critério de entrega. |
| DevExpress | [XRLabel e XRRichText](https://docs.devexpress.com/XtraReports/DevExpress.XtraReports.UI.XRRichText?v=26.2) distinguem marcação simples de conteúdo RTF/HTML. Há restrições sobre elementos do arquivo importado e divisão entre páginas. | Separar a autoria de trechos da importação de documentos. Testar a divisão entre páginas independentemente do editor. |
| Telerik Reporting | [HtmlTextBox](https://www.telerik.com/products/reporting/documentation/report-items/htmltextbox/overview) oferece editor visual, expressões e dados dinâmicos. [Tags fora do conjunto aceito](https://www.telerik.com/products/reporting/documentation/knowledge-base/remove-unsupported-tags-from-htmltextbox) podem causar erro. | Oferecer edição visual e expressões. Declarar o subconjunto aceito se futuramente houver importação. |
| Stimulsoft | [Text com AllowHtmlTags](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Report_Internals/Html_Tags/) e [RichText com expressões](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Report_Internals/Rich_Text_Output/Expressions_In_Rich_Text.html) oferecem caminhos distintos. No RTF, aplicar estilo só a parte da expressão pode comprometer a avaliação. | Seleção atômica do campo no editor e edição do conteúdo pelo `fx`. |
| Microsoft SSRS | [TextBox, parágrafos e placeholders](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/formatting-text-and-placeholders-report-builder-and-ssrs?view=sql-server-ver17) combinam estilos e expressões na mesma caixa. | Referência principal para o modelo editável e a interoperabilidade RDL. |
| SAP Crystal Reports | O [modelo de parágrafo do SDK](https://help.sap.com/doc/9e9e57a5c65944febd923997fbc04fb3/4.3/en-US/com/crystaldecisions/sdk/occa/report/definition/IParagraphFieldElement.html) aceita texto estático e campos intercalados no mesmo objeto. | Inserir campos da guia Dados na posição do cursor e manter o texto fluido. |

A escolha prioriza SSRS e Crystal na autoria. FastReport e DevExpress mostram quando faz sentido separar o importador. Um editor HTML como armazenamento principal exigiria uma segunda interpretação de CSS no PDF e na impressão. RTF como base aumentaria o custo de tradução entre plataformas. Um componente adicional só se justifica caso apareça uma demanda por edição de documentos externos com recursos próprios.

## Situação anterior à P1.3

| Evidência na revisão de referência | Consequência |
|---|---|
| [TextRun](../src/Reporting.Core/Elements/Text/TextRun.cs) contém valor, estilo e ação. [TextBoxElement](../src/Reporting.Core/Elements/Text/TextBoxElement.cs) dá prioridade aos trechos. [TextBoxFacet](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/Text/TextBoxFacet.cs#L26) os preserva. | Reaproveitar esses contratos e impedir que uma edição simples fique encoberta por trechos antigos. |
| [TextElementRenderer](../src/Reporting.Layout/Internal/Text/TextElementRenderer.cs#L68-L75) concatena os trechos. [BandRenderer](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs#L238-L244) mede e [emite](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs#L407-L423) em caminhos separados. | Compartilhar o resultado da composição para medir e desenhar uma mesma ocorrência. |
| [TablixRenderer](../src/Reporting.Layout/Internal/Tablix/TablixRenderer.cs#L582) lê `tb.Expression` diretamente. [Alturas da matriz](../src/Reporting.Layout/Internal/Tablix/TablixRenderer.RowHeights.cs) têm cálculo próprio. | Cobrir explicitamente células, mesclagens e repetição. Corrigir apenas a banda deixaria lacunas. |
| [Importador RDL](../src/Reporting.Serialization/RdlImporter.cs#L940-L957) converte limites de parágrafo em quebras. [Escritor](../src/Reporting.Serialization/Internal/RdlWriter.cs#L798-L819) reúne os trechos em um parágrafo. | Representar parágrafos reais e testar a ida e volta separando quebras manuais e parágrafos. |
| [Busca](../src/Reporting.Document/Search/ReportTextSearch.cs#L66) percorre instruções de texto. [DrawTextPrimitive](../src/Reporting.Document/Primitives/DrawTextPrimitive.cs) contém um estilo e um valor semântico. | Uma primitiva por fragmento isolado pode quebrar buscas e multiplicar células nas exportações. Preservar uma unidade lógica. |
| [RenderedReportFile](../src/Reporting.Document/Serialization/RenderedReportFile.cs#L70) exige a versão conhecida e [recusa propriedades desconhecidas](../src/Reporting.Document/Serialization/RenderedReportFile.cs#L105). | Um campo novo pode tornar o arquivo ilegível para o leitor v1. Prever versionamento explícito. |

## Diretrizes de arquitetura

1. **Modelo editável em Core.** Texto simples mantém `Expression`. Em texto composto, parágrafos ordenados contêm trechos com literal ou expressão, formato, estilo opcional e ação. Reutilizar `TextRun` e ter uma única representação autoritativa. Converter entradas antigas no limite de leitura. Herdar o estilo da caixa e distinguir “herdar” de “desligar negrito”. Alinhamento, recuo e espaçamento pertencem ao parágrafo. Borda, fundo, padding, crescimento e redução pertencem à caixa.
2. **Resolução em Layout.** Resolver expressões e propriedades dinâmicas na fase correta, com as regras de disponibilidade e ciclos existentes. Formatar antes de medir. Uma mesma ocorrência dentro da mesma passagem usa os mesmos valores na medição e na emissão. Recalcular quando a fase, dados ou largura mudarem. Conteúdo vindo de um campo é literal, inclusive chaves e tags. Não interpretar o resultado novamente.
3. **Composição compartilhada com Canvas.** Receber texto e estilos resolvidos. Produzir linhas com avanços, linhas de base, posições, limites e intervalos do texto original. Avaliar métricas de fonte adicionais além do tamanho retornado por `ITextMeasurer`. Isolar o provedor de métricas para manter Canvas independente de Core, Layout, Skia e Blazor. Preservar `page.Context`. Sem dependência do navegador para medir a página final.
4. **Documento físico.** Prototipar um bloco lógico por caixa ou fração de página com fragmentos posicionados e intervalos associados ao texto. Gravar apenas dados resolvidos. Se o contrato persistido mudar, gravar `.repdoc` v2 para documentos que exigirem a extensão, ler v1 e manter o gravador v1 para documentos simples. Validar limites, referências e intervalos. Incluir o cache de páginas preparadas. Reabrir sem consultar dados, avaliar scripts ou redistribuir linhas.
5. **Destinos.** SVG, PDF, Skia e GDI devem respeitar as linhas já compostas. Uma única célula de dados por valor. Quando o formato de saída perder alguma característica, emitir diagnóstico e conservar o conteúdo. Não recorrer silenciosamente a imagem de página.

## Como usar o modelo de texto

A caixa de texto usa primeiro `Paragraphs`, depois `TextRuns` e, na ausência de ambos, `Expression`. Prefira preencher uma só representação. Na matriz, preserve a expressão de agregação da medida e use `Fields.Value` para exibir a interseção já calculada. O exemplo abaixo usa a API atual e pressupõe uma fonte chamada `Orders` com o campo decimal `Total`.

```csharp
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

var receipt = new TextBoxElement
{
    Expression = "",
    CanGrow = true,
    CanBreak = true,
    Paragraphs = new([
        new TextParagraph(new([
            new TextRun("Paid ") { Kind = TextRunKind.Literal },
            new TextRun("Fields.Total", new Style(ForeColor: Color.Red, Format: "C"))
            {
                Kind = TextRunKind.Expression,
                AddStyle = FontStyle.Bold
            }
        ]), SpaceAfter: Unit.FromMm(2)),
        new TextParagraph(new([
            new TextRun("Approved") { Kind = TextRunKind.Literal }
        ]), HorizontalAlignment.Right)
    ])
};
var report = ReportBuilder.Create("Receipt")
    .DataSource("Orders", new[] { new { Total = 1250m } })
    .DetailDataSet("Orders")
    .Detail(d => d.Height(6).Element(receipt).At(0, 0).Size(90, 6))
    .Build();
var pages = await report.PaginateAsync();
```

- `Literal` preserva até chaves e tags. `Expression` avalia o valor antes da medição e aplica o formato na cultura do relatório. `Template` é o padrão para trechos com marcadores como `{Fields.Total:C}`. O resultado de um campo permanece texto. `RemoveStyle` permite retirar o negrito herdado e prevalece sobre `AddStyle`.
- O [compositor](../src/Rendering/Reporting.Canvas/Text/TextComposer.cs) usa `ITextMeasurer` e unidades físicas, sem depender de Core, Blazor ou navegador. Cada linha referencia intervalos UTF-16 do texto lógico. A busca pode cruzar estilos na mesma caixa. O posicionamento inclui recuo inicial, espaços antes e depois, espaço extra entre linhas e marcador simples. Para comparar destinos, use as mesmas fontes e o mesmo medidor na paginação.
- `CanGrow` e `CanShrink` controlam a altura. A caixa fixa recorta o desenho. Se a banda de fluxo couber inteira em uma coluna nova, ela se move inteira. Para texto maior que a coluna, habilite `CanGrow` e `CanBreak` e reserve uma caixa isolada. Uma linha indivisível maior que a coluna, uma sobreposição na continuação ou uma caixa formatada grande demais sem permissão de quebra geram erro com identificação do elemento.
- No Tablix plano, a altura depende de cada registro. Uma mesclagem formatada mantém a âncora inteira. Quando nenhuma coluna comporta a célula, a paginação indica o Tablix e a linha. A matriz mantém sua grade de altura fixa e os subtotais existentes. Uma expressão escalar isolada conserva o valor semântico. Uma frase composta é texto.
- O Designer preserva o conteúdo estruturado ao carregar e salvar. A edição visual de trechos virá em D. O modelo nativo preserva as definições de trechos, os formatos e as ações. Veja os limites da projeção em RDL abaixo.
- O [documento físico](plano-documento-canvas.md) usa v2 para linhas compostas e v1 para documentos simples. A reprodução segue as coordenadas gravadas. Os testes verificam [composição e busca](../tests/Reporting.Layout.Tests/FormattedTextTests.cs), [mesclagens](../tests/Reporting.CodeFirst.Tests/FlatTablixTemplateTests.cs), [matriz por mestre](../tests/Reporting.CodeFirst.Tests/MasterMatrixTests.cs), [SVG](../tests/Output/Reporting.Output.Tests/FormattedTextTests.cs) e [PDF](../tests/Output/Reporting.Output.Pdf.Tests/FormattedTextTests.cs).

## Autoria fluente

### Code First

`band.Text(string)` continua disponível. A sobrecarga que recebe um configurador cria uma caixa com parágrafos. Chamadas consecutivas a `Literal`, `Expression` e `Template` formam um parágrafo implícito. Uma chamada a `Paragraph` abre e encerra um bloco independente.

```csharp
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Styling;

var report = ReportBuilder.Create("Orders")
    .DataSource("Orders", new[] { new { Customer = "Central", Total = 1250m } })
    .DetailDataSet("Orders")
    .Detail(band => band.Height(8)
        .Text(t => t
            .Literal("Received from ")
            .Expression("Fields.Customer", r => r.Bold())
            .Literal(" the amount of ")
            .Expression("Fields.Total", r => r.Format("C").Color(Color.Blue).Bold())
            .Literal(".")
            .Paragraph(p => p.SpaceBefore(2).Align(HorizontalAlignment.Right)
                .Literal("Order details", r => r.Underline()
                    .Action(ElementAction.ToBookmark("orders")))))
        .At(0, 0).Size(100, 8)
        .ElementCanGrow().ElementCanBreak())
    .Build();
```

As medidas de posicionamento e espaçamento usam milímetros. O tamanho da fonte usa pontos. `Bold(false)` remove o negrito herdado. `ElementCanBreak()` permite a continuação de uma caixa com `ElementCanGrow()`. `CanGrow()` controla a banda. As ações ficam registradas na definição. A área clicável por trecho no Viewer faz parte da etapa E.

Para uma célula de Tablix, use `new FormattedTextBuilder().Literal("Order ").Expression("Fields.Code", r => r.Italic()).Build()` como conteúdo de `TablixCell`. Cada chamada a `Build()` cria uma definição independente.

### Canvas Low Level

O Canvas recebe os valores já calculados pela aplicação. `MeasureFormattedText` permite decidir se o conteúdo cabe antes de desenhá-lo. Para autorizar a altura natural, use `Width`. Com `Size`, a altura é fixa e o recorte depende de um contexto com suporte a recortes. A aplicação controla a troca de página. Quando a medição prévia for dispensável, use `page.FormattedText(t => ...)`.

```csharp
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;

using var metrics = new SkiaRenderingContext();
using var recorder = new RecordingRenderingContext(metrics);
recorder.DrawPage(PhysicalPageSetup.A4Portrait, page =>
{
    var block = page.MeasureFormattedText(t => t.At(20, 20).Width(120)
        .Literal("Order ")
        .Literal("123", r => r.Bold().Color(Color.Blue))
        .Paragraph(p => p.SpaceBefore(2).FirstLineIndent(3)
            .Literal("Approved", r => r.Italic())));
    block.Draw(page.Context);
    var bottom = block.Bounds.Y + block.Bounds.Height;
    page.Context.DrawLine(new Point(20.Mm(), bottom), new Point(140.Mm(), bottom), PenStyle.Default);
});
RenderedReportFile.Save(recorder.ToRenderedReport("Receipt"), "receipt.repdoc");
```

O gravador conserva cada bloco como uma operação com texto lógico e fragmentos. É possível abrir o arquivo em outro processo com `RenderedReportFile.Load("receipt.repdoc")` e chamar `RenderedReportPlayer.Play(document, context)`. Esse caminho dispensa o código do desenho original. Skia foi escolhido como medidor no exemplo. O pacote Canvas continua independente de Skia e do Core.

### Persistência e intercâmbio

| Formato | Conteúdo e limites |
|---|---|
| `.omnireport` e `.omnireport.json` | Definição editável, inclusive expressões, estilos relativos, ações e propriedades de parágrafo. A aplicação fornece os registros na execução. |
| REPX e REPJSON | Preservam os mesmos trechos, inclusive espaços literais isolados. |
| Cache de páginas preparadas e `.repdoc` | Texto resolvido, linhas e posições físicas. Usar para reproduzir o resultado. |
| RDL | Projeta parágrafos, trechos, campos, formatos, cores, fontes, alinhamento, recuo inicial, espaços antes e depois, marcadores de bolinha, links e referências a marcadores. Também aceita trechos em células de tabelas planas. |

Na importação, um parágrafo sem opções próprias pode ser simplificado para `TextRuns`, uma expressão única ou um rótulo. A exportação resolve os atributos relativos sobre a fonte estática. A importação pode devolver uma fonte explícita. Prefira trechos separados para expressões complexas. A projeção de `Template` cobre marcadores simples como `Order {Fields.Number}`. Um literal iniciado por `=` é protegido para manter o significado literal no RDL.

O modo permissivo informa perdas em `RdlExporter.Warnings` e em `Metadata["ImportWarnings"]` na importação. Exemplos incluem `CanBreak`, entrelinha adicional, justificação, numeração automática, marcadores personalizados e a apresentação formatada de uma medida de matriz. A projeção dessa medida mantém a agregação. Para impedir uma gravação parcial ao detectar perdas, use o modo estrito.

```csharp
using Reporting.Serialization;

var native = new OmniPackageSerializer();
var copy = native.LoadFromBytes(native.SaveToBytes(report.Definition));
var exporter = new RdlExporter { StrictMode = true };
using var buffer = new MemoryStream();
try
{
    exporter.Save(copy, buffer);
    buffer.Position = 0;
    var imported = new RdlImporter { StrictMode = true }.Import(buffer);
    Console.WriteLine(imported.Name);
}
catch (RdlMigrationException error)
{
    Console.Error.WriteLine(error.Message);
}
```

O exemplo de Code First habilita `CanBreak` e, por isso, aciona a proteção do exportador estrito. Para experimentar uma projeção compatível, retire `ElementCanBreak()` da definição. Mantenha o arquivo nativo como fonte de autoria.

Os [testes de definição e cache](../tests/Reporting.CodeFirst.Tests/FormattedTextBuilderTests.cs), [testes de Canvas](../tests/Reporting.Document.Tests/CanvasFormattedTextTests.cs), [comparação de pixels no Skia](../tests/Rendering/Reporting.Rendering.Tests/RecordedCanvasRenderingTests.cs) e [validação do esquema RDL 2016](../tests/Reporting.Serialization.Tests/RdlXsdValidationTests.cs) cobrem os caminhos da etapa C. Na prova local, um processo gravou o documento e outro abriu e exportou o PDF sem chamar o desenho. A validação de RDL usa o esquema do repositório e o importador do Omni.Report. A execução em servidor SSRS permanece sem homologação.

## Edição no Designer

O [tutorial de texto formatado](designer.md#texto-formatado) descreve o fluxo de autoria de caixas de texto. O editor trabalha em um rascunho local. Ao confirmar, o Designer recebe parágrafos e trechos tipados, conserva as ações dos trechos de origem e registra uma operação no histórico. Sem alterações no texto, mantém a representação original. O Tablix conserva seu editor de células. A folha de edição é uma representação de autoria. A prévia do motor determina as quebras finais.

O Designer distribui o ProseMirror localmente, com esquema restrito a parágrafos, texto, quebras, campos e marcas de estilo. O pacote JavaScript minificado ocupa cerca de 206 KiB antes de compressão e é carregado ao abrir o editor. Para reproduzir o pacote e a lista de licenças em `wwwroot/lib/prosemirror`, execute `npm ci --ignore-scripts` e `npm run build` em `tools/rich-text`. O consumidor do Designer não precisa de Node.js nem de CDN.

## Navegação por trecho

O [tutorial de autoria](designer.md#expressões-e-ações-por-trecho) apresenta as propriedades, os parâmetros e os callbacks de autorização. As expressões são avaliadas por registro durante a composição, antes da medição. Cada fragmento aponta para uma entrada da tabela de navegação do bloco. Trechos com destinos diferentes mantêm regiões independentes mesmo com estilos idênticos. A divisão de página e o cache preservam essas referências. O índice de seções usa a primeira ocorrência física do marcador.

A navegação desta etapa é do Viewer. Os formatos nativos, REPX e REPJSON preservam a definição. O documento preparado preserva os destinos resolvidos. A projeção RDL avisa sobre expressões de propriedades e marcadores de destino definidos no trecho. O modo estrito rejeita essas perdas. Consulte as diferenças entre as saídas na tabela a seguir.

## Fidelidade por saída

O motor determina as quebras antes de gerar a página. Cada fragmento conhece seu intervalo de caracteres, retângulo, fonte, cores e destino de navegação. O Viewer e o PDF utilizam os mesmos limites visíveis, incluindo os recortes da caixa. Os documentos editáveis usam a grade das caixas e mantêm o texto em ordem lógica.

| Saída | Comportamento | Limites |
|---|---|---|
| Viewer SVG | Busca na caixa inteira e destaca as partes da ocorrência selecionada. Usa as métricas do navegador para refinar o destaque. Copiar dentro de um bloco identificado preserva as quebras explícitas. | Se a seleção atravessar caixas ou a estrutura SVG for ambígua, vale a cópia nativa do navegador. A busca não une caixas nem páginas. |
| Viewer PNG | A pesquisa e os links utilizam a geometria dos fragmentos. | O destaque abrange o fragmento, sem seleção de caracteres na imagem. |
| PDF | Texto vetorial extraível. URLs absolutas permitidas e referências a marcadores se tornam anotações. | A abertura depende do leitor de PDF. O callback de detalhamento pertence à aplicação. |
| Impressão | Reproduz o desenho e as posições da página preparada. | A saída de impressão não mantém links interativos. O driver, as fontes e a área imprimível podem alterar o resultado. |
| Word | Trechos editáveis, fonte, tamanho, cor, negrito, itálico, sublinhado, tachado, fundo, quebras explícitas, hiperlinks e marcadores. | O Word recompõe as linhas dentro da tabela. A paginação pode mudar. |
| Excel | Uma célula por caixa em cada página, com trechos formatados. Valores escalares compatíveis mantêm o tipo. As fórmulas continuam exigindo metadados explícitos e autorização. | A célula admite um destino e um fundo. Links parciais ou distintos não são ampliados. A altura da linha é limitada a 409 pontos. Em textos longos, consulte a barra de fórmulas ou use o PDF para leitura. |

Para receber avisos de perda de representação, configure o callback do exportador.

```csharp
var exporter = new ExcelExporter(new ExcelExportOptions
{
    OnWarning = warning => Console.WriteLine($"{warning.Code} ({warning.Count})")
});
```

Os códigos `mixed-cell-links` e `mixed-cell-fills` identificam as células com destinos ou fundos incompatíveis. Um link que cobre toda a célula pode ser preservado. O analisador de relatórios usa o resolvedor de fontes configurado para indicar a propriedade exata de uma família ou variante estática ausente, por exemplo `Paragraphs[0].Runs[1].Style.Font`.

### Validação da etapa F

No teste local em Windows, uma definição em Arial gerou um documento A4 com 96 registros. A mesma gravação foi reaberta no Viewer, no exportador PDF e na impressora virtual Microsoft Print to PDF. As três páginas abrangeram os registros 1–42, 43–85 e 86–96. Os textos extraídos dos dois PDFs coincidiram página a página, incluindo o cabeçalho e o rodapé. Nos identificadores dos registros, a diferença máxima nas coordenadas extraídas ficou abaixo de 0,17 ponto na horizontal e 0,07 ponto na vertical. Na rasterização a 144 dpi, a largura diferiu em um pixel. Essa medição caracteriza o ambiente testado e não garante igualdade de pixels em outros drivers.

No Chromium, a pesquisa por `orthwi` em `Northwind` atravessou dois estilos e encontrou uma ocorrência. O link cobriu apenas `wind`. A cópia da palavra preservou sua grafia. O teste incluiu seleção por arraste, navegação pelo teclado, miniaturas e retorno pelo mapa.

A validação automatizada cobre [Viewer](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.Search.cs), [PDF e continuidade](../tests/Output/Reporting.Output.Pdf.Tests/FormattedTextTests.cs), [Word e esquema Open XML](../tests/Output/Reporting.Output.Docx.Tests/FormattedTextTests.cs) e [Excel reaberto](../tests/Output/Reporting.Output.Excel.Tests/FormattedTextTests.cs). A homologação em impressora física e a inspeção visual nos aplicativos de desktop do Office permanecem fora dessa prova.

## Incrementos e critérios de aceite

| Etapa | Trabalho | Evidência para concluir |
|---|---|---|
| **A · Contrato e prova técnica (implementada)** | Caracterizar o caminho simples. Prototipar uma frase com três estilos, um campo decimal e uma segunda linha. Comparar métricas, busca e persistência antes de congelar o contrato. | Mesmo texto e quebras no SVG e PDF com as mesmas fontes. Busca por frase atravessando negrito e reabertura do arquivo. Se falhar, corrigir o contrato antes do editor. |
| **B · Composição e paginação (implementada)** | Integrar bandas e Tablix. Tratar fontes mistas, espaços, palavras extensas, acentos combinados, alinhamento, recuos, entrelinha, quebras, listas simples, redução e crescimento. | Texto simples sem regressão. Com altura fixa, recortar conforme política da caixa. Com crescimento, mover o bloco inteiro se couber na página seguinte e respeitar a política da banda. Testar linhas mescladas e totais por mestre. |
| **C · Autoria e documento (implementada)** | Implementar Code First, Canvas, persistência nativa `.omnireport`, cache e reprodução. Testar REPX, REPJSON e RDL segundo a capacidade de cada formato. | Salvar, reabrir e comparar estrutura, estilos, texto, coordenadas e ações. RDL estrito acusa perdas. Documento físico reabre em outro processo com contador de desenho zerado. |
| **D · Designer (implementada)** | Integrar edição direta, barra de ferramentas, PropertyGrid, campos, parágrafos e histórico. Reusar editores de fonte e cor. | Testes de navegador em inglês e pt-BR, temas claro e escuro, painel de 280–320 px e tela de 393 × 852. Selecionar, formatar, cancelar, desfazer, salvar, reabrir e visualizar. |
| **E · Expressões e ações (implementada)** | Completar `fx` para propriedades aplicáveis, links e marcadores por trecho. Validar expressões por registro e ações com as políticas do host. | Campo atômico com moeda e datas, estilo condicional, link restrito ao trecho e foco de teclado. Um valor que contém marcação permanece texto. A ação do trecho tem precedência sobre a da caixa. |
| **F · Saídas e continuidade (implementada)** | Validar Viewer, PDF, impressão, DOCX e XLSX. Ampliar a validação da continuação por linhas implementada em B. | Texto de três páginas sem perdas, cabeçalhos e rodapés preservados. Testar seleção, busca, mapa e miniaturas. PDF com texto extraível, DOCX com trechos editáveis, XLSX sem colunas artificiais. Comparar impressão virtual e registrar o que depende de equipamento físico. |
| **G · Exemplos e estabilização (implementada)** | Demonstrar recibo, contrato e Tablix com campos dinâmicos. Medir tempo e memória em texto simples e misto. Atualizar documentação e preparar Wiki. | Reproduções automatizadas e comparações com a base A, verificação de dependências, testes de distribuição e roteiro público para as três formas de autoria. |

### Regras para casos difíceis

- Uma mudança de estilo não cria espaço, quebra de palavra nem limite de pesquisa. Não unir texto de caixas diferentes. Destacar os fragmentos da ocorrência na página. Pesquisa que cruza páginas fica fora do primeiro ciclo.
- Se o bloco exceder uma página útil, dividir somente em limites de linhas quando houver suporte explícito. Em bandas com vizinhos sobrepostos ou células mescladas maiores que a página, emitir diagnóstico identificando o elemento. Evitar perda silenciosa ou repetição infinita. A continuação arbitrária de estruturas complexas requer escopo separado.
- Uma expressão escalar isolada mantém o tipo original para Excel. Uma frase composta se torna uma célula de texto. Dados iniciados por sinais de fórmula permanecem texto. Manter as restrições do documento gravado.
- Na comparação visual, fixar as fontes, cultura, papel e DPI. Verificar quebras, linhas de base, texto extraído e limites. Medir diferenças de rasterização separadamente. Fonte ausente deve produzir diagnóstico quando puder alterar a composição.
- Código, testes e identificadores em inglês, uma classe por arquivo, organização por funcionalidade, documentação em português e interface localizada em inglês e pt-BR.

## Etapas posteriores

A aprovação cobre A a G, incluindo as [otimizações de Excel e paginação da G.1 e G.2](benchmarks.md#otimizações-g1-e-g2). Consulte o [tutorial dos exemplos 32 a 34](exemplos-texto-formatado.md) e os [resultados dos benchmarks](benchmarks.md#texto-formatado). A etapa H poderá converter um subconjunto documentado de HTML para parágrafos e trechos nativos. A etapa I tratará imagens em linha com recursos locais, dimensões e texto alternativo. A etapa J avaliará Markdown. RTF, listas multinível, tabelas aninhadas e suporte bidirecional completo dependem de avaliação própria.

## HTML avançado

Estudo futuro independente da importação simples. Antes de selecionar uma tecnologia, reproduzir uma fila de impressão em serviço Windows com conta restrita, sem sessão gráfica interativa. Comparar execução offline, instalação de dependências, isolamento de conteúdo, fontes e recursos, controle de rede, concorrência, consumo de memória, cancelamento, prazos, recuperação de falhas e limpeza de processos. Medir fidelidade de CSS, paginação, texto selecionável e custo de geração de PDF. Verificar reabertura do documento e entrega ao spooler sem repetir a interpretação. Não há decisão de provedor nem dependência nova de navegador nesta etapa.
