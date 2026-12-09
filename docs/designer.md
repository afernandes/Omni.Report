# Designer Blazor

O designer visual é distribuído como **Razor Class Library** (`Reporting.Designer.Blazor`)
e pode ser embedded em qualquer Blazor Web App ou MAUI Blazor Hybrid. O visual segue o
design system **Print Studio** (paleta ferrugem `#C2410C`, IBM Plex Sans/Mono, Bootstrap
5.3.3, ícones Lucide).

## Criar uma matriz na banda de detalhe

1. Cadastre a fonte `Sales` com os campos `Store`, `Month` e `Amount`.
2. Abra as propriedades da banda **Detail** e deixe **Detail dataset** em branco. Isso gera uma ocorrência, mesmo quando há fontes cadastradas.
3. Insira **Table** nessa banda. Nas propriedades do Tablix, selecione `Sales` como fonte e ative **Matrix**.
4. Configure `Fields.Store` nas linhas, `Fields.Month` nas colunas e `Sum(Fields.Amount)` na célula de valor. Confira os totais na prévia.
5. Para repetir a matriz consolidada por loja, selecione a fonte de lojas em **Detail dataset**. Limpar o campo volta a produzir uma matriz. Uma fonte selecionada e vazia gera zero ocorrências do detalhe.

Na aplicação de exemplo, abra **Designer → 20 · Sales matrix** para experimentar uma matriz com duas medidas e conferir o resultado em **Preview (F5)**.

O Designer salva essas duas escolhas em `.repx` e `.repjson`. Em listagens anteriores que repetiam pela fonte implícita, selecione a fonte de registros nas propriedades do detalhe. [Exemplo equivalente em Code First](user-guide.md#matriz-consolidada-na-banda-de-detalhe)

### Exibir apenas as vendas da loja atual

1. No editor da fonte filha `Sales`, abra a aba de relações. Crie `StoreSales`, com `Stores` como fonte pai, `Id` como campo do pai e `StoreId` como campo da filha.
2. Selecione `Stores` em **Detail dataset**. Insira um texto com `{Fields.Name}` no detalhe para identificar a loja inclusive quando não houver vendas.
3. Insira **Table** no detalhe, ative **Matrix** e escolha `Sales` em **Dataset**. Em **Master relation**, selecione `StoreSales (Stores → Sales)`. Configure as linhas, as colunas e a medida.
4. Confira a prévia. **None (all rows)** volta a exibir todas as vendas em cada ocorrência. Para imprimir um consolidado apenas uma vez, coloque uma segunda matriz sem relação no rodapé do relatório.

O seletor oferece as relações da fonte mestre compatíveis com o conjunto da matriz. Uma seleção que ficou indisponível continua visível para correção. O vínculo é salvo em `.repx` e `.repjson`. No exemplo **23 · Sales by store**, confira as lojas Central, North e West e o total geral. [Exemplo equivalente em Code First](user-guide.md#matriz-com-as-vendas-do-registro-mestre)

## Setup

### Blazor Web App

`Program.cs` — o designer é uma Razor Class Library; registre o pipeline de preview/impressão/
exportação. O `<ReportDesigner />` em si **não** exige um `AddOmniReportDesigner()` (esse método
não existe):

```csharp
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

builder.Services.AddOmniReportViewer();              // pipeline de preview (Skia)
builder.Services.AddOmniReportDesignerPrinting();    // impressão: browser universal + nativo opt-in
builder.Services.AddOmniReportDesignerDataConnect(); // editor de fonte de dados live-DB (opcional)
builder.Services.AddOmniReportExporters();           // pacote Output.All: os 9 formatos no menu e no preview
```

O Designer só traz o exportador PDF (a impressão gera PDF). Os demais formatos vêm do host: `AddOmniReportExporters()`
do pacote `Output.All` registra todos; para enviar só alguns, referencie os pacotes `Output.*` desejados e registre
cada um com `services.AddSingleton<IReportExporter, ...>()` — um host com Designer + PDF não restaura ClosedXML nem
OpenXml.

Na prévia, clique em **PDF** para baixar o relatório imediatamente. A seta **Outros formatos de exportação**
abre a lista dos demais formatos registrados pelo aplicativo. Escolher Excel, por exemplo, baixa o arquivo
`.xlsx` e mantém PDF como ação principal. Com apenas um formato, o botão exporta diretamente.
Se o aplicativo oferecer vários formatos sem PDF, a ação principal usa o exportador marcado com
`IsPrimary` ou, na ausência dele, o primeiro da lista. **Imprimir** continua ao lado do botão de exportação.

`App.razor` (ou `_Host.cshtml`) — carregue as **cinco** folhas de estilo (nesta ordem) no
`<head>` e o módulo JS antes de `</body>` (o JS habilita drag/resize, marquee, smart-guides
e réguas):

```razor
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/tokens.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/base.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/layout.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/components.css" />
<link rel="stylesheet" href="_content/Reporting.Designer.Blazor/css/overlays.css" />
<!-- ...antes de </body>: -->
<script src="_content/Reporting.Designer.Blazor/js/designer.js"></script>
```

Página `/designer` — o componente recebe um `DesignerState` em `InitialState` e devolve o
`.repx` salvo via `OnSaved`:

```razor
@page "/designer"
@rendermode InteractiveServer
@using Reporting.Designer.Blazor
@using Reporting.Designer.Blazor.ViewModels

<ReportDesigner InitialState="_state" OnSaved="HandleSaved" />

@code {
    private readonly DesignerState _state = new();

    private async Task HandleSaved(byte[] repxBytes)
        => await File.WriteAllBytesAsync("user-report.repx", repxBytes);
}
```

> Para abrir um relatório existente, troque o conteúdo do estado com
> `_state.ReplaceActiveReport(ReportDefinitionViewModel.FromDefinition(def))` ou
> `_state.Load(repxBytes)`.

### MAUI Blazor Hybrid

Já vem habilitado no sample `Reporting.Samples.MauiHybrid` — UI desktop no Windows,
viewer touch no Android.

## Editor de expressões: Monaco, offline e CSP

Os editores de expressão e de SQL usam o [Monaco](https://microsoft.github.io/monaco-editor/) (o editor do VS
Code), carregado sob demanda na primeira vez que um deles abre. **O Monaco vem dentro do pacote do Designer**
(`_content/Reporting.Designer.Blazor/lib/monaco`, versão em `lib/monaco/VERSION`): nenhum CDN é consultado, o
editor funciona offline e numa rede corporativa fechada, e o código que roda no navegador é o publicado no pacote.
Só o necessário é empacotado (~4,2 MB): núcleo do editor, worker, fonte de ícones e a linguagem SQL.

**Se o Monaco não carregar** (script bloqueado, URL configurada inacessível), o editor não fica vazio: depois de
15 s, ou na hora se o carregamento falhar, ele vira um campo de texto simples, com um aviso, e a expressão continua
editável e aplicável. Perde-se o realce de sintaxe e o autocompletar; inserir um campo pela lista lateral acrescenta
o texto ao final.

**Outra versão do Monaco**, servida pelo host (opcional):

```csharp
builder.Services.AddOmniReportMonaco(o => o.BaseUrl = "/lib/monaco/vs");
```

A URL aponta para a pasta `min/vs` do pacote `monaco-editor`. Uma URL em outra origem (um CDN) funciona, mas
exige `worker-src data:` na CSP e devolve a dependência de rede.

**Content-Security-Policy** com a cópia empacotada:

| Diretiva | Valor | Por quê |
|---|---|---|
| `script-src` | `'self'` | `loader.js` e os módulos AMD do Monaco |
| `worker-src` | `'self'` | o worker do editor (`base/worker/workerMain.js`) |
| `style-src` | `'self' 'unsafe-inline'` | o Monaco injeta estilos em tempo de execução |
| `font-src` | `'self'` | a fonte de ícones do editor |

**Atualizar a cópia empacotada** (manutenção do repositório): `./tools/update-monaco.ps1 -Version x.y.z` baixa o
pacote com `npm pack`, copia só a lista de arquivos do script e grava a versão. Depois, abra os dois editores no
sample e confira o console do navegador: se uma versão nova precisar de outro arquivo, o módulo que faltou aparece
ali e entra na lista do script.

## Estrutura

O designer segue o esqueleto especificado no design package (`Docs/COMPONENTS.md`):

```
ReportDesigner
├── TopBar              ← logo, tabs, command palette trigger (⌘K)
├── Toolbar             ← formatação, alinhamento, undo/redo
├── LeftPanel
│   ├── ElementToolbox  ← drag-source de elementos
│   └── DataSourcesTree ← campos arrastáveis
├── CanvasRegion
│   ├── RulerHorizontal/Vertical
│   ├── PageCanvas
│   │   └── BandStrip × N
│   ├── SelectionLayer
│   ├── SmartGuidesLayer
│   └── MarqueeLayer
├── RightPanel
│   └── PropertyGrid    ← editores categorizados por tipo de propriedade
└── StatusBar           ← zoom, posição, página atual
```

## Atalhos de teclado

A matriz completa fica em `src/Blazor/Reporting.Designer.Blazor/Docs/KEYBOARD-SHORTCUTS.md`.
Resumo:

| Categoria | Atalho | Ação |
|---|---|---|
| Globais | `Ctrl+S` | Salvar `.repx` |
| | `Ctrl+O` | Abrir |
| | `Ctrl+Z` / `Ctrl+Y` | Undo / Redo |
| | `F5` | Toggle Preview |
| | `Ctrl+K` | Command Palette |
| Seleção | `Ctrl+A` | Selecionar tudo |
| | `Shift+Click` | Adicionar à seleção |
| | `Esc` | Limpar seleção |
| Manipulação | `Delete` | Remover |
| | `Arrows` | Mover 1 mil |
| | `Shift+Arrows` | Mover 10 mils |
| Alinhamento | `Ctrl+L` | Alinhar esquerda |
| | `Ctrl+R` | Alinhar direita |
| | `Ctrl+E` | Centralizar horizontal |
| Property Grid | `F8` | Abrir Expression Editor |

## ViewModels

A camada de UI usa ViewModels mutáveis (`ReportDefinitionViewModel`,
`BandViewModel`, `ElementViewModel`) com `INotifyPropertyChanged` interno.
Conversão de/para `ReportDefinition` (records imutáveis) acontece em load/save.

```csharp
var vm = ReportDefinitionViewModel.FromDefinition(report); // records imutáveis → VM mutável
vm.Name = "Vendas (rev. 2)";                               // edição via propriedades observáveis
var updated = vm.Build();                                  // VM → ReportDefinition imutável
```

`PageSetup` é um record imutável — para alterá-lo, troque o valor inteiro
(`vm.PageSetup = vm.PageSetup with { Margins = ... }`), não um sub-campo.

## Undo/Redo

`CommandHistory` operando sobre `IDesignerCommand`:

```csharp
public interface IDesignerCommand
{
    void Execute(DesignerState state);
    void Undo(DesignerState state);
}
```

Implementações já prontas: `AddElement`, `MoveElement`, `ResizeElement`,
`DeleteElement`, `ChangeProperty`, `ReorderElement`.

Limite default: 100 comandos. Configurável via `DesignerOptions.HistoryDepth`.

## Themes

Duas variantes via `data-theme` no `<html>`:

```javascript
document.documentElement.setAttribute('data-theme', 'dark');
```

Todos os componentes consomem tokens via `var(--*)`. **Não há literais de cor**
nos `.razor.css` — uma lint rule no CI valida.

## Customização

O ponto de extensão público do `<ReportDesigner />` é o `DesignerState` passado em
`InitialState` — monte-o antes de renderizar o componente:

- **Catálogos**: popule `DataSources`, `Parameters` e `Relations` (fontes, parâmetros e
  relações master-detail disponíveis no editor).
- **Relatório inicial**: `ReplaceActiveReport(...)` ou `Load(repxBytes)` para abrir um `.repx`.
- **Dados de preview**: `PreviewDataRegistry` injeta dados in-memory para o preview renderizar
  elementos data-bound (gráficos/tablix/map) sem um banco vivo.
- **Tema**: `Theme = "dark"` (ou `data-theme` no `<html>`); sobrescreva os tokens `--*` do
  `tokens.css` para repaginar a paleta.

`DesignerState` é `sealed` — componha (monte e configure a instância), não herde.
