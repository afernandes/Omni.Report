# Referência técnica rápida

Contratos, limites e recomendações para quem integra o OmniReport. A visão geral do produto está no [README](../README.md).

## Arquitetura completa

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

## Valores exportados

XLSX/CSV preservam valores escalares e identificadores. XLSX não deduz fórmulas pelo texto de totais;
`EmitFormulas` exige opt-in e metadados explícitos. Decimais além da precisão numérica do Excel são
exportados como texto. A inferência de JSON/XML usa `decimal` para valores fracionários.

## Tablix: medidas, cabeçalhos e mesclagens

No Tablix, o builder aceita medidas lado a lado com `.Measure("Revenue", "Fields.Revenue", style: s => s with { Format = "C2" })`
e `.Measure("Documents", "Fields.Document", TablixAggregation.Count)` (enum de `Reporting.Elements`).
A contagem inclui os registros cujo valor é diferente de nulo. REPX e REPJSON preservam a ordem, os títulos e os estilos.
O Designer permite adicionar, editar, reordenar e remover medidas com desfazer e refazer. Em RDL, a hierarquia
de colunas identifica cada medida, inclusive quando duas usam a mesma expressão com formatos diferentes.
O exemplo **20 · Sales matrix** está disponível no Designer de amostras. [Caso de aceite e resultados](plano-evolucao-tablix-viewer-exportacao-designer.md#execução-dos-incrementos-1c-e-1d)

Em tabelas planas, `TemplateRows(2, 2, ...)` cria um cabeçalho de duas linhas e duas linhas de detalhe por registro.
Cada célula pode combinar `RowSpan` e `ColumnSpan` dentro do mesmo bloco. O exemplo **21 · Order schedule**
mostra um pedido dividido entre páginas, com o cabeçalho repetido e o identificador do pedido em cada fragmento.
[Exemplo em C#](../samples/Reporting.Samples.CodeFirst/Reports/Sample21_OrderSchedule.cs)

O diagnóstico `ORL025` identifica linhas fora do modelo declarado, células sobrepostas, mesclagens entre blocos
e formas de matriz sem suporte.
`ORL026` identifica expressões com sintaxe ou agregação fora do suporte a soma e contagem por interseção.

## Viewer sob demanda

O Viewer exibe a página inicial assim que recebe o documento e gera as demais imagens durante a navegação. O campo de página aceita saltos diretos. Quando há marcadores ou rótulos de mapa, o seletor **Section** permite ir à página de início de cada seção. O exemplo **22 · Dispatch register**, na rota `/report/dispatch-register` da aplicação Blazor, reúne 100 páginas em dez seções.

- Use `<ReportViewer Report="@rendered" />` para um relatório já renderizado.
- Use `<ReportViewer PreparedReport="@prepared" />` para um documento criado por `ReportPaginator.PrepareAsync`. O Viewer consulta o índice de seções criado durante a preparação e lê as páginas solicitadas do arquivo temporário.
- O componente que prepara o documento também o descarta. Mantenha-o aberto enquanto o Viewer o exibe. Se as duas entradas estiverem preenchidas, `PreparedReport` tem prioridade. O cache mantém até três PNGs por instância. Uma mudança de resolução invalida as imagens e a página atual é gerada novamente.
- A impressão com os drivers ESC/POS e do spooler do Windows lê as páginas conforme o trabalho avança. O PDF e o XLSX do Viewer usam a seleção materializada.

[Exemplo de integração e descarte](../samples/Reporting.Samples.BlazorServer/Components/Pages/DispatchRegisterPage.razor.cs)

## Exportação JSON por página

O Designer e a API exportam JSON diretamente de `PreparedReport`. A faixa é inclusiva e começa em 1. Por exemplo, a exportação abaixo produz cinco páginas com os números originais de 3 a 7. O campo `pageCount` do JSON vale 5. O chamador controla a vida útil do fluxo de destino.

```csharp
using var prepared = await paginator.PrepareAsync(request, cancellationToken: cancellationToken);
await new JsonExporter().ExportAsync(prepared, output, new PageRange(3, 7), cancellationToken);
```

Omita a faixa para exportar o documento inteiro. O paginador lê a fonte durante a composição das listagens sequenciais elegíveis. Use `StreamPagesAsync` para receber páginas durante essa leitura. Use `PrepareAsync` para concluir a paginação e ter acesso por índice em disco. A transferência do arquivo pelo Designer usa um vetor de bytes com o resultado codificado.

[Critérios de elegibilidade, compatibilidade e medições](plano-evolucao-tablix-viewer-exportacao-designer.md#4--exportação-por-página-e-leitura-incremental-das-fontes)

## Exportação de imagens e orçamento de memória

No canvas direto com papel `Thermal58`/`Thermal80`, os contextos PDF, Skia raster e
GDI independente gravam o desenho e calculam a altura em `EndPage`, considerando
recortes e margem inferior. `ContinuousPageOptions` permite limitar a altura
(padrão 10.000 mm), o raster por página (16 milhões de pixels) e as chamadas de
desenho/abertura de recorte (100 mil). Use `new SkiaRenderingContext(limits, dpi: 203)`,
`new GdiRenderingContext(dpi: 203, continuousOptions: limits)` ou a sobrecarga de
`SkiaPdfRenderingContext` com `continuousOptions`. Esses limites não abrangem toda
a memória do host, imagens decodificadas ou concorrência. Veja os contratos e a
validação da [correção F13](correcao-f13-2026-09-07.md).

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

## Escopos em grupos aninhados

Nos grupos aninhados, cada nível acumula suas próprias linhas. O escopo `'Group'` em um
cabeçalho/rodapé corresponde àquela banda; no detalhe, ao grupo mais interno. Um nome
explícito, como `Sum(Fields.Total, 'PorCliente')`, consulta o grupo aberto correspondente,
inclusive em `RunningValue`, `CountRows`, `RowNumber` e `Previous`. Nomes desconhecidos
são rejeitados pelo contexto padrão. `Report`, `Group`, `Page` e `Running` permanecem
reservados aos escopos predefinidos. Os acumuladores de grupo são incrementais: um
cabeçalho inicial vê as linhas já processadas, e o rodapé vê todas as linhas da instância.
