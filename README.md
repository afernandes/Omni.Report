# OmniReport

[![CI](https://github.com/afernandes/Omni.Report/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/afernandes/Omni.Report/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-blueviolet)](https://dotnet.microsoft.com/)
[![NuGet](https://img.shields.io/nuget/v/AndersonN.Omni.Report.Core.svg)](https://www.nuget.org/packages/AndersonN.Omni.Report.Core)
[![RDL](https://img.shields.io/badge/RDL%20compat-~85%25-success)](docs/rdl-spec-compliance.md)

**Motor profissional de relatórios bandados para .NET 10**, com **três modalidades de autoria**
(code-first fluent, canvas low-level e designer visual Blazor) e
pipeline de renderização pluggable (SkiaSharp, GDI/Windows, PDF vetorial, XLSX, **Word/.docx**,
HTML/SVG/CSV/JSON/Markdown, ESC/POS térmico, Android Print Framework). Gráficos nativos
(barras/linhas/pizza/área/dispersão/bolha/stock/radar), medidores KPI
(gauge/data-bar/sparkline/indicator), Tablix (tabela **+ matrix/pivô**), Rectangle como container,
mapas vetoriais e códigos de barras/QR; conectores de dados para SQL
(SQLite/PostgreSQL/SQL Server/MySQL), JSON, XML, REST e sistema de arquivos. Importa **.rdl do
SSRS** (~85% de conformidade) e salva [pacotes `.omnireport` e JSON `.omnireport.json`](docs/refatoracao-r5c-r5g.md). REPX e REPJSON continuam disponíveis para conversão.

Equivalente em capacidade a Crystal Reports / SSRS / FastReport, original, MIT, com foco
em cenários brasileiros (PDV, NFC-e, DANFE, ABNT NBR 5891). Veja a
[comparação detalhada](docs/comparison.md) com o RDL oficial e outras engines.

## Qualidade e auditoria

A auditoria técnica de 05/09/2026 e suas correções estão em [auditoria](docs/auditoria-tecnica-2026-09-05.md),
[correções F01–F27](docs/correcoes-f01-f27-2026-09-08.md) e [evolução pós-auditoria](docs/evolucao-pos-auditoria-2026-09-09.md);
o que ainda falta, priorizado, está no [`ROADMAP.md`](ROADMAP.md).

Para testar a distribuição **0.2.0** a partir do código, consulte o [guia de validação local](docs/distribuicao-0.2.0.md) e a [matriz de pacotes por cenário](https://github.com/afernandes/Omni.Report/wiki/Matriz-de-pacotes-NuGet). Confira as versões publicadas em [Releases](https://github.com/afernandes/Omni.Report/releases).

XLSX/CSV preservam valores escalares e identificadores. XLSX não deduz fórmulas pelo texto de totais;
`EmitFormulas` exige opt-in e metadados explícitos. Decimais além da precisão numérica do Excel são
exportados como texto. A inferência de JSON/XML usa `decimal` para valores fracionários.

No Tablix, o builder aceita medidas lado a lado com `.Measure("Revenue", "Fields.Revenue", style: s => s with { Format = "C2" })`
e `.Measure("Documents", "Fields.Document", TablixAggregation.Count)` (enum de `Reporting.Elements`).
A contagem inclui os registros cujo valor é diferente de nulo. REPX e REPJSON preservam a ordem, os títulos e os estilos.
O Designer permite adicionar, editar, reordenar e remover medidas com desfazer e refazer. Em RDL, a hierarquia
de colunas identifica cada medida, inclusive quando duas usam a mesma expressão com formatos diferentes.
O exemplo **20 · Sales matrix** está disponível no Designer de amostras. [Caso de aceite e resultados](docs/plano-evolucao-tablix-viewer-exportacao-designer.md#execução-dos-incrementos-1c-e-1d)

Em tabelas planas, `TemplateRows(2, 2, ...)` cria um cabeçalho de duas linhas e duas linhas de detalhe por registro.
Cada célula pode combinar `RowSpan` e `ColumnSpan` dentro do mesmo bloco. O exemplo **21 · Order schedule**
mostra um pedido dividido entre páginas, com o cabeçalho repetido e o identificador do pedido em cada fragmento.
[Exemplo em C#](samples/Reporting.Samples.CodeFirst/Reports/Sample21_OrderSchedule.cs)

O diagnóstico `ORL025` identifica linhas fora do modelo declarado, células sobrepostas, mesclagens entre blocos
e formas de matriz sem suporte.
`ORL026` identifica expressões com sintaxe ou agregação fora do suporte a soma e contagem por interseção.

### Viewer sob demanda

O Viewer exibe a página inicial assim que recebe o documento e gera as demais imagens durante a navegação. O campo de página aceita saltos diretos. Quando há marcadores ou rótulos de mapa, o seletor **Section** permite ir à página de início de cada seção. O exemplo **22 · Dispatch register**, na rota `/report/dispatch-register` da aplicação Blazor, reúne 100 páginas em dez seções.

- Use `<ReportViewer Report="@rendered" />` para um relatório já renderizado.
- Use `<ReportViewer PreparedReport="@prepared" />` para um documento criado por `ReportPaginator.PrepareAsync`. O Viewer consulta o índice de seções criado durante a preparação e lê as páginas solicitadas do arquivo temporário.
- O componente que prepara o documento também o descarta. Mantenha-o aberto enquanto o Viewer o exibe. Se as duas entradas estiverem preenchidas, `PreparedReport` tem prioridade. O cache mantém até três PNGs por instância. Uma mudança de resolução invalida as imagens e a página atual é gerada novamente.
- A impressão com os drivers ESC/POS e do spooler do Windows lê as páginas conforme o trabalho avança. O PDF e o XLSX do Viewer usam a seleção materializada.

[Exemplo de integração e descarte](samples/Reporting.Samples.BlazorServer/Components/Pages/DispatchRegisterPage.razor.cs)

### Exportação JSON por página

O Designer e a API exportam JSON diretamente de `PreparedReport`. A faixa é inclusiva e começa em 1. Por exemplo, a exportação abaixo produz cinco páginas com os números originais de 3 a 7. O campo `pageCount` do JSON vale 5. O chamador controla a vida útil do fluxo de destino.

```csharp
using var prepared = await paginator.PrepareAsync(request, cancellationToken: cancellationToken);
await new JsonExporter().ExportAsync(prepared, output, new PageRange(3, 7), cancellationToken);
```

Omita a faixa para exportar o documento inteiro. O paginador lê a fonte durante a composição das listagens sequenciais elegíveis. Use `StreamPagesAsync` para receber páginas durante essa leitura. Use `PrepareAsync` para concluir a paginação e ter acesso por índice em disco. A transferência do arquivo pelo Designer usa um vetor de bytes com o resultado codificado.

[Critérios de elegibilidade, compatibilidade e medições](docs/plano-evolucao-tablix-viewer-exportacao-designer.md#4--exportação-por-página-e-leitura-incremental-das-fontes)

## Galeria

[Texto formatado nos exemplos 32 a 34](docs/exemplos-texto-formatado.md) · Recibo, contrato paginado e Tablix com navegação por registro.

### Designer visual (Blazor)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/designer-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/designer-light.png">
  <img alt="Designer visual do OmniReport" src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/designer-light.png">
</picture>

### Saída do engine (renderização real dos samples)

| | |
|:--:|:--:|
| <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-dashboard.png" width="360" alt="Dashboard"/><br/>**Dashboard** — gráficos + Gauge + Sparkline + Indicator + DataBar | <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-map.png" width="360" alt="Mapa vetorial"/><br/>**Mapa vetorial** — Web Mercator + graticule + shapes |
| <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-tablix.png" width="360" alt="Tablix"/><br/>**Tablix** — tabela bandada | <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-nfce.png" width="220" alt="Cupom NFC-e"/><br/>**Cupom NFC-e** — térmico 80 mm (DANFE) |

> Imagens geradas por `dotnet run --project samples/Reporting.Samples.CodeFirst -- ./out` (PNG vetorial→raster via SkiaSharp).

## Sumário

- [Galeria](#galeria)
- [Arquitetura](#arquitetura)
- [Instalação](#instalação)
- [Quickstarts](#quickstarts)
  - [Primeiro relatório code-first em 5 minutos](#primeiro-relatório-code-first-em-5-minutos)
  - [Primeiro relatório no designer em 5 minutos](#primeiro-relatório-no-designer-em-5-minutos)
  - [Canvas low-level (sem bandas)](#canvas-low-level-sem-bandas)
  - [Hospedando em ASP.NET Core / Blazor / MAUI](#hospedando-em-aspnet-core--blazor--maui)
- [Samples](#samples)
- [Status](#status)
- [Documentação](#documentação) — [guia do usuário](docs/user-guide.md) · [guia do dev](docs/developer-guide.md) · [comparação](docs/comparison.md) · [apresentação HTML](docs/presentation.html)
- [Contribuindo](#contribuindo)

## Arquitetura

```mermaid
graph TB
    subgraph CoreLibs["Core libraries (TFM net10.0, sem deps de plataforma)"]
        Core[Reporting.Core<br/>domain model · charts · KPIs · RDL elements]
        Expr[Reporting.Expressions<br/>NCalc + agregados + templates]
        Data[Reporting.DataSources<br/>IEnumerable · DataTable · master-detail]
        Drawing[Reporting.Drawing<br/>geometria · fontes · papel]
        Render[Reporting.Canvas<br/>IRenderingContext · IPathBuilder]
        Document[Reporting.Document<br/>páginas · gravação · reprodução · .repdoc]
        Layout[Reporting.Layout<br/>two-pass paginator · Chart/KPI/Barcode]
        Codef[Reporting.CodeFirst<br/>fluent ReportBuilder]
        Serial[Reporting.Serialization<br/>Omni.Report · pacote e JSON · REPX e REPJSON]
        Bar[Reporting.Barcode<br/>1D + QR encoders]
        Print[Reporting.Printing<br/>IReportPrinter abstrações]
    end

    subgraph Optin["Add-ons opt-in (carregados só quando o host habilita)"]
        Roslyn[Reporting.Expressions.Roslyn<br/>compila bloco Code C# · só fontes confiáveis]
        Maps[Reporting.Maps<br/>shapes GeoJSON embutidos p/ basemap]
    end

    subgraph Providers["Data providers (pluggable)"]
        Ado[AdoNet → SQLite · PostgreSQL · SQL Server · MySQL]
        Semi[JSON · XML · WebService/REST · FileSystem]
    end

    subgraph Renderers["Renderers (pluggable)"]
        Skia[Reporting.Rendering.Skia<br/>SkiaPrimitiveRenderer · cross-plat]
        Gdi[Reporting.Rendering.Gdi<br/>net10.0-windows · System.Drawing.Graphics]
    end

    subgraph Outputs["Output exporters"]
        Pdf[Reporting.Output.Pdf<br/>SkiaPdfExporter · vetorial nativo]
        Xlsx[Reporting.Output.Excel<br/>ClosedXML · valores tipados]
        Texto[Output.Svg · Html · Csv · Json · Markdown]
    end

    subgraph Printers["Printer drivers"]
        WinSp[WindowsSpooler<br/>PrintDocument → GDI]
        EscPos[EscPos<br/>raster 203dpi → TCP/serial]
        Andr[Android<br/>PrintManager · stub condicional]
    end

    subgraph UI["UI components (Razor Class Libraries)"]
        Viewer[Reporting.Viewer.Blazor<br/>page navigator · zoom · export]
        Designer[Reporting.Designer.Blazor<br/>shell · canvas · property grid]
    end

    Host[Reporting.Hosting.AspNetCore<br/>AddReporting fluent DI]

    Drawing --> Core & Render
    Core --> Expr & Data & Layout & Codef & Serial
    Render --> Document --> Layout
    Bar --> Layout
    Expr --> Roslyn
    Core --> Maps
    Roslyn -.->|Code resolver| Layout
    Maps -.->|shapes GeoJSON| Layout
    Data --> Ado & Semi
    Render --> Skia & Gdi
    Skia --> Pdf & Texto
    Document --> Print & Xlsx & Texto & Pdf
    Gdi --> WinSp
    Skia --> EscPos
    Pdf --> Andr
    Print --> WinSp & EscPos & Andr
    Layout --> Viewer & Designer
    Skia --> Viewer & Designer
    Ado & Semi --> Designer
    Pdf & Xlsx & Texto --> Viewer & Designer
    Core & Render & Pdf & Xlsx & Print & Serial --> Host
```

**Princípios**:

- `Reporting.Core` é puro: zero dependência de plataforma, GUI ou framework de UI.
- Bandas + elementos imutáveis (`sealed record`) compõem o `ReportDefinition`.
- A paginação produz `LayoutPrimitive`s posicionados em coordenadas absolutas — qualquer
  renderer (Skia, GDI) consome a mesma sequência.
- Renderers/exporters/printers são plug-and-play via DI.
- Designer e Viewer são Razor Class Libraries: o mesmo binário roda em Blazor Server,
  Blazor Web App e MAUI Blazor Hybrid (Windows + Android).

## Instalação

Pacotes publicados no **NuGet.org** sob o prefixo **`AndersonN.Omni.Report.*`** (e espelhados no
**GitHub Packages**):

```bash
# Conjunto mínimo: autoria code-first + paginação + render PDF (Skia)
dotnet add package AndersonN.Omni.Report.CodeFirst
dotnet add package AndersonN.Omni.Report.Layout
dotnet add package AndersonN.Omni.Report.Rendering.Skia
dotnet add package AndersonN.Omni.Report.Output.Pdf

# Designer e Viewer visuais (Blazor)
dotnet add package AndersonN.Omni.Report.Designer.Blazor
dotnet add package AndersonN.Omni.Report.Viewer.Blazor

# Injeção de dependência para ASP.NET Core / Blazor / MAUI
dotnet add package AndersonN.Omni.Report.Hosting.AspNetCore
```

> O **ID** do pacote leva o prefixo `AndersonN.Omni.Report.`, mas o **namespace** continua
> `Reporting.*` (ex.: `using Reporting.CodeFirst;`) e os assets das RCLs seguem em
> `_content/Reporting.Designer.Blazor` / `_content/Reporting.Viewer.Blazor`.

**Pacotes por necessidade** — todos com o prefixo `AndersonN.Omni.Report.` (só o sufixo varia):

| Categoria | Sufixos (após `AndersonN.Omni.Report.`) |
|---|---|
| Exporters | `Output.{Excel,Html,Svg,Csv,Json,Markdown,Xml,Docx,Image}` — todos sobre o contrato `Output` (`IReportExporter`) |
| Conectores | `DataSources.{Sqlite,PostgreSql,SqlServer,MySql,AdoNet,Json,Xml,WebService,FileSystem}` |
| Impressão | `Printing.{WindowsSpooler,EscPos,Android}` |
| Extras | `Barcode` · `Maps` · `Designer.Blazor.DataConnect` |
| Opt-in (executa C#) | `Expressions.Roslyn` — ⚠ use apenas com fontes de relatório confiáveis |

> **GitHub Packages:** para instalar pelo feed do GitHub em vez do NuGet.org, adicione a fonte
> `https://nuget.pkg.github.com/afernandes/index.json` (requer autenticação com um token do GitHub).

## Quickstarts

> **Requisitos:** SDK do .NET 10. O núcleo, o Skia, os exporters e o ESC/POS são
> cross-platform; o renderer GDI e o `WindowsSpoolerPrinter` exigem `net10.0-windows`
> (Windows) e o `AndroidPrintFrameworkPrinter` exige `net10.0-android`.

### Primeiro relatório code-first em 5 minutos

```csharp
using Reporting.CodeFirst;
using Reporting.Output.Pdf;
using Reporting.Layout;
using Reporting.Rendering.Skia;

var vendas = new[]
{
    new { Cliente = "Ana",  Produto = "Caneta",  Total = 25.00m },
    new { Cliente = "Ana",  Produto = "Caderno", Total = 27.40m },
    new { Cliente = "Beto", Produto = "Lápis",   Total = 10.80m },
};

var report = ReportBuilder.Create("Vendas")
    .Page(p => p.A4().Portrait().Margins(20))
    .DataSource("Vendas", vendas)
    .DetailDataSet("Vendas")
    .ReportHeader(h => h.Height(15)
        .Text("Relatório de Vendas").At(0, 0).Size(170, 12).Center().Bold().Font("Arial", 16))
    .Group("PorCliente", "Fields.Cliente", g => g
        .Header(h => h.Height(8)
            .Text("Cliente: {Fields.Cliente}").At(0, 1).Size(170, 6).Bold())
        .Detail(d => d.Height(6)
            .Text("{Fields.Produto}").At(0, 0).Size(100, 6)
            .Text("{Fields.Total:C}").At(140, 0).Size(30, 6).AlignRight()))
    .ReportFooter(f => f.Height(10)
        .Text("Total: {Sum(Fields.Total):C}").At(0, 2).Size(170, 6).AlignRight().Bold())
    .Build();

var rendered = await report.PaginateAsync();
new SkiaPdfExporter().ExportToFile(rendered, "vendas.pdf");
```

Resultado: PDF vetorial com texto selecionável, formatação pt-BR (R$ 53,40), agrupado por cliente.

### Primeiro relatório no designer em 5 minutos

1. Adicione ao seu app Blazor o pacote `AndersonN.Omni.Report.Designer.Blazor`:
   ```xml
   <PackageReference Include="AndersonN.Omni.Report.Designer.Blazor" />
   ```
2. No `App.razor` (ou `_Host.cshtml`) carregue as folhas de estilo do designer no `<head>`
   — as cinco são necessárias, na ordem abaixo (tokens → base → layout → componentes → overlays):
   ```html
   <link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/tokens.css" />
   <link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/base.css" />
   <link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/layout.css" />
   <link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/components.css" />
   <link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/overlays.css" />
   ```
   E, antes de `</body>`, o módulo JS (drag/resize, marquee, smart-guides, réguas e zoom):
   ```html
   <script src="_content/Reporting.Designer.Blazor/js/designer.js"></script>
   ```
3. Em uma página:
   ```razor
   @page "/designer"
   @rendermode InteractiveServer
   @using Reporting.Designer.Blazor

   <ReportDesigner OnSaved="@HandleSaved" />

   @code {
       private async Task HandleSaved(byte[] content)
       {
           Reporting.Serialization.ReportFormats.Read(content, out var extension);
           await File.WriteAllBytesAsync("user-report" + extension, content);
       }
   }
   ```
4. Navegue, arraste do toolbox, edite no property grid, salve. O padrão dos novos arquivos é `.omnireport`. Para documentos com componentes externos, informe o catálogo na leitura. Consulte o [guia de formatos](docs/refatoracao-r5c-r5g.md).

### Canvas low-level (sem bandas)

O [exemplo Minimal](samples/Reporting.Samples.Minimal/README.md) desenha e imprime sem Core ou Layout. Consulte a [migração do Canvas](docs/refatoracao-r10a-r10b.md) para atualizar projetos e contextos próprios. O [guia dos adaptadores](docs/refatoracao-r10d.md) explica como reabrir um documento e usar o exportador PDF, o spooler do Windows ou ESC/POS.

Para certificados, etiquetas e outros documentos com posição fixa, use `DrawPage` e posicione
o conteúdo em milímetros. `page.Context` dá acesso ao mesmo `IRenderingContext` da página.
O exemplo abaixo combina as duas APIs para desenhar um crachá.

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
    page.Rectangle(box => box.At(20, 20).Size(170, 16).Fill(Color.FromRgb(0xC2, 0x41, 0x0C)));
    page.Text("ACCESS BADGE", text => text.At(20, 24).Size(170, 10)
        .Font("Arial", 20, FontStyle.Bold).Color(Color.White).Center());

    page.Context.DrawLine(new Point(20.Mm(), 42.Mm()), new Point(190.Mm(), 42.Mm()), PenStyle.Default);
});

File.WriteAllBytes("badge.png", context.GetPagePng(0));
```

O [guia do Canvas](docs/low-level-canvas.md) mostra como medir texto, aplicar recortes e escolher o destino de saída.

### Exportação de imagens e orçamento de memória

No canvas direto com papel `Thermal58`/`Thermal80`, os contextos PDF, Skia raster e
GDI independente gravam o desenho e calculam a altura em `EndPage`, considerando
recortes e margem inferior. `ContinuousPageOptions` permite limitar a altura
(padrão 10.000 mm), o raster por página (16 milhões de pixels) e as chamadas de
desenho/abertura de recorte (100 mil). Use `new SkiaRenderingContext(limits, dpi: 203)`,
`new GdiRenderingContext(dpi: 203, continuousOptions: limits)` ou a sobrecarga de
`SkiaPdfRenderingContext` com `continuousOptions`. Esses limites não abrangem toda
a memória do host, imagens decodificadas ou concorrência. Veja os contratos e a
validação da [correção F13](docs/correcao-f13-2026-09-07.md).

`PngImageExporter.Export` produz um PNG vertical com todas as páginas. O limite padrão é
**16 milhões de pixels no raster completo** (aproximadamente 61 MiB de pixels RGBA,
além dos recursos do encoder e das primitivas). Imagens maiores são rejeitadas antes
da alocação e da escrita. Para relatórios extensos, grave uma página por vez:

```csharp
using System.IO.Compression;
using Reporting.Output.Image;

using var arquivo = File.Create("relatorio.zip");
using var zip = new ZipArchive(arquivo, ZipArchiveMode.Create);
new PngImageExporter().ExportPages(renderedReport,
    pagina => zip.CreateEntry($"pagina-{pagina:D4}.png").Open(), cancellationToken);
```

`ExportPages` assume a propriedade de cada stream retornado pela fábrica e o descarta
antes de abrir o próximo, inclusive em falhas. Arquivos parciais ficam sob responsabilidade
do consumidor. `RenderPages` continua disponível, mas retém todos os PNGs codificados em memória.
Para permitir um PNG vertical maior, use o construtor com
`new ImageRasterizationOptions { MaxRasterPixels = 32_000_000 }`; avalie o orçamento do host
antes de aumentá-lo. `TiffImageExporter` usa o mesmo limite **por página**, grava diretamente
em streams inclusive sem seek e rejeita arquivos que excedam os offsets de 32 bits do TIFF.
Os métodos `Export` e `ExportAsync` deixam o destino aberto. `ExportAsync` executa o encoder
sincronamente; observa cancelamento entre primitivas e, no TIFF, entre linhas de pixels.
O host deve limitar a concorrência e o armazenamento dos destinos: o limite de raster
não é um teto da memória total do processo.

Nos grupos aninhados, cada nível acumula suas próprias linhas. O escopo `'Group'` em um
cabeçalho/rodapé corresponde àquela banda; no detalhe, ao grupo mais interno. Um nome
explícito, como `Sum(Fields.Total, 'PorCliente')`, consulta o grupo aberto correspondente,
inclusive em `RunningValue`, `CountRows`, `RowNumber` e `Previous`. Nomes desconhecidos
são rejeitados pelo contexto padrão. `Report`, `Group`, `Page` e `Running` permanecem
reservados aos escopos predefinidos. Os acumuladores de grupo são incrementais: um
cabeçalho inicial vê as linhas já processadas, e o rodapé vê todas as linhas da instância.

### Hospedando em ASP.NET Core / Blazor / MAUI

```csharp
using Reporting.Hosting;
using Reporting.Output.Pdf;
using Reporting.Printing.WindowsSpooler;

var sales = await LoadSalesAsync();
builder.Services.AddReporting(opts => opts
    .UsePdfOutput(new PdfExportOptions { Author = "Acme" })
    .UseExcelOutput()
    .UsePrinter<WindowsSpoolerPrinter>()
    .AddDataSource("Sales", sales));
```

Instale o pacote de cada formato que o host oferecer. Os atalhos registram o exportador e suas opções tipadas. [Migração e exemplos de registro](docs/migracao-hosting-p1.md)

O Viewer e o Designer oferecem interface em inglês e pt-BR com Omni Localization. [Configuração de idiomas](docs/localizacao.md)

O ReportViewer exibe a página em SVG com texto selecionável por padrão. O aplicativo pode escolher PNG por instância ou na configuração de serviços. [Modos de exibição do Viewer](docs/viewer-svg.md)

A partir daí, qualquer componente Razor (`<ReportViewer />`, `<ReportDesigner />`) ou serviço
custom recebe via DI: `IRenderingContext`, `IReportPaginator`, `SkiaPdfExporter`,
`ExcelExporter`, `IReportPrinter`, `DataSourceRegistry`, `RepxSerializer`.

## Samples

| Sample | Plataforma | O que demonstra |
|---|---|---|
| [`samples/Reporting.Samples.Minimal`](samples/Reporting.Samples.Minimal/README.md) | Console | Nota de expedição com o Canvas fluente e folha de contagem com chamadas diretas de desenho no estilo GDI. Ambas exportam para PDF e imprimem pela fila do Windows. |
| [`samples/Reporting.Samples.CanvasViewer`](samples/Reporting.Samples.CanvasViewer/README.md) | Blazor Web App | Gera e salva duas notas de expedição ou reabre um `.repdoc` para visualizar, imprimir e exportar em PDF sem executar novamente o desenho. |
| `samples/Reporting.Samples.CodeFirst` | Console | Vendas, produtos, caixa, NFC-e, conectores JSON/XML/REST/FileSystem/SQLite, Dashboard, Tablix e mapa. Gera PDF, PNG, XLSX, HTML, SVG, CSV, JSON, Markdown, REPX, REPJSON e ESC/POS conforme o exemplo. O [exemplo 28](docs/exemplo-28-scripts-de-pedidos.md) combina Lua e C# no Designer e no Code First. |
| `samples/Reporting.Samples.DatabaseReport` | Console | Relatório a partir de banco SQLite via AdoNet/SqliteDataSource |
| `samples/Reporting.Samples.RdlImport` | Console | **Lê um `.rdl` do SSRS** com `RdlImporter`, mostra a estrutura importada + avisos, pagina com dados in-memory e exporta PDF/HTML |
| `samples/Reporting.Samples.WindowsPrinting` | Windows console | Lista impressoras + imprime sample 1 em "Microsoft Print to PDF" via WindowsSpoolerPrinter |
| `samples/Reporting.Samples.BlazorServer` | Blazor Web App | Galeria com `<ReportViewer />` + rota `/designer` com `<ReportDesigner />` e faixa **Sandbox** que carrega os samples (Dashboard/Tablix/Mapa renderizam **com dados** no preview) |
| `samples/Reporting.Samples.MauiHybrid` | MAUI (Windows + Android cond.) | Mesmos componentes Razor em desktop nativo e Android nativo |

```powershell
# rodar os samples principais (gera PDFs, XLSX, .omnireport, .omnireport.json, .repx, .repjson):
dotnet run --project samples/Reporting.Samples.CodeFirst -c Release -- ./out
# ler/importar um .rdl do SSRS e exportar PDF/HTML:
dotnet run --project samples/Reporting.Samples.RdlImport -c Release
# iniciar Blazor Server (designer + viewer):
dotnet run --project samples/Reporting.Samples.BlazorServer
# Windows + designer/viewer in-process via MAUI WebView:
dotnet run --project samples/Reporting.Samples.MauiHybrid -f net10.0-windows10.0.19041.0
```

## Status

A v0.1.0 entregou as 11 etapas do roteiro original (17 bibliotecas, 375 testes). Desde então o
projeto **mais que dobrou**: hoje são **39 bibliotecas** em `src/` e **mais de 1.900 testes** em 25 projetos de
teste (o estado real de cada commit está no badge de CI acima). Conformidade com a especificação RDL da Microsoft
em **~85%** (importador `.rdl` em ~80%) — veja [`docs/rdl-spec-compliance.md`](docs/rdl-spec-compliance.md).

**Adicionado após a v0.1.0:**

| Área | Módulos / recursos | Status |
|---|---|---|
| Conectores de dados | AdoNet · SQLite · PostgreSQL · SQL Server · MySQL · JSON · XML · WebService/REST · FileSystem | ✅ |
| Exporters | SVG · HTML · CSV · JSON · Markdown · **Word/.docx** (tabela + imagens + charts rasterizados) · PNG/Image | ✅ |
| Código de barras | `Reporting.Barcode` — 1D (Code128/39/Codabar/ITF/EAN/UPC/ISBN/ISSN) + QR Code 2D | ✅ |
| Master-detail | sub-bandas + relações pai→filho (paginador e designer) | ✅ |
| Designer | DataConnect (conexão/schema/query/preview/relações), impressão (browser + nativo), formatação condicional, **import `.rdl`**, editores visuais dos elementos avançados, **edição aninhada de Rectangle**, réguas dual-axis com guias arrastáveis/snap | ✅ |
| Gráficos | `ChartElement` barras/linhas/pizza **+ área/dispersão/bolha/stock/radar** renderizando + fluente `.Chart()` | ✅ |
| KPIs | Gauge · DataBar · Sparkline · Indicator **renderizando** + API fluente | ✅ |
| Tablix | tabela bandada **+ matrix/pivô** (grupos de linha/coluna aninhados, subtotais, ColSpan) renderizando + fluente `.Tablix()` | ✅ |
| Rectangle container | hierarquia de filhos + clip + cantos arredondados, nos 3 modos (designer com edição aninhada) | ✅ |
| Paginação | duas passadas, multi-coluna (snake), `PrintOnFirstPage`/`PrintOnLastPage`, `CanGrow`/`CanShrink` (encolhe a banda), **split de banda por elemento** | ✅ |
| Map | **mapa vetorial**: Web Mercator + graticule + shapes GeoJSON (offline) + **basemap por tiles** (OpenStreetMap) + marcadores · `Reporting.Maps` · fluente `.Map()` | ✅ |
| Import RDL | DataSets, Tablix (flat→bandas + matrix), Chart/Gauge/Subreport, CustomReportItem→DataBar/Sparkline/Indicator, estilo, cores nomeadas, cultura, formatação condicional | ✅ ~80% |
| Code (C#/Roslyn) | avaliação `Code.X(...)` via pacote **opt-in** `Reporting.Expressions.Roslyn` (executa C# — só fontes confiáveis) | ✅ |

Veja [CHANGELOG.md](CHANGELOG.md) para o histórico, [docs/](docs/) para guias por área e a
matriz completa de conformidade RDL em [`docs/rdl-spec-compliance.md`](docs/rdl-spec-compliance.md).

### Roadmap

A saída é sempre um **relatório estático** (sem interatividade/drill-down em runtime). O que falta — defeitos,
arquitetura, Designer, organização e features, em ordem de prioridade e com o estado de cada item — está em
[`ROADMAP.md`](ROADMAP.md).

## Documentação

**Comece por aqui:**

- 📘 [`docs/user-guide.md`](docs/user-guide.md) — **guia do usuário**: todos os recursos e como criar relatórios nos 3 modos
- 🛠️ [`docs/developer-guide.md`](docs/developer-guide.md) — **guia do desenvolvedor**: arquitetura, pontos de extensão, como adicionar componentes
- 📊 [`docs/comparison.md`](docs/comparison.md) — **comparação** com o RDL oficial da Microsoft e outras engines (.NET e Java)
- 🎞️ [`docs/presentation.html`](docs/presentation.html) — apresentação visual (HTML/CSS/JS) — abra no navegador
- 📐 [`docs/rdl-spec-compliance.md`](docs/rdl-spec-compliance.md) — matriz de conformidade RDL por área × dimensão + follow-ups

**Guias por área:**

- [`docs/rdl-coverage.md`](docs/rdl-coverage.md) — matriz de cobertura: o que renderiza × o que só faz round-trip
- [`docs/expressions.md`](docs/expressions.md) — NCalc estendido, templates `{expr:fmt}`, agregados, scopes
- [`docs/data-sources.md`](docs/data-sources.md) — IEnumerable&lt;T&gt;, DataTable, scaffold para SQL/JSON
- [`docs/low-level-canvas.md`](docs/low-level-canvas.md) — desenho direto via `IRenderingContext` (sem bandas) e retarget de backend
- [`docs/designer.md`](docs/designer.md) — designer Blazor: shell, canvas, property grid, undo/redo
- [`docs/printing.md`](docs/printing.md) — Windows spooler, ESC/POS térmico, Android Print Framework
- [`docs/master-detail.md`](docs/master-detail.md) — relatórios master-detail e sub-bandas
- [`docs/printing-from-designer.md`](docs/printing-from-designer.md) — impressão no designer (browser + nativo)

## Contribuindo

Conventional Commits, branch model `main` + feature branches. Veja [CONTRIBUTING.md](CONTRIBUTING.md).

Build e testes localmente (a solução usa o formato `.slnx`):

```powershell
dotnet build OmniReport.slnx -c Release
dotnet test  OmniReport.slnx
```

Projetos de produção compilam com `TreatWarningsAsErrors` — mantenha o build sem warnings.

## License

MIT — see [LICENSE](LICENSE).
