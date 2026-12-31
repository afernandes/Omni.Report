<div align="center">

# OmniReport

**A plataforma de relatórios para .NET que você pode incorporar, estender e distribuir sem pagar licença.**

Designer visual em Blazor, API fluente em C# e Canvas de baixo nível.<br/>
Três formas de criar, um único documento para visualizar, exportar, imprimir e arquivar.

[![CI](https://github.com/afernandes/Omni.Report/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/afernandes/Omni.Report/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/AndersonN.Omni.Report.Core.svg)](https://www.nuget.org/packages/AndersonN.Omni.Report.Core)
[![Downloads](https://img.shields.io/nuget/dt/AndersonN.Omni.Report.Core.svg)](https://www.nuget.org/packages/AndersonN.Omni.Report.Core)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

[Começar em 5 minutos](#comece-em-5-minutos) ·
[Três formas de criar](#três-formas-de-criar-o-mesmo-resultado) ·
[Extensibilidade](#um-designer-que-vira-o-seu-designer) ·
[Comparação](#como-o-omnireport-se-compara) ·
[Documentação](#documentação)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/designer-dark.png">
  <img alt="Designer do OmniReport com um dashboard de vendas aberto, a caixa de ferramentas à esquerda e as propriedades do gráfico à direita" src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/designer-light.png">
</picture>

</div>

## Por que OmniReport

- **MIT de ponta a ponta.** O motor, o Designer, o Viewer e os exportadores têm a mesma licença. Use em produto comercial, sem custo por desenvolvedor, servidor ou cliente.
- **O Designer vai dentro da sua aplicação.** É um componente Blazor. Seus usuários criam e ajustam relatórios sem instalar nada e sem sair do seu sistema.
- **Você escolhe como criar.** Arraste e solte, escreva em C# ou desenhe cada milímetro. A saída passa pelo mesmo pipeline nos três casos.
- **Feito para ser estendido.** Crie componentes, editores de propriedade, painéis, comandos, assistentes, fontes de dados, exportadores e drivers de impressão.
- **Do A4 à bobina térmica.** PDF vetorial, Excel, Word e web, além de impressão no Windows, ESC/POS e Android.
- **Um caminho para sair do SSRS.** Com a [extensão opcional RDL](docs/rdl-import.md), importe arquivos `.rdl`, edite no Designer e exporte de volta. O que não tiver equivalente é informado em avisos.

## Três formas de criar, o mesmo resultado

| | **Designer visual** | **Code First fluente** | **Canvas de baixo nível** |
|---|---|---|---|
| **Como funciona** | Arrastar, soltar e configurar no navegador | API fluente em C#, com bandas, grupos e totais | Desenho direto, com coordenadas em milímetros |
| **Ideal para** | Usuários finais, analistas e layouts que mudam com frequência | Relatórios versionados no Git, testados e gerados pela aplicação | Certificados, etiquetas, crachás e formulários de posição fixa |
| **Quem controla a paginação** | O motor | O motor | Você |

Um relatório feito em Code First abre no Designer, e o que o usuário salva no Designer volta para o código como a mesma definição. O Canvas grava o desenho pronto.

### Escolha pelo jeito de trabalhar, não pelo que a saída permite

Os três modos produzem o mesmo tipo de documento, o `RenderedReport`. Por isso, tudo o que vem depois está disponível para todos:

| O que você pode fazer | Designer | Code First | Canvas |
|---|:--:|:--:|:--:|
| Exibir no `ReportViewer`, com busca, miniaturas e zoom | ✅ | ✅ | ✅ |
| Exportar para PDF vetorial com texto selecionável | ✅ | ✅ | ✅ |
| Exportar para XLSX, DOCX, HTML, SVG, PNG, TIFF, CSV, JSON, XML e Markdown | ✅ | ✅ | ✅ |
| Imprimir pelo navegador, pelo Windows, em ESC/POS ou no Android | ✅ | ✅ | ✅ |
| Salvar o relatório preparado em `.repdoc` e reabri-lo depois | ✅ | ✅ | ✅ |

```csharp
// "documento" pode ter vindo do Designer, do Code First ou do Canvas.
new SkiaPdfExporter().ExportToFile(documento, "documento.pdf");
new ExcelExporter().ExportToFile(documento, "documento.xlsx");
RenderedReportFile.Save(documento, "documento.repdoc");

// Meses depois: mesmas páginas, sem consultar o banco nem executar o relatório.
using var reaberto = RenderedReportFile.OpenPackage("documento.repdoc");
```

> **O que é um relatório preparado?** São as páginas prontas, com os dados daquele momento. Serve para segunda via, auditoria e reimpressão fiel. Para editar o layout, guarde também a definição `.omnireport`, criada pelo Designer ou pelo Code First.

Cada formato preserva o que consegue representar. CSV, Markdown e Excel, por exemplo, tratam o conteúdo como tabela. Veja a [matriz de fidelidade](docs/rdl-coverage.md#matriz-de-fidelidade--o-que-cada-exporter-preserva).

## Veja o que ele gera

| | | |
|:--:|:--:|:--:|
| <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-dashboard.png" width="260" alt="Dashboard de vendas com gráficos de barras, pizza e linhas, medidor e barras de dados"/><br/>**Dashboard**<br/>Gráficos e indicadores | <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-tablix.png" width="260" alt="Matriz de vendas por cliente e produto com total geral"/><br/>**Matriz**<br/>Cliente × produto, com totais | <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-map.png" width="260" alt="Mapa do Brasil com filiais marcadas e tabela de faturamento"/><br/>**Mapa vetorial**<br/>Filiais e faturamento |
| <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-labels.png" width="260" alt="Etiquetas com Code 128 e QR Code em quatro orientações"/><br/>**Etiquetas**<br/>Code 128 e QR Code girados | <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-canvas.png" width="260" alt="Certificado com moldura dourada e duas assinaturas"/><br/>**Certificado**<br/>Desenhado com o Canvas | <img src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/sample-nfce.png" width="220" alt="Cupom de venda em bobina de 80 milímetros"/><br/>**Cupom**<br/>Bobina térmica de 80 mm |

Todas as imagens são saídas reais dos [exemplos do repositório](#exemplos-prontos).

### ReportViewer

Busca com destaque em todo o documento, miniaturas, mapa de seções, zoom, seleção de texto, impressão e exportação, com interface em português e inglês.

<img alt="ReportViewer com a busca por Cliente 02, dois resultados listados e o trecho destacado na página" src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/viewer.png">

## Comece em 5 minutos

> **Versões.** O NuGet.org publica hoje a **0.1.1**. Este README descreve a `main`, que será a **0.2.0**. Componentes externos, Canvas fluente, `.repdoc` e temas dependem dela. Para usá-los agora, compile a partir do código com o [guia de distribuição local](docs/distribuicao-0.2.0.md).

### Experimente o Designer agora

Com o [SDK do .NET 10](https://dotnet.microsoft.com/download) instalado:

```bash
git clone https://github.com/afernandes/Omni.Report.git
cd Omni.Report
dotnet run --project samples/Reporting.Samples.BlazorServer --launch-profile http
```

Abra `http://localhost:5217/designer`, escolha um exemplo na barra superior e pressione <kbd>F5</kbd> para ver a prévia.

### Code First

```bash
dotnet add package AndersonN.Omni.Report.CodeFirst
dotnet add package AndersonN.Omni.Report.Layout
dotnet add package AndersonN.Omni.Report.Rendering.Skia
dotnet add package AndersonN.Omni.Report.Output.Pdf
```

```csharp
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;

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

RenderedReport documento = await report.PaginateAsync();
new SkiaPdfExporter().ExportToFile(documento, "vendas.pdf");
```

### Canvas

```csharp
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;
using Reporting.Styling;

using var medidor = new SkiaRenderingContext();
using var gravador = new RecordingRenderingContext(medidor);

gravador.DrawPage(PageSetup.A4Portrait, page =>
{
    page.Rectangle(box => box.At(20, 20).Size(170, 16).Fill(Color.FromRgb(0xC2, 0x41, 0x0C)));
    page.Text("CRACHÁ DE ACESSO", text => text.At(20, 24).Size(170, 10)
        .Font("Arial", 20, FontStyle.Bold).Color(Color.White).Center());

    // As chamadas diretas de desenho convivem com a API fluente.
    page.Context.DrawLine(new Point(20.Mm(), 42.Mm()), new Point(190.Mm(), 42.Mm()), PenStyle.Default);
});

RenderedReport documento = gravador.ToRenderedReport("cracha");
```

Para gerar somente PDF, desenhe direto em um `SkiaPdfRenderingContext`. O [guia do Canvas](docs/low-level-canvas.md) cobre medição de texto, recortes e destinos.

### Designer na sua aplicação Blazor

```bash
dotnet add package AndersonN.Omni.Report.Designer.Blazor
```

Inclua os estilos no `<head>`, nesta ordem, e o script antes de `</body>`:

```html
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/tokens.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/base.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/layout.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/components.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/overlays.css" />

<script src="_content/Reporting.Designer.Blazor/js/designer.js"></script>
```

```razor
@page "/designer"
@rendermode InteractiveServer
@using Reporting.Designer.Blazor

<ReportDesigner OnSaved="SalvarAsync" />

@code {
    private async Task SalvarAsync(byte[] conteudo)
    {
        // Identifica o formato em que o usuário salvou (.omnireport por padrão).
        Reporting.Serialization.ReportFormats.Read(conteudo, out var extensao);
        await File.WriteAllBytesAsync("relatorio" + extensao, conteudo);
    }
}
```

O [guia do Designer](docs/designer.md) mostra a configuração completa, com fontes de dados, impressão e idiomas.

### Hospedando em ASP.NET Core / Blazor / MAUI

```csharp
using Reporting.Hosting;
using Reporting.Output.Pdf;
using Reporting.Printing.WindowsSpooler;

builder.Services.AddReporting(opts => opts
    .UsePdfOutput(new PdfExportOptions { Author = "Acme" })
    .UseExcelOutput()
    .UsePrinter<WindowsSpoolerPrinter>()
    .AddDataSource("Sales", sales));
```

Cada formato é registrado pelo próprio pacote, e você distribui apenas os que usa. [Guia de registro](docs/migracao-hosting-p1.md)

## Um Designer que vira o seu Designer

O Designer foi projetado para receber o vocabulário do seu negócio. Um componente é uma classe C#:

```csharp
[ReportComponent("acme.selo-garantia", "Selo de garantia", "calendar")]
[TextStyled]
public sealed record SeloGarantiaElement : ReportComponentElement
{
    [PropertyGrid(Category = "Garantia", Label = "Válido até", Order = 1)]
    public DateOnly? ValidoAte { get; init; }

    public override ReportElement CreateVisual(CultureInfo culture) =>
        new LabelElement { Text = $"Garantia até {ValidoAte?.ToString("d", culture) ?? "—"}" };
}
```

Registre-o com `ReportComponentCatalog.Empty.With<SeloGarantiaElement>()`. Ele aparece na caixa de ferramentas, ganha painel de propriedades e aceita expressões pelo botão **fx**. Também é salvo com o relatório e sai em todos os formatos, sem alterar o código do OmniReport.

<img alt="Componente Selo de vencimento na caixa de ferramentas do Designer, com um editor próprio aberto" src="https://raw.githubusercontent.com/afernandes/Omni.Report/main/assets/designer-extension.png">

*Selo de vencimento criado em uma [biblioteca externa](samples/Reporting.Samples.ExpiryBadge), com [editor visual próprio](samples/Reporting.Samples.PropertyEditors).*

| Você quer… | Use |
|---|---|
| Criar um componente de relatório | `ReportComponentElement` e `[ReportComponent]` |
| Definir categoria, rótulo e ordem das propriedades | `[PropertyGrid]` |
| Trocar o editor de um tipo ou de uma propriedade | `AddOmniReportPropertyEditors` |
| Abrir uma janela de edição própria para o componente | `AddOmniReportComponentEditors` |
| Adicionar comandos e botões à barra | `IDesignerAction` e `IDesignerToolbarProvider` |
| Adicionar painéis ao Designer | `IDesignerPanel` |
| Oferecer modelos e assistentes da empresa | `IReportTemplateProvider` e `IReportWizard` |
| Oferecer as fontes e cores da marca | `IReportResourceProvider` e `ReportThemeCatalog` |
| Criar funções para as expressões | `ExpressionFunctionRegistry` |
| Conectar outra origem de dados | `IReportDataSource` |
| Criar um formato de saída | `IReportExporter` |
| Suportar outra impressora | `IReportPrinter` |
| Desenhar em outro destino gráfico | `IRenderingContext` |
| Traduzir ou renomear textos da interface | `AddOmniTranslations<ReportResource>` |

Comece por um modelo pronto, com os [templates `dotnet new`](docs/template-biblioteca-componentes.md):

```bash
dotnet new omni-report-componentlib -n Acme.Reports --component-name SeloGarantia --component-id acme.selo-garantia
```

## O que vem incluído

| Área | Recursos |
|---|---|
| **Layout** | Bandas, grupos aninhados, mestre-detalhe, sub-relatórios, múltiplas colunas, etiquetas, marca-d'água, rotação e contêineres |
| **Tabelas e matrizes** | Cabeçalhos repetidos, mesclagem de células, subtotais, várias medidas e paginação por linha e por coluna |
| **Gráficos e indicadores** | Barras, linhas, pizza, área, dispersão, bolha, ações e radar. Medidores, barras de dados, mini-gráficos e indicadores |
| **Códigos e mapas** | Code 128, Code 39, Codabar, ITF, EAN, UPC, ISBN, ISSN e QR Code. Mapas vetoriais com GeoJSON |
| **Aparência** | Texto formatado, estilos com herança, temas por empresa e formatação condicional |
| **Dados** | Objetos .NET, `DataTable`, SQL Server, PostgreSQL, MySQL, SQLite, JSON, CSV, XML, NF-e, REST e sistema de arquivos |
| **Expressões** | Agregados, escopos, totais acumulados, funções no estilo SSRS, Lua e C# opcional |
| **Designer** | Desfazer e refazer, réguas e guias, abas, paleta de comandos, diagnósticos, assistentes, tema claro e escuro, português e inglês |
| **Plataformas** | Núcleo e exportadores multiplataforma. Exemplos em Blazor Server e em MAUI para Windows e Android |

> A execução de C# escrito dentro do relatório é opcional e deve ser habilitada **somente para fontes confiáveis**. [Decisão de segurança](docs/adr/0001-confianca-na-execucao-de-csharp.md)

### Preparado para volume

Em um [ensaio com 100 mil pedidos e 2.273 páginas](docs/benchmarks.md#pdf-incremental-por-página), a exportação do PDF página a página usou no pico **17,75 MiB** de memória gerenciada, contra 216,81 MiB ao carregar o documento inteiro. O preço foi o tempo, que passou de 10,4 para 15,9 segundos. O método e os números completos estão nos [benchmarks](docs/benchmarks.md).

## Como o OmniReport se compara

| | **OmniReport** | **FastReport Open Source** | **QuestPDF** | **DevExpress Reporting** | **Telerik Reporting** | **SSRS** |
|---|---|---|---|---|---|---|
| **Licença** | **MIT** | MIT no motor | Gratuita sob condições, como receita anual abaixo de US$ 1 milhão. Paga nos demais casos | Comercial, por desenvolvedor | Comercial | SQL Server |
| **Designer visual** | **Sim, MIT** | Aplicativo gratuito para Windows, fora da licença MIT | Não. O Companion é um visualizador | Sim | Sim | Sim |
| **Designer dentro do seu app Blazor** | **Sim** | Não incluído | Não | Sim | Sim | Não |
| **Criação em C#** | **API fluente e Canvas** | Modelo de objetos | API fluente | Modelo de objetos | Modelo de objetos | Não é o fluxo principal |
| **PDF** | **Vetorial, incluído** | Plugin separado | Sim | Sim | Sim | Sim |
| **Excel e Word** | **Incluídos** | Não na edição aberta | Não | Sim | Sim | Sim |
| **Importa `.rdl`** | **Sim, com avisos de perda** | Só na edição comercial | Não | Sim, por conversor | Não localizado na documentação | Formato nativo |
| **Maturidade** | Pré-1.0, em evolução rápida | Consolidado | Consolidado | Consolidado, com suporte comercial | Consolidado, com suporte comercial | Sem novas versões. A 2022 tem suporte até 2033 |

<sub>Levantamento de dezembro de 2026 em fontes públicas: [FastReport](https://fastreports.github.io/FastReport.Documentation/COMPARISON.html), [QuestPDF](https://www.questpdf.com/license/community.html), [DevExpress](https://docs.devexpress.com/XtraReports/1468/get-started-with-devexpress-reporting/convert-third-party-reports-to-devexpress-reports), [Telerik](https://www.telerik.com/products/reporting/documentation/embedding-reports/blazor-reporting) e [Microsoft](https://learn.microsoft.com/en-us/sql/reporting-services/reporting-services-consolidation-faq). Produtos e licenças mudam, então confirme antes de decidir. As marcas pertencem aos seus titulares. Encontrou um erro? Abra uma issue.</sub>

**Escolha o OmniReport** se você quer um designer incorporado ao seu produto, liberdade para estender e nenhum custo de licença.

**Considere outra opção** se precisa de contrato de suporte com SLA, de fidelidade total ao RDL ou de um servidor de relatórios com agendamento.

[Comparação detalhada](docs/comparison.md) · [Estudo técnico com o FastReport Open Source](docs/comparativo-fastreport-opensource.md)

### Vindo do SSRS?

A Microsoft encerrou as novas versões do SSRS e indica o Power BI Report Server como sucessor. Se você prefere levar os relatórios para dentro da sua aplicação .NET, o OmniReport lê os arquivos `.rdl`, converte as expressões e lista o que precisa de revisão.

```bash
dotnet run --project samples/Reporting.Samples.RdlImport -- caminho/do/relatorio.rdl
```

Veja a [conformidade por recurso](docs/rdl-spec-compliance.md) e o [guia de importação](docs/rdl-import.md).

## Exemplos prontos

| Exemplo | O que mostra |
|---|---|
| [BlazorServer](samples/Reporting.Samples.BlazorServer) | Designer e Viewer completos, com dezenas de relatórios |
| [CodeFirst](samples/Reporting.Samples.CodeFirst) | Vendas, cupom, dashboard, matriz, mapa, etiquetas e contratos em todos os formatos |
| [Minimal](samples/Reporting.Samples.Minimal/README.md) | Canvas para PDF e impressora, com o mínimo de pacotes |
| [CanvasViewer](samples/Reporting.Samples.CanvasViewer/README.md) | Salvar, reabrir, imprimir e exportar um `.repdoc` |
| [ExpiryBadge](samples/Reporting.Samples.ExpiryBadge) e [PropertyEditors](samples/Reporting.Samples.PropertyEditors) | Componente, editor, comando e painel próprios |
| [OrderTemplates](samples/Reporting.Samples.OrderTemplates) | Modelos e assistente da empresa no Designer |
| [RdlImport](samples/Reporting.Samples.RdlImport) | Importação de `.rdl` do SSRS |
| [DatabaseReport](samples/Reporting.Samples.DatabaseReport) | Relatório a partir de um banco SQLite |
| [WindowsPrinting](samples/Reporting.Samples.WindowsPrinting) | Impressão pelo spooler do Windows |
| [MauiHybrid](samples/Reporting.Samples.MauiHybrid) | Os mesmos componentes em aplicativo nativo |

```bash
# Gera todos os relatórios de exemplo na pasta ./out
dotnet run --project samples/Reporting.Samples.CodeFirst -c Release -- ./out
```

## Como funciona

```mermaid
flowchart LR
    D[Designer Blazor] --> M[Definição .omnireport]
    C[Code First] --> M
    R[SSRS .rdl] --> M
    M --> P[Paginação]
    K[Canvas] --> G[RenderedReport]
    P --> G
    G --> V[ReportViewer]
    G --> E[PDF · Excel · Word · Web · Dados]
    G --> I[Windows · ESC/POS · Android]
    G --> S[.repdoc]
    S -.->|reabrir| V
```

O núcleo não depende de interface nem de plataforma, e cada saída é um pacote separado. A [referência técnica](docs/referencia-tecnica.md) traz o diagrama completo, os limites e os contratos.

### Pacotes

Todos usam o prefixo `AndersonN.Omni.Report.` e o namespace `Reporting.*`.

| Necessidade | Pacotes |
|---|---|
| Criar e paginar | `CodeFirst`, `Layout`, `Rendering.Skia` |
| Interface Blazor | `Designer.Blazor`, `Viewer.Blazor`, `Designer.Blazor.DataConnect` |
| Exportar | `Output.{Pdf,Excel,Docx,Html,Svg,Image,Csv,Json,Xml,Markdown}` ou `Output.All` |
| Dados | `DataSources.{SqlServer,PostgreSql,MySql,Sqlite,AdoNet,Json,Csv,Xml,WebService,FileSystem}` |
| Imprimir | `Printing.{WindowsSpooler,EscPos,Android}` |
| Hospedar | `Hosting.AspNetCore` |
| Complementos | `Barcode`, `Maps`, `Expressions.Lua`, `Expressions.Roslyn` |

[Matriz de pacotes por cenário](https://github.com/afernandes/Omni.Report/wiki/Matriz-de-pacotes-NuGet)

## Documentação

| Para | Leia |
|---|---|
| Criar relatórios | [Guia do usuário](docs/user-guide.md) · [Designer](docs/designer.md) · [Expressões](docs/expressions.md) · [Estilos e regras](docs/estilos-e-formatacao-condicional.md) · [Mestre-detalhe](docs/master-detail.md) |
| Integrar | [Fontes de dados](docs/data-sources.md) · [Impressão](docs/printing.md) · [Localização](docs/localizacao.md) · [Canvas](docs/low-level-canvas.md) · [Viewer](docs/viewer-svg.md) |
| Estender | [Guia do desenvolvedor](docs/developer-guide.md) · [Biblioteca de componentes](docs/template-biblioteca-componentes.md) · [Referência técnica](docs/referencia-tecnica.md) |
| Avaliar | [Comparação](docs/comparison.md) · [Benchmarks](docs/benchmarks.md) · [Conformidade RDL](docs/rdl-spec-compliance.md) · [Especificação do formato](docs/spec/README.md) · [Changelog](CHANGELOG.md) |

## Estado do projeto

O OmniReport está em **pré-1.0**: a API pública ainda pode mudar entre versões, e as quebras ficam registradas no [changelog](CHANGELOG.md). A suíte tem mais de 2.400 métodos de teste em 28 projetos, e o código de produção compila com avisos tratados como erros.

O [roadmap](ROADMAP.md) é público. Entre as próximas propostas estão DataMatrix, PDF/A e assinatura digital.

## Participe

- **Gostou da ideia?** Deixe uma ⭐ para ajudar outras pessoas a encontrar o projeto.
- **Encontrou um problema ou sentiu falta de algo?** [Abra uma issue](https://github.com/afernandes/Omni.Report/issues/new).
- **Quer contribuir?** Leia o [guia de contribuição](CONTRIBUTING.md).
- **Achou uma vulnerabilidade?** Siga a [política de segurança](SECURITY.md) e não abra issue pública.

```bash
dotnet build OmniReport.slnx -c Release
dotnet test OmniReport.slnx
```

## Licença

[MIT](LICENSE). Use, modifique e distribua, inclusive em produtos comerciais, mantendo o aviso de copyright.
