# Guia do Usuário — OmniReport

Guia completo de **todos os recursos** do OmniReport e como usá-los nos **três modos de autoria**. Para a
arquitetura interna e pontos de extensão, veja o [Guia do Desenvolvedor](developer-guide.md). Para a comparação
com RDL/concorrentes, veja [comparison.md](comparison.md).

## Sumário

1. [Conceitos](#1-conceitos)
2. [Início rápido](#2-início-rápido)
3. [Os três modos de autoria](#3-os-três-modos-de-autoria)
4. [Bandas](#4-bandas)
5. [Catálogo de elementos](#5-catálogo-de-elementos)
6. [Estilo, binding e formatação condicional](#6-estilo-binding-e-formatação-condicional)
7. [Dados: fontes, datasets, parâmetros e variáveis](#7-dados)
8. [Expressões](#8-expressões)
9. [Paginação](#9-paginação)
10. [Saída: exportadores e impressão](#10-saída)
11. [Visualizador (Blazor)](#11-visualizador-blazor)
12. [Importar do SSRS (.rdl)](#12-importar-do-ssrs-rdl)

---

## 1. Conceitos

Um relatório é um **`ReportDefinition`** imutável: `PageSetup` + **bandas** (header/detail/footer…) + **fontes
de dados** + **parâmetros**. A **paginação** (`PaginateAsync`) percorre os dados, posiciona cada elemento e
produz um `RenderedReport` (lista plana de `LayoutPrimitive` em coordenadas absolutas). Um **exportador**
(PDF, XLSX, DOCX…) ou um **renderer** (Skia/GDI) consome essa mesma sequência — o que garante saída idêntica
entre formatos.

```
ReportDefinition → PaginateAsync() → RenderedReport → Exporter/Renderer → PDF/PNG/XLSX/DOCX/…
```

## 2. Início rápido

```csharp
using Reporting.CodeFirst;
using Reporting.Output.Pdf;

var vendas = new[]
{
    new { Cliente = "Ana", Produto = "Caneta", Total = 25.00m },
    new { Cliente = "Ana", Produto = "Caderno", Total = 27.40m },
};

var report = ReportBuilder.Create("Vendas")
    .Page(p => p.A4().Portrait().Margins(20))
    .DataSource("Vendas", vendas)
    .DetailDataSet("Vendas")
    .ReportHeader(h => h.Height(15).Text("Relatório de Vendas").At(0, 0).Size(170, 12).Bold().Center())
    .Detail(d => d.Height(6)
        .Text("{Fields.Produto}").At(0, 0).Size(100, 6)
        .Text("{Fields.Total:C}").At(140, 0).Size(30, 6).AlignRight())
    .ReportFooter(f => f.Height(10).Text("Total: {Sum(Fields.Total):C}").At(0, 2).Size(170, 6).Bold().AlignRight())
    .Build();

var rendered = await report.PaginateAsync();
new SkiaPdfExporter().ExportToFile(rendered, "vendas.pdf");
```

## 3. Os três modos de autoria

Os três produzem o **mesmo** `ReportDefinition` e a **mesma** saída — escolha por conveniência, não por
limitação.

### 3.1 Code-first (fluente) — `Reporting.CodeFirst`

`ReportBuilder.Create(name)` abre a API fluente. Principais blocos:

| Método | Para quê |
|---|---|
| `.Page(p => p.A4()/.Letter()/.Custom(w,h).Portrait()/.Landscape().Margins(...).Columns(n))` | Papel, orientação, margens, multi-coluna |
| `.DataSource(name, IEnumerable)` / `.Parameter(...)` / `.Variable(...)` | Dados, parâmetros, variáveis |
| `.ReportHeader/.PageHeader/.Detail/.PageFooter/.ReportFooter(b => …)` | Bandas |
| `.DetailDataSet(name)` | Fonte que repete o detalhe. Deixar em branco gera uma ocorrência. |
| `.Group(name, "Fields.X", g => g.Header(…).Detail(…).Footer(…))` | Agrupamento |
| dentro de uma banda: `.Text/.Label/.Line/.Rectangle/.Ellipse/.Image/.Chart/.Tablix/.Barcode/.Gauge/.DataBar/.Sparkline/.Indicator/.Map/.Subreport(...)` | Elementos |
| posicionamento: `.At(x,y).Size(w,h)` (mm), estilo: `.Font(...).Bold().Center().AlignRight().Fill(...).Format(...)` | Layout e estilo |

#### Matriz consolidada na banda de detalhe

Registre as vendas e escolha a fonte no próprio Tablix. O detalhe sem fonte gera uma ocorrência e a matriz agrupa todas as vendas por loja e mês.

```csharp
var sales = new[]
{
    new { Store = "Central", Month = "Jan", Amount = 11.25m },
    new { Store = "Central", Month = "Jan", Amount = 8.75m },
    new { Store = "North", Month = "Jan", Amount = 31.50m }
};

var report = ReportBuilder.Create("Sales summary")
    .DataSource("Sales", sales)
    .Detail(d => d.Height(10)
        .Tablix(t => t.DataSet("Sales")
            .RowGroup("Fields.Store").ColumnGroup("Fields.Month")
            .Measure("Revenue", "Fields.Amount"))
        .At(0, 0).Size(160, 10))
    .Build();
```

A prévia contém uma matriz com 20,00 para Central e 31,50 para North. Para repetir a banda por loja, registre também `Stores` e acrescente `.DetailDataSet("Stores")`. Cada loja exibirá a matriz consolidada de `Sales`. Se `Stores` estiver vazia, a banda terá zero ocorrências e poderá apresentar a mensagem de ausência de registros configurada. A mesma regra vale ao reabrir definições anteriores. Nas listagens antigas que dependiam da primeira fonte registrada, informe essa fonte em `DetailDataSet`. [Exemplo com duas medidas e totais](../samples/Reporting.Samples.CodeFirst/Reports/Sample20_SalesMatrix.cs)

#### Matriz com as vendas do registro mestre

Para mostrar somente as vendas da loja atual, declare a relação após registrar as duas fontes. A banda usa `Stores` para percorrer as lojas. O Tablix usa `StoreSales` para selecionar as linhas de `Sales` cujo `StoreId` corresponde ao `Id` da loja.

```csharp
var report = ReportBuilder.Create("Sales by store")
    .DataSource("Stores", stores)
    .DataSource("Sales", sales)
    .Relation("StoreSales", "Stores", "Id", "Sales", "StoreId")
    .DetailDataSet("Stores")
    .Detail(d => d.Text("Store: {Fields.Name}").At(0, 0).Size(140, 6)
        .Tablix(t => t.DataSet("Sales").MasterRelation("StoreSales")
            .RowGroup("Fields.Category").ColumnGroup("Fields.Month")
            .Measure("Revenue", "Fields.Amount").NoRowsMessage("No sales"))
        .At(0, 7).Size(140, 12))
    .Build();
```

Com uma relação selecionada, o Tablix também pode obter a fonte filha da própria relação se `.DataSet(...)` for omitido. Filtros e ordenação da fonte filha são aplicados antes de selecionar e agrupar as vendas da loja. Uma loja sem vendas ainda imprime seu detalhe. Chaves nulas ou campos ausentes não correspondem a nenhuma linha. Uma relação desconhecida, ambígua ou incompatível gera o diagnóstico `ORL027` e deixa a matriz sem linhas.

Para exibir também o total geral, insira outra matriz no rodapé do relatório, selecione `Sales` e deixe a relação em branco. No exemplo completo, Central soma 20,00, North soma 31,50, West exibe a mensagem de ausência de vendas e o rodapé soma 51,50. [Exemplo executável](../samples/Reporting.Samples.CodeFirst/Reports/Sample23_StoreSalesMatrix.cs)

#### Paginação da matriz no Viewer e nos arquivos exportados

Na galeria Blazor, abra **24 · Consolidated sales matrix** ou **24 · Sales matrix by store**. Ambos os exemplos cruzam 12 produtos e quatro períodos e mostram o valor e a contagem em cada interseção. A largura mínima de coluna é 22 mm. O motor imprime primeiro os períodos que cabem lado a lado para a mesma faixa de produtos, depois avança às próximas linhas. As colunas de totais também participam dessa divisão.

| Exemplo | Páginas | Resultado esperado |
|---|---:|---|
| Consolidado no detalhe sem fonte | 6 | 96 vendas, total de 15.026,40 |
| Matriz no detalhe por loja e consolidado no rodapé | 19 | North soma 5.113,20, South soma 9.913,20 e West exibe a mensagem de ausência de vendas. O rodapé soma 15.026,40. |

Navegue até a última página e exporte pelos botões **PDF** e **XLSX** do próprio Viewer. O PDF conserva as páginas. O XLSX reúne os dados em uma planilha, com células numéricas para as medidas e uma quebra de impressão entre as páginas que contêm texto. A configuração de papel, escala e impressora do Excel pode introduzir quebras adicionais na impressão. [Exemplo em Code First](../samples/Reporting.Samples.CodeFirst/Reports/Sample24_PaginatedSalesMatrix.cs)

### 3.2 Low-level (records imutáveis) — `Reporting.Core`

Construa `ReportDefinition` e os elementos diretamente — ideal para geração programática ou layouts computados:

```csharp
var def = new ReportDefinition("Product label", PageSetup.A4Portrait,
    new DetailBand(40.Mm(), new EquatableArray<ReportElement>(
    [
        new LabelElement { Text = "Product", Bounds = new Rectangle(0.Mm(), 0.Mm(), 80.Mm(), 6.Mm()) },
        new BarcodeElement
        {
            Symbology = BarcodeSymbology.QrCode,
            Expression = "Fields.Sku",
            Bounds = new Rectangle(0.Mm(), 8.Mm(), 30.Mm(), 30.Mm())
        }
    ]), DataSetName: "Products"));
```

Para layouts **sem bandas** (certificados, crachás, etiquetas), fale direto com `IRenderingContext` — veja
[low-level-canvas.md](low-level-canvas.md).

### 3.3 Designer visual (Blazor) — `Reporting.Designer.Blazor`

Componente `<ReportDesigner />` WYSIWYG: toolbox arrastável, canvas com réguas/guias/zoom, **PropertyGrid
orientado a metadados** (gerado das anotações `[PropertyGrid]` do modelo — um elemento novo ganha editor
automaticamente), outline tree, browser de fontes de dados, undo/redo, edição **aninhada de Rectangle**, e
import/export `.repx`/`.repjson`. Veja [designer.md](designer.md).

> O `.repx`/`.repjson` salvo abre igual no pipeline code-first — os três modos compartilham o serializador.

## 4. Bandas

| Banda | Quando renderiza |
|---|---|
| `ReportHeader` | uma vez, no início |
| `PageHeader` | topo de cada página (`PrintOnFirstPage`/`PrintOnLastPage` controlam 1ª/última) |
| `GroupHeader` / `GroupFooter` | a cada grupo (`GroupBand` com `KeepTogether`, `RepeatHeaderOnNewPage`, `PageBreak`) |
| `Detail` | uma vez por linha de dados (`CanGrow`/`CanShrink`, `FilterExpression`, `SortExpressions`) |
| `SubDetail` | banda aninhada que itera uma relação master-detail por linha do pai |
| `PageFooter` | base de cada página (ancorada ao fundo) |
| `ReportFooter` | uma vez, no fim |

## 5. Catálogo de elementos

Todos os elementos abaixo **renderizam** na saída (PDF/PNG/SVG/HTML/DOCX). *No canvas do Designer*, os
avançados (Chart/Gauge/Tablix/Map/KPIs) aparecem hoje como **placeholder** — o render real no canvas é um
follow-up; a saída final é completa.

| Elemento | Descrição | Destaques |
|---|---|---|
| **Label** | Texto estático | sem binding |
| **TextBox** | Texto/expressão com `{expr:format}` | `TextRuns` (multi-estilo + ação por-run), `CanGrow`/`CanShrink` |
| **Line** | Linha (horizontal/vertical/diagonal) | direção + pen |
| **Rectangle** | Retângulo, **container** de filhos | cantos arredondados, clip dos filhos, hierarquia |
| **Ellipse** | Círculo/elipse | preenchimento |
| **Image** | Imagem (bytes/caminho/expressão) | `Sizing` Stretch/Fit/Fill/Native |
| **Chart** | Gráfico | **8 tipos**: Bar/Line/Pie/Area/Scatter/Radar/Bubble/Stock; multi-série; legenda |
| **Tablix** | Tabela **+ matrix/pivô** | grupos de linha/coluna aninhados, subtotais, ColSpan, `NoRowsMessage` |
| **Table** | Tabela simples bandada | header/detail/footer por coluna |
| **Barcode** | 1D + QR | Code128/39/Codabar/ITF/EAN/UPC/ISBN/ISSN + QR (ECC) |
| **Gauge** | Medidor radial/linear | Min/Max + faixas coloridas (`Ranges`) |
| **DataBar** | Barra proporcional | normaliza valor em [0..1] |
| **Sparkline** | Mini-gráfico em célula | Line/Column/Area |
| **Indicator** | Ícone KPI por estado | seta/forma/barra de rating/símbolo |
| **Map** | Mapa vetorial | Web Mercator + graticule + shapes GeoJSON + **basemap por tiles (OSM)** + marcadores |
| **Subreport** | Relatório embutido | por ID/registry ou inline; binding de parâmetros + dados |
| **Code** | Bloco C#/VB | `Code.X(...)` via pacote **opt-in** `Reporting.Expressions.Roslyn` (executa C# — só fontes confiáveis) |

## 6. Estilo, binding e formatação condicional

Capacidades **transversais** a (quase) todos os elementos:

- **`Style`** — `Font` (família/tamanho/negrito/itálico/sublinhado/tachado), `ForeColor`/`BackgroundColor`,
  `Border`, `Padding`, `HorizontalAlignment`/`VerticalAlignment`, `Format` (`C`/`N`/`P`/`d`/custom),
  `BackgroundImage`. Cores aceitam `#hex` **ou nome CSS/RDL** (Maroon/Teal/SteelBlue/… — paleta completa).
- **`PropertyExpressions`** — bind **qualquer propriedade** a uma expressão (ex.: `Style.ForeColor` =
  `=IIf(Fields.Total<0,"Red","Black")`), estilo-SSRS. Funciona nos 5 caminhos (model/serial/3 modos).
- **`ConditionalFormats`** — merge aditivo de estilo por condição (negativo-em-vermelho, zebra, semáforo).
- **`Action`** — hyperlink, bookmark-link ou drillthrough (no PDF/HTML viram links navegáveis).
- **`Visible`** aceita um booleano ou uma expressão pelo botão **fx**. A expressão decide a visibilidade de cada ocorrência durante a preparação do relatório.
- **`Bookmark`/`DocumentMapLabel`** — âncoras e mapa do documento (TOC).
- **`CanGrow`/`CanShrink`** — o elemento (e a banda, com opt-in) cresce/encolhe conforme o conteúdo.

## 7. Dados

### Fontes — `Reporting.DataSources` + provedores

- **In-memory**: `IEnumerable<T>` (acesso a membros aninhados pré-compilado), `DataTable`.
- **SQL** via `AdoNet` (provider-agnóstico): SQLite, PostgreSQL, SQL Server, MySQL, Oracle.
- **Semi-estruturado**: JSON, XML, WebService (REST/SOAP), FileSystem.
- Registre via `.DataSource(name, data)` (code-first) ou `AddReporting(...).AddDataSource(...)` (DI).

### DataSets, campos e relações

- `Fields` (inferidos ou declarados), `CalculatedFields` (expressão por linha), `Filters`, `SortExpressions`.
- **Master-detail**: `Relations` (pai→filho) consumidas pela `SubDetailBand`.

### Parâmetros e variáveis

- **`ReportParameter`** tipado: `DataType`, `DefaultValue`, `AvailableValues` (estáticos ou por query),
  multi-valor, `Nullable`, `Hidden`.
- **`ReportVariable`** com escopo Row/Group/Report.

## 8. Expressões

Sintaxe: `Fields.X`, `Parameters.X`, `Globals.PageNumber/TotalPages/ReportName/Language`, `ReportItems.X`.
Em templates de texto: `{Fields.Total:C}`.

- **Agregados** (com escopo Report/Page/Group/Running): `Sum`, `Avg`, `Count`, `CountDistinct`, `Min`, `Max`,
  `First`, `Last`, `RunningTotal`/`RunningValue`, **`Var`/`VarP`/`StDev`/`StDevP`**.
- **Lookup cross-dataset**: `Lookup`, `LookupSet`, **`MultiLookup`** (vetorizado).
- **Posicionais**: `RowNumber`, `CountRows`, `Previous`.
- **Funções VB/SSRS**: texto (`Left`/`Right`/`Mid`/`InStr`/`Replace`/`Trim`/`Format`/…), data
  (`Today`/`Now`/`DateAdd`/`DatePart`/`Year`/`Month`/…), formatação (`FormatCurrency`/`FormatNumber`/
  `FormatPercent`/`FormatDateTime`), matemática e lógica (`IIf`, `Switch`, `Choose`).
- **Conversão automática** de expressões VB-SSRS no import (`Fields!X.Value` → `Fields.X`, `&` → `Concat`,
  `Like` infixo → `Like(...)`).

Detalhes em [expressions.md](expressions.md).

## 9. Paginação

`PaginateAsync()` faz **duas passadas** quando necessário (para `Page.Total` e para gating de última página).
Recursos:

- **Multi-coluna (snake)** — `Columns(n)`; contínuo (rolo térmico) força coluna única.
- **`PrintOnFirstPage`/`PrintOnLastPage`** — suprime header/footer na 1ª/última página.
- O detalhe de fluxo acomoda os controles que crescem. Com **`CanShrink`** ativo, o detalhe também pode encolher e aproximar o próximo registro. [Altura do detalhe por registro](#altura-do-detalhe-por-registro)
- **Split de banda por elemento** — uma banda mais alta que a página é fatiada elemento-a-elemento entre
  páginas (cada elemento permanece inteiro); um único elemento maior que a página é emitido inteiro (sem loop).
- **`PageBreak`** (Start/End/StartAndEnd) em Detail/Group; **`KeepTogether`**; **`RepeatHeaderOnNewPage`**.

## 10. Saída

### Exportadores — `IReportExporter` (registry plugável)

O contrato `IReportExporter` está no pacote `Reporting.Output` (namespace `Reporting.Output`); cada formato é um
pacote próprio que depende dele.

| Formato | Classe | Notas |
|---|---|---|
| **PDF** | `SkiaPdfExporter` | vetorial, texto selecionável, bookmarks, metadados, papel térmico contínuo |
| **PNG/Imagem** | `PngImageExporter` | raster por página ou composto |
| **SVG** | `SvgExporter` | vetorial |
| **HTML** | `SvgHtmlExporter` | SVG embutido + overlay de links/document-map (a11y) |
| **XLSX** | `ExcelExporter` | fórmulas `=SUM`, zebra, freeze (via ClosedXML) |
| **DOCX (Word)** | `DocxExporter` | tabela editável + imagens inline + **charts rasterizados** |
| **CSV** | `CsvExporter` | RFC 4180 |
| **Markdown** | `MarkdownExporter` | GFM + front-matter |
| **JSON** | `JsonExporter` | schema determinístico (snapshot/RAG) |

```csharp
new DocxExporter().ExportToFile(rendered, "vendas.docx");
new ExcelExporter().ExportToFile(rendered, "vendas.xlsx");
```

### Impressão — `IReportPrinter`

- **`WindowsSpoolerPrinter`** (net10.0-windows): vetorial, duplex, bandejas, page-ranges, "Print to PDF".
- **`EscPosPrinter`**: térmica 58/80 mm, 203 dpi, TCP/serial/USB (Bematech/Daruma/Elgin/Epson). Veja
  [printing.md](printing.md).

## 11. Visualizador (Blazor)

`<ReportViewer />` (`Reporting.Viewer.Blazor`): navegação de páginas, zoom, toolbar de export/print. Roda em
Blazor Server e WASM. Veja o quickstart no [README](../README.md#hospedando-em-aspnet-core--blazor--maui).

No seletor **Zoom**, **Fit width** encaixa a largura da folha e permite rolar na vertical. **Fit page** mostra a folha inteira, respeitando a largura e a altura disponíveis abaixo da barra de ferramentas. Ambos acompanham o redimensionamento do painel e a troca de página. Para controlar a altura da área de leitura, dê uma altura ao contêiner do Viewer.

Escolher um percentual volta ao zoom manual. Os botões **+** e **−** e os mesmos atalhos, com foco na área de leitura, partem do tamanho exibido e variam o zoom em 25 pontos percentuais, entre 25% e 400%. No modo manual, redimensionar o painel preserva o percentual escolhido.

O padrão continua sendo o zoom manual de 100%. Para abrir um relatório já ajustado, use `ReportViewerOptions.InitialZoomMode` com `ReportViewerZoomMode.FitWidth` ou `ReportViewerZoomMode.FitPage`. A configuração vale tanto para `Report` quanto para `PreparedReport`.

### Filtrar um relatório e abrir os lançamentos de uma célula

Na aplicação de exemplo, abra **25 · Interactive sales** e escolha **Run report**. No diálogo, selecione a região e a loja. A troca de região atualiza as lojas disponíveis. Os filtros de vendas permitem escolher a data e a hora inicial e informar um valor mínimo por lançamento. **Apply and run** executa a consulta. **Cancel** ou **Esc** descarta as alterações. Se a execução falhar, o diálogo permite ajustar os filtros ou tentar novamente.

Durante a leitura, **Parameters…** reabre o diálogo com os últimos valores aplicados. A página, o zoom e o documento ficam disponíveis depois de cancelar. **PDF**, **Print** e a abertura de uma célula usam o documento que está sendo lido. No detalhe, **Back to report** volta à página e ao zoom da matriz.

#### Valores enviados pela aplicação

| Situação | Configuração em `ReportViewerSource` | Comportamento |
|---|---|---|
| Sugerir uma loja | `InitialValues` | O leitor pode alterar o valor de um parâmetro visível. |
| Fixar a empresa da sessão | `FixedValues` com `new(companyId)` | A aplicação determina o valor utilizado nas consultas de opções, na preparação e no detalhe. O campo fica oculto. |
| Exibir a loja fixa | `FixedValues` com `new(storeId, ShowInDialog: true)` | O diálogo exibe o valor para consulta. Um parâmetro marcado como `Hidden` no modelo continua oculto. |
| Organizar muitos campos | `ParameterGroups` | Associe nomes de parâmetros a títulos como “Localização” ou “Período”. A lista tem rolagem independente e os botões ficam no rodapé. |

Quando todos os parâmetros são fixos ou ocultos e o Viewer recebe somente a fonte, a preparação é automática. Com um documento inicial em `Report` ou `PreparedReport`, a leitura começa pelo documento entregue. Se houver valores fixos visíveis, **Parameters…** permite consultá-los. Experimente `/report/interactive-sales?preset=store` para abrir a matriz da loja Manaus diretamente.

```csharp
var source = new ReportViewerSource
{
    Parameters = report.Definition.Parameters,
    InitialValues = new Dictionary<string, object?> { ["Store"] = "Manaus" },
    FixedValues = new Dictionary<string, FixedReportParameter>
    {
        ["Region"] = new("North", ShowInDialog: true)
    },
    ParameterGroups = new Dictionary<string, string> { ["Store"] = "Location", ["Region"] = "Location" },
    PrepareAsync = (values, token) => new ReportPaginator().PrepareAsync(new PaginationRequest
    {
        Definition = report.Definition,
        DataSources = report.DataSources,
        Parameters = values
    }, cancellationToken: token),
    ResolveValuesAsync = (domain, values, token) =>
        ParameterValueResolver.ResolveAsync(domain, report.DataSources, values, token)
};
```

Mantenha a instância de `ReportViewerSource` enquanto o contexto do relatório for o mesmo. Ao mudar de empresa ou pedido, forneça uma nova instância construída com o contexto autorizado pela aplicação. Datas usam calendário (`DateOnly`) ou calendário com hora (`DateTime`). Quando o parâmetro é `DateTimeOffset`, informe data, hora e deslocamento em formato ISO, por exemplo `2026-12-05T14:30:00-03:00`. Para valores decimais livres use vírgula ou ponto como separador decimal, sem separador de milhares. Campos com lista de valores usam as opções do relatório, inclusive quando aceitam várias escolhas. [Integração em Blazor](../samples/Reporting.Samples.BlazorServer/Components/Pages/InteractiveSalesPage.razor.cs)

Para habilitar o detalhe, declare no Tablix uma ação de relatório com os mapeamentos de parâmetros. O Viewer oferece a ação em interseções com registros quando os valores mapeados são definidos e coincidem em todos os lançamentos da célula. A aplicação recebe o destino em `OpenDetailAsync`, autoriza o acesso e aplica os parâmetros ao preparar o relatório de destino. O Viewer descarta os documentos devolvidos pelos callbacks ao substituí-los ou fechar o componente. Um documento passado pela propriedade `PreparedReport` continua sob responsabilidade da aplicação. [Exemplo em Code First](../samples/Reporting.Samples.CodeFirst/Reports/Sample25_InteractiveSales.cs)

## 12. Importar do SSRS (.rdl)

```csharp
var def = new Reporting.Serialization.RdlImporter().ImportXml(rdlXmlString, reportName: "Vendas");
// Perdas conhecidas ficam em def.Metadata["ImportWarnings"] (nunca descarte silencioso).
```

O importador cobre ~80% de um `.rdl` real (DataSets, Tablix flat+matrix, Chart/Gauge/Subreport,
CustomReportItem, estilo, cores nomeadas, cultura, formatação condicional). O que é lossy gera **aviso
explícito**. Detalhes e limites em [rdl-spec-compliance.md](rdl-spec-compliance.md) e
[comparison.md](comparison.md).

## Fundo e visibilidade de uma banda

No Designer, clique com o botão direito na faixa da banda e abra **Propriedades da banda**. Em **Aparência**, escolha uma **Cor de fundo** ou use **fx** para calcular a cor. Para ocultar registros, use **fx** ao lado de **Visível**. O editor permite testar a expressão no registro selecionado. Remover a expressão recupera o valor fixo.

Por exemplo, uma banda de detalhe vinculada a `Items` pode alternar a cor de acordo com a posição do registro. A mesma definição em Code First fica assim.

```csharp
var report = ReportBuilder.Create("Stock")
    .DataSource("Items", new[] { new { Name = "Pen", Quantity = 1 },
                                new { Name = "Paper", Quantity = 2 } })
    .DetailDataSet("Items")
    .Detail(b => b.Height(8)
        .Band.Visible("Fields.Quantity > 0")
        .Band.BackgroundColor("IIF(RowNumber() % 2 = 0, '#DDEEFF', '#FFFFFF')")
        .Text("{Fields.Name}").Bounds(0, 0, 50, 6))
    .Build();
```

`b.Band.BackgroundColor(...)` define o fundo da faixa. Para destacar somente uma caixa, encadeie `.BackgroundColor(...)` após `.Text(...)`. O fundo da caixa tem precedência na sua área. `RowNumber()` conta registros da fonte, inclusive os ocultados por `Visible`. Por isso, após ocultar registros, duas linhas exibidas podem ter a mesma cor. Para alternar pela sequência de dados filtrados, aplique um filtro à fonte antes da paginação.

O REPX e o REPJSON preservam a fórmula e o valor literal. Nos arquivos próprios, o caminho da banda é `BackgroundColor`, o do elemento é `Style.BackgroundColor` e o de visibilidade é `Visible`. O Excel aplica os fundos sólidos opacos nas linhas e colunas identificadas na planilha, incluindo células vazias entre colunas existentes.

## Altura do detalhe por registro

Use **Altura (mm)** para reservar espaço para cada registro do detalhe principal em fluxo. No Designer, clique com o botão direito na faixa **Detalhe**, abra **Propriedades da banda → Layout** e clique em **fx** ao lado da altura. Digite, por exemplo, `IIF(Fields.Quantity > 10, 18, 8)`. **Testar** mostra a altura nominal do registro selecionado, arredondada à precisão da unidade interna (milésimo de polegada). **Aplicar** grava a fórmula. A altura fixa continua disponível ao remover a expressão.

Em Code First, a mesma configuração usa a sobrecarga de `Height` com uma expressão.

```csharp
var report = ReportBuilder.Create("Dispatch")
    .DataSource("Items", new[]
    {
        new { Quantity = 4, Description = "Blue pen" },
        new { Quantity = 12, Description = "Notebook with a reinforced cover and numbered pages" }
    })
    .DetailDataSet("Items")
    .Detail(band => band.Height(8).Height("IIF(Fields.Quantity > 10, 18, 8)")
        .Text("{Fields.Description}").Bounds(0, 0, 35, 5).ElementCanGrow())
    .Build();
```

- **Altura nominal e espaço ocupado.** O motor avalia a expressão no contexto do registro visível e então mede os controles. Uma caixa de texto com `CanGrow` pode ultrapassar a altura nominal. O detalhe acomoda esse conteúdo mesmo com o `CanGrow` da banda desativado. Se o registro inteiro couber em uma página nova, mas exceder o espaço livre na página atual, ele começa na próxima coluna ou página. A prévia e o PDF usam essa mesma decisão.
- **Encolhimento.** O `CanShrink` da caixa permite reduzir a caixa ao conteúdo. O `CanShrink` da banda permite reduzir o espaço até o controle visível mais baixo, quando há conteúdo mensurável. Uma banda com Tablix ou retângulo com filhos conserva a altura nominal como mínimo. O Designer preserva as opções da banda e dos controles ao abrir e salvar o relatório.
- **Valores da expressão.** Use um número finito em milímetros, maior ou igual a zero, ou uma medida `Unit` devolvida por uma função da aplicação. Texto, valor nulo, altura negativa ou fora do intervalo da unidade geram um erro em `Detail.Height`. A altura é calculada antes de escolher a página. Referências à página, ao total de páginas ou a `ReportItems`, inclusive por variáveis declaradas, são rejeitadas nessa fase.
- **Etiquetas.** Em folhas de etiquetas, a altura física e o espaçamento da folha determinam o passo entre registros. A expressão fica guardada e volta a ser usada ao retornar ao detalhe de fluxo. Cabeçalhos, rodapés e subdetalhes continuam com a configuração de altura própria.

O REPX e o REPJSON preservam a altura fixa e a expressão da propriedade `Height`. No Code First, chamar `Height(8)` depois de `Height("...")` remove o vínculo e restaura uma altura fixa de 8 mm.

## Validação das expressões por fase

O botão **Validar** do editor **fx** verifica se a propriedade pode usar os valores citados na fórmula. **Testar** verifica a mesma regra antes de avaliar o registro. **Aplicar** mantém o editor aberto quando a dependência é inválida. Ao abrir um REPX com um erro existente, use **Validar expressões** ou abra a prévia para ver a propriedade e o caminho até a causa.

| Fase | O que está disponível | Exemplo |
|---|---|---|
| Preparação | Valores literais e parâmetros já preparados. Um valor fornecido pela aplicação substitui a fórmula padrão daquele parâmetro. | Um parâmetro pode usar `Parameters.BaseHeight + 2` se `BaseHeight` já estiver preparado. |
| Configuração da página | Contexto anterior aos registros. O catálogo identifica os membros de `PageSetup` nessa fase. | O validador aceita um parâmetro para uma medida e rejeita `Fields.Quantity`. A autoria de margens e papel por **fx** continua prevista no roadmap. |
| Dados do relatório | Conjunto de registros para agregados de variáveis de escopo de relatório. | `Sum(Fields.Quantity)` pode usar todos os registros. Uma leitura direta de `Fields.Quantity` exige uma linha corrente. |
| Instância | Registro ou grupo já aberto, antes de decidir a posição final. | Um campo calculado ou uma variável por registro pode alimentar uma propriedade. Se ela participar da medição, suas dependências também precisam estar disponíveis no layout. |
| Layout | Dados e variáveis do registro ou grupo disponíveis para decidir posição, visibilidade e tamanho. | `IIF(Fields.Quantity > 10, 18, 8)` pode definir `Detail.Height`. `Page.Total` e `CountRows('Page')` dependem da paginação. |
| Desenho | Página, total final de páginas e valores de caixas de texto já emitidas. | `IIF(Page.Number = Page.Total, '#DDFFDD', '#FFFFFF')` pode definir a cor de fundo. |

Uma caixa de texto com tamanho fixo pode exibir `Página {Page.Number} de {Page.Total}`. Ao habilitar `CanGrow` ou `CanShrink`, o texto participa da medição e passa pelas regras de layout. A mesma verificação alcança os trechos formatados do texto. Para um agregado cujo escopo vem de um parâmetro, o validador considera o valor literal ou fornecido pelo host. Se a escolha da página depender de um escopo que só será conhecido ao executar a fórmula, a medição apresenta um diagnóstico.

Uma regra de formatação condicional que muda a fonte de uma caixa expansível também participa da medição. Se a regra mudar somente a cor, ela pode consultar o total de páginas no desenho.

Se `Detail.Height` usar `Variables.RowHeight` e essa variável depender de um campo calculado que volta a usar `Variables.RowHeight`, o diagnóstico mostra o ciclo inteiro.

```text
Detail.Height (Layout): dependência circular: Detail.Height -> Variables.RowHeight -> Fields.Orders.Size -> Variables.RowHeight.
```

O Code First aplica a mesma validação ao paginar. Uma aplicação que oferece seu próprio editor pode consultar os diagnósticos antes de abrir a fonte de dados ou executar scripts.

```csharp
var validator = new LayoutExpressionValidator(
    report.Definition,
    new Dictionary<string, object?>(),
    new ExpressionCompiler());

foreach (var diagnostic in validator.Validate())
{
    Console.WriteLine(diagnostic.Format());
}
```

`LayoutExpressionValidator` e `ExpressionCompiler` pertencem a `Reporting.Expressions`. Passe ao validador as mesmas substituições de parâmetros usadas na execução. Na paginação, a primeira falha lança `LayoutExpressionValidationException`; sua propriedade `Diagnostic` expõe a propriedade afetada, a fase, o código e a cadeia de referências. A verificação acompanha os argumentos de funções `Code.*`. O retorno da função e os valores de fontes sem esquema declarado são conhecidos durante a execução.
