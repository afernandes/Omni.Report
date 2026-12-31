# Import de `.rdl` (SSRS)

`RdlImporter` lê um arquivo **RDL** (Report Definition Language, o XML do SQL Server Reporting
Services) e produz um `ReportDefinition` normal do OmniReport — que renderiza na engine, abre no
Designer e é equivalente ao que o code-first / low-level produziriam. É a "compatibilidade RDL"
literal: o caminho de migração SSRS → OmniReport.

## Extensão opcional

O projeto [Reporting.Serialization.Rdl](../src/Reporting.Serialization.Rdl/Reporting.Serialization.Rdl.csproj)
contém o importador e o exportador. Referencie esse projeto ou o pacote local
`AndersonN.Omni.Report.Serialization.Rdl` da mesma versão do motor apenas nos aplicativos
que precisam de RDL. O namespace público continua sendo `Reporting.Serialization`.

No Designer Blazor, registre o adaptador antes de criar a aplicação.

```csharp
using Reporting.Serialization;

builder.Services.AddSingleton<IRdlAdapter, RdlAdapter>();
```

Sem esse registro, o menu Arquivo e a paleta de comandos omitem as operações RDL.
A biblioteca de serialização nativa continua atendendo aos formatos OmniReport, REPX e REPJSON.
Para operar fora da interface, use diretamente `RdlImporter` e `RdlExporter`. Um estado independente
também aceita `new DesignerState { RdlAdapter = new RdlAdapter() }`.

## Idioma e traduções

O elemento `Report.Language` preserva a cultura declarada no modelo. Quando ausente, permanece
ausente. Uma expressão como `=User!Language` é preservada sem execução e produz
`RDL_LANGUAGE_EXPRESSION`. Cultura desconhecida produz `RDL_LANGUAGE_INVALID`.
A cultura invariável não tem representação equivalente e gera aviso ao exportar.

O OmniReport grava o catálogo versionado em `omni:Globalization`, dentro de
[Report.CustomProperties](https://learn.microsoft.com/en-us/openspecs/sql_server_protocols/ms-rdl/808ac55d-030d-4607-b7a8-ac97ea52b595).
A propriedade `omni:ElementId` mantém as chaves associadas aos componentes representáveis.
O SSRS não executa o catálogo nem a função `Tr()`. A exportação informa `RDL_GLOBALIZATION`
e o modo estrito bloqueia a escrita. Editores externos podem remover propriedades personalizadas.
Preserve o arquivo nativo como origem de autoria.

O catálogo aceita até 20 mil traduções e 4.194.304 caracteres de JSON. Catálogos inválidos,
duplicados, excessivos ou com versão desconhecida geram `RDL_GLOBALIZATION_INVALID`.
No modo permissivo, o adaptador descarta o catálogo afetado por inteiro.

## Uso

```csharp
using Reporting.Serialization;

var def = new RdlImporter().Import(File.OpenRead("Vendas.rdl"), reportName: "Vendas");
// ou: new RdlImporter().ImportXml(xmlString);

// É um ReportDefinition comum — renderiza, serializa em .repx/.repjson, abre no Designer.
var pdf = await new ReportEngine().RenderAsync(def, dataSources);
```

## Migração estrita e filtros de conjunto

Na exportação de uma matriz com `MasterRelation`, o RDL gerado perde a seleção dos filhos pela chave do mestre. O exportador emite um aviso com o nome da relação. Use `.repx` ou `.repjson` para preservar esse vínculo.

**Matrizes paginadas.** O exportador grava as propriedades RDL nativas de repetição de cabeçalhos e, quando ativada, de tentativa de manter a matriz na mesma página. A largura mínima de coluna usada pelo Omni para dividir a matriz horizontalmente fica na extensão `omni:MinColumnWidth`. A igualdade de paginação foi conferida na reabertura pelo Omni. No RDL externo, a ausência de `RepeatColumnHeaders` indica falso. O leitor reconhece também a convenção dos arquivos gerados anteriormente pelo Omni. [Especificação de RepeatColumnHeaders](https://learn.microsoft.com/en-us/openspecs/sql_server_protocols/ms-rdl/d8430e35-305d-4516-a55a-4cc3a2f8e2f6) · [Especificação de KeepTogether](https://learn.microsoft.com/en-us/openspecs/sql_server_protocols/ms-rdl/274005e1-d2ab-4376-b6ef-be8cacc72424)

| Diagnóstico | Consequência da migração permissiva |
|---|---|
| `RDL_DETAIL_SCOPE` | Os componentes de um detalhe vinculado que não pode ser reconstruído como tabela simples passam ao corpo estático. A repetição por registro ou grupo se perde. |
| `RDL_MATRIX_RELATION` | O RDL conserva a fonte filha conhecida da matriz, inclusive quando ela foi inferida pela relação. O recorte por mestre se perde. |
| `RDL_FOOTER_SCOPE` | A matriz do rodapé passa ao corpo e perde a posição após o detalhe. |
| `RDL_NESTED_SCOPE` | O importador não reproduz o escopo da região que contém um Tablix aninhado. |
| `RDL_MATRIX_ROW_HEADERS` | O arquivo pede a supressão dos cabeçalhos de linha na continuação horizontal. O Omni os repete. |

Para uma matriz por mestre, use `.repx` ou `.repjson` quando a seleção por loja precisar ser preservada. A validação do incremento C incluiu o XSD oficial RDL 2016/01 e a conferência de células, coordenadas e páginas após reabrir o consolidado.

O modo padrão continua aceitando migrações parciais. Na leitura, consulte `Metadata["ImportWarnings"]` se a chave existir. Na escrita, consulte `RdlExporter.Warnings`. O Designer também exibe os avisos. Para rejeitar a migração quando houver qualquer aviso, ative o modo estrito.

```csharp
using Reporting.Serialization;

using var input = File.OpenRead("sales.rdl");
var importer = new RdlImporter { StrictMode = true };
var definition = importer.Import(input, "Sales");
new RepxSerializer().SaveToFile(definition, "sales.repx");
```

`new RdlExporter { StrictMode = true }` aplica a mesma política em `Load` e `Save`. No Blazor, use `<ReportDesigner StrictRdlMigration="true" />`. A rejeição lança `RdlMigrationException` com a lista `Diagnostics`. No Designer, a rejeição preserva a aba atual e impede o download de um RDL com perdas. Na API, `Save` valida antes de escrever no fluxo e `SaveToFile` valida antes de abrir o arquivo de destino. Se o chamador abrir um arquivo com `File.Create` por conta própria, o conteúdo já poderá ter sido apagado.

```mermaid
flowchart LR
    A[Leitura do RDL] --> B{Há avisos?}
    B -->|Sim, modo estrito| C[Rejeitar com diagnósticos]
    B -->|Não ou modo padrão| D[Definição nativa]
    D --> E[Filtrar e ordenar cada conjunto]
    E --> F[Relacionamentos, Lookup e Tablix]
    E --> G[Detalhe e grupos com seus próprios filtros]
    F --> H[Páginas para o Viewer e exportadores]
    G --> H
```

| Operador RDL | Comportamento no conjunto de dados |
|---|---|
| `Equal` | Compara com um valor. Valores nulos são iguais entre si. As comparações textuais usam a cultura do relatório. |
| `In` | Aceita vários valores e parâmetros com múltiplas opções. Cada linha aparece uma única vez, mesmo se houver opções repetidas. |
| `Between` | Inclui os dois limites. Um valor ou limite nulo não satisfaz a condição. |
| `TopN` | Seleciona as linhas com os maiores valores e inclui todos os empates na posição N. Preserva a ordem de entrada até a ordenação explícita. N deve ser inteiro de 0 a 2.147.483.647. Zero produz um conjunto vazio. Um parâmetro inválido impede a geração. |

Os filtros são aplicados na ordem declarada. Para obter os dois maiores pedidos de um cliente, coloque o filtro de cliente antes de `TopN`. A ordem inversa procura o cliente entre os dois maiores pedidos de todo o conjunto. [Referência dos operadores no MS-RDL](https://learn.microsoft.com/en-us/openspecs/sql_server_protocols/ms-rdl/aeabd6cf-dda9-4abc-accc-302948402c07)

**Limites e compatibilidade**

- Os consumidores de um conjunto, inclusive os de fontes secundárias, compartilham as linhas filtradas. Filtros nativos de detalhe e grupo continuam locais. Filtros RDL de região ou grupo ainda sem conversão geram `RDL_FILTER_SCOPE`. Operadores não suportados, valores ausentes e configurações explícitas de comparação sem suporte geram `RDL_FILTER`.
- Os formatos `.repx` e `.repjson` mantêm a expressão editável e a estrutura RDL em `Metadata["RdlFilters:" + nomeDoConjunto]`. A escrita de RDL só reutiliza essa estrutura se corresponder à expressão atual. Uma expressão criada ou alterada sem representação RDL gera aviso. Avisos anteriores de importação também impedem a exportação estrita.
- Relatórios antigos continuam abrindo. Filtros existentes passam a valer também para regiões que antes liam as linhas sem filtragem. Se uma importação antiga descartou o filtro, reimporte o RDL original. Os formatos nativos não permitem deduzir um filtro ausente.
- O modo estrito bloqueia **perdas diagnosticadas**. Não valida todo o esquema RDL, o dialeto VB, as credenciais nem o resultado das consultas. Confira registros e totais com dados de referência antes de publicar.

## O que é importado (1º corte)

- **Página**: `PageWidth`/`PageHeight` + margens + `<Columns>`/`<ColumnSpacing>` (layout em colunas
  jornal/snake; o paginador flui o detalhe coluna-a-coluna). Tamanhos RDL (`21cm`, `2.5in`, `20pt`, `10mm`,
  `96px`) são convertidos; um valor **sem unidade** é tratado como não-especificado (a engine usa o
  default) — o schema RDL exige unidade.
- **Parâmetros**: nome, `DataType`→tipo CLR, `Prompt`, `Nullable`→`Required` (um parâmetro com
  `DefaultValue` não é obrigatório), `MultiValue`, `DefaultValue`, e **Available Values**:
  - estático: `<ValidValues><ParameterValues><ParameterValue><Value>/<Label>`;
  - query: `<ValidValues><DataSetReference><DataSetName>/<ValueField>/<LabelField>`.
- **Report items** livres em `Body` (→ banda ReportHeader), `PageHeader` e `PageFooter`:
  - `Textbox` → `TextBox` (se o valor for expressão `=…`) ou `Label` (texto literal); um Textbox com
    **vários `<TextRun>`** (formatação mista numa caixa) → `TextBox.TextRuns` (valor + `<Style>` + `<ActionInfo>`
    por-run; parágrafos separados por quebra de linha; `Expression` de fallback concatena os runs). O render
    desenha os runs concatenados com o estilo do TextBox — estilo visual por-run e hotspot de ação por-run são
    follow-up; `MarkupType=HTML` é achatado com aviso;
  - `Line` (direção Horizontal/Vertical/diagonal inferida dos bounds — altura ~0 = régua horizontal,
    largura ~0 = vertical; antes toda linha virava diagonal), `Rectangle` como **container**: a forma +
    `<ReportItems>` aninhados viram `RectangleElement.Children` com **bounds relativos** ao retângulo
    (preservando a hierarquia; recursivo p/ retângulos dentro de retângulos), em vez de achatar os filhos em
    coordenadas absolutas na banda. O render desenha o fundo e depois os filhos por cima, **recortando o
    overflow** ao retângulo em todos os backends (Skia raster/PDF/PNG/SVG, GDI; HTML herda via o visual
    embutido); o recorte respeita o bounding box (cantos arredondados no clip são follow-up),
  - `Image` `External` (path/expr), `Embedded` (bytes inline) e `Database` (`<Value>` expressão → bytes do
    campo, vira `Source=Expression`); `<Sizing>` → `ImageSizing` (`Fit`→Stretch, `FitProportional`→Fit,
    `Clip`→Native; `AutoSize`/ausente → Fit, o default do model — sem equivalente de "crescer o item").
- **Data viz**: `<Chart>` → `ChartElement` (tipo da 1ª série, categoria da hierarquia, uma `ChartSeries`
  por série com valor do 1º DataValue); `<GaugePanel>` → `GaugeElement` (Radial/Linear + valor do 1º
  ponteiro); `<Subreport>` → `SubreportElement` (ReportName→ReportId + Parameters→ParameterBindings).
  `<Map>` e `<CustomReportItem>` (DataBar/Sparkline/Indicator) → aviso em `Metadata["ImportWarnings"]`.
- **Tablix tabela plana** (`<Tablix>` Table/List sem grupo dinâmico em nenhum eixo — colunas estáticas +
  linha Details):
  - quando é o **único** item do Body (e a página não tem `<PageHeader>`) → **decompõe em bandas**: a linha
    de cabeçalho vira uma banda **PageHeader** (Labels, repete por página) e a linha de detalhe vira a
    **DetailBand** (1 `TextBox` por coluna, `DataSetName` do Tablix), de modo que a tabela **pagina
    nativamente** e repete o cabeçalho — em vez de um bloco único. Colunas posicionadas por largura absoluta,
    reescaladas para caber na largura do Tablix; `<Style>`/Format por célula preservados.
  - caso contrário (Body com outros itens) → `TablixElement` no modo tabela: célula `(0,c)` = header label,
    `(1,c)` = detalhe TextBox, `<TablixColumns>`/`Width` → `ColumnWidths` (pesos relativos).
    O `<PageBreak><BreakLocation>` (Start/End/StartAndEnd; e o legado RDL 2005 `PageBreakAtStart`/`AtEnd`) do
    Tablix vira `DetailBand.PageBreak` (quebra de página antes/depois — ex.: "cada grupo em sua página").
    O `<TablixCell><ColSpan>` (mescla horizontal) é importado: na banda decomposta a célula mesclada vira um
    elemento mais largo (cobre N colunas); no `TablixElement` (fallback) vira `TablixCell.ColumnSpan`. Uma tabela com cabeçalho composto ou um grupo de detalhes com várias linhas estáticas permanece como um `TablixElement`. As mesclagens explícitas em `CellContents` conservam sua posição no cabeçalho ou no detalhe.
  - Header vs detalhe classificados pela hierarquia de linha (o membro com `<Group>` é o detalhe). Híbrido
    tabela+matriz e cabeçalhos ou rodapés de grupos dinâmicos exigem tratamento próprio;
    múltiplas DetailBands (várias data regions no Body) também (cai no `TablixElement`).
- **Tablix matrix/crosstab** (`<Tablix>` com hierarquias dinâmicas de linha **e** coluna) → `TablixElement`:
  `TablixRowHierarchy`/`TablixColumnHierarchy` (membros com `<Group><GroupExpression>`, recursivo p/ níveis
  aninhados, + sort do membro) → `RowGroups`/`ColumnGroups`; `<TablixCorner>` → célula `(0,0)`;
  valor do `<TablixBody>` → célula de corpo `(1,1)`; `DataSetName`. Híbrido tabela+matrix e span por-célula
  são follow-up — um aviso vai em `Metadata["ImportWarnings"]` (nunca silencioso).
- **Tablix `<NoRowsMessage>`** (literal ou `=expressão`) → `TablixElement.NoRowsMessage`, em ambos os modos
  (tabela plana e matrix). No render, um dataset vazio mostra a mensagem centralizada no lugar da grade
  (expressões são avaliadas).
- **DataSets** (`<DataSets><DataSet>`) → `DataSourceDefinition` (metadados de binding; a execução da query
  fica delegada ao host `IReportDataSource`): `<Fields>` → `DataField` (campos com `<Value>` viram
  `CalculatedField`), `<Filters>` → `FilterExpression` com predicados e seleção por posição, `<SortExpressions>`,
  `<Query>` → a **convenção viva do Designer** (`_sql`/`_storedProc`/`param:@x` em `Parameters`), a mesma
  que `DesignerDataSource`/`DataSourceFactory` consomem — então a query importada **abre no editor de fonte
  de dados e executa** (`CommandType=StoredProcedure`→`_storedProc`; `<QueryParameter>` `=Parameters!P.Value`
  → bind ao parâmetro P, valor literal → literal; um valor de **expressão** não-paramétrica, ex. `=Today()`,
  é congelado como literal **com aviso**). `CommandType=TableDirect` é tratado como texto.
- **Report-level**: `<EmbeddedImages>` → bytes inline (um `<Image Source="Embedded">` resolve a
  `ImageElement` com `InlineData`); `<CustomProperties>` → `Metadata`; `<Code>` (módulo VB report-level)
  preservado em `Metadata["RdlCode"]` (execução é follow-up); `<Language>` → `Metadata["Language"]` (cultura);
  `<Description>`/`<Author>`/`<AutoRefresh>` → `Metadata` (round-trip; `AutoRefresh` preservado como string,
  sem pipeline de auto-refresh na saída estática).
- **Estilo e atributos** dos itens: nó `<Style>` (fonte/cores/borda/padding/alinhamento/format/`WrapMode`
  →WordWrap, onde `NoWrap` desliga a quebra), `<BackgroundImage>` External (path/expr esticado),
  `Visibility/Hidden`, `Bookmark`, `DocumentMapLabel`, `Action`, `CanGrow`/`CanShrink`. Propriedades de
  `<Style>` cujo valor é **expressão** (formatação condicional: negativo-em-vermelho, zebra, semáforo) viram
  `PropertyExpressions` por-propriedade (`Color`→`Style.ForeColor`, `BackgroundColor`→`Style.BackgroundColor`,
  `Format`, `TextAlign`/`VerticalAlign`, `FontFamily`) — antes eram descartadas em silêncio; renderizam quando
  a expressão resolve `#hex` (cor nomeada em expressão é follow-up de render).
- **Expressões** VB → OmniReport (`RdlExpression`): `Fields!X.Value`→`Fields.X`,
  `Parameters!P.Value`→`Parameters.P`, `Globals!PageNumber`/`OverallPageNumber`→`PageNumber`,
  `Globals!TotalPages`/`OverallTotalPages`→`TotalPages`, `Globals!ReportName`→`ReportName` (resolve ao
  `ReportDefinition.Name` no render), `Globals!ExecutionTime`→`Now`, `User!UserID`→`UserName`. Texto sem `=` é literal. Apenas o membro `.Value` é reescrito —
  `.Count`/`.Label` são preservados (erro visível em vez de dado errado).

## Ainda não importado (follow-ups)

O suporte aos recursos abaixo é parcial. Os avisos ficam em `Metadata["ImportWarnings"]` no modo padrão e impedem a importação no modo estrito.

- **Tablix** híbrido tabela+matrix / span por-célula / múltiplas linhas de detalhe; **Map** e
  **CustomReportItem** (DataBar/Sparkline/Indicator) — avisados.
- **TextRun** com `MarkupType=HTML` (achatado p/ texto, avisado); estilo visual por-run e hotspot de ação
  por-run no render (preservados no modelo, desenho é follow-up). Células de **Tablix** (corner/body) ainda
  achatam para o 1º run (multi-run só nos Textboxes livres por ora).
- **defaults multi-valor** (só o 1º valor); record `Query` 1ª-classe dedicado (a query importada já é
  funcional via as chaves `_sql`/`param:` em `DataSourceDefinition.Parameters`; promover a um record é
  refino futuro). O operador infixo VB `Like` **é convertido** (`a Like "X*"` →
  `Like(a, "X*")`, honrando a precedência `&` > `Like`); classes de caractere `[...]` no padrão não são
  suportadas pela função `Like()` subjacente (só os curingas `* ? #`).
- **`ReportItems!X.Value`** é importado e resolve em bandas renderizadas **depois** da referenciada (ex.:
  rodapé ecoando o corpo); `ReportItems!X.Value` num **cabeçalho de página** referenciando o corpo retorna
  vazio (a header renderiza antes — 2º passe é follow-up).
- ~~Botão "Importar .rdl" no Designer~~ — **FEITO**: menu "Importar RDL…" no TopBar (`<InputFile accept=".rdl">` → `OnLoadRdlFile` → `DesignerState.LoadRdl`).
