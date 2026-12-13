# Designer Blazor

O designer visual é distribuído como **Razor Class Library** (`Reporting.Designer.Blazor`)
e pode ser embedded em qualquer Blazor Web App ou MAUI Blazor Hybrid. O visual segue o
design system **Print Studio** (paleta ferrugem `#C2410C`, IBM Plex Sans/Mono, Bootstrap
5.3.3, ícones Lucide).

## Cores e preenchimentos

Veja [como escolher cores, aplicar gradientes e configurar paletas](designer-cores.md).

## Fontes

Veja [como escolher, registrar e validar fontes](designer-fontes.md) no Designer, no Code First e no Canvas.

## Editores de componentes

Selecione um componente e pressione **F2**, dê dois cliques nele ou use **Editar componente** no menu de contexto. **F8** continua abrindo o editor de expressões. O comando de edição atua sobre uma única seleção desbloqueada.

| Componente | Ação principal |
|---|---|
| Rótulo e caixa de texto | Editar no local. Em um controle aninhado, abrir o editor de expressões |
| Imagem | Escolher arquivo de até 4 MB, caminho, URL ou expressão e ajustar o dimensionamento |
| Código de barras e QR Code | Editar o conteúdo e a simbologia ou o nível de correção de erros |
| Gráfico | Alterar tipo, título, legenda e séries. Informar categoria e valor por série |
| Tabela | Editar colunas, linhas e células do Tablix |
| Matriz | Ajustar fonte, vínculo mestre, grupos e medidas do mesmo Tablix |
| Sub-relatório | Abrir uma guia ou editar o vínculo quando o filho estiver indisponível |
| Outros | Abrir o editor registrado pela aplicação ou mostrar o painel de propriedades |

Nos diálogos, **Aplicar** confirma o conjunto de mudanças em uma única operação. **Cancelar** ou **Esc** descarta o rascunho. Ao usar **fx**, confirme primeiro a expressão e em seguida o componente. Se cancelar o componente, a alteração na expressão também será descartada. Depois de aplicar, use **Ctrl+Z** para desfazer e **Ctrl+Y** para refazer.

Para experimentar no Designer do exemplo Blazor Server, abra **20 · Sales matrix**, edite o título de uma medida e abra **fx**. Cancele somente a expressão e observe que o novo título continua no diálogo. Aplique, pressione **Ctrl+Z** e confira com **F2** que o título anterior voltou.

### Registrar um editor externo

O exemplo **29 · Expiry badge** usa o [editor do selo de vencimento](../samples/Reporting.Samples.PropertyEditors/ExpiryBadgeEditor.razor). Após registrar o modelo no catálogo de componentes, associe o tipo ao editor no programa da aplicação Blazor.

```csharp
using Reporting.Designer.Blazor.ComponentEditing;
using Reporting.Samples.ExpiryBadge;
using Reporting.Samples.PropertyEditors;

builder.Services.AddOmniReportComponentEditors(editors =>
    editors.Register<ExpiryBadgeElement, ExpiryBadgeEditor>());
```

Crie um componente Razor derivado de `PropertySectionComponent`. A versão mínima abaixo reaproveita os campos e as expressões da categoria do selo.

```razor
@using Reporting.Designer.Blazor.Components
@using Reporting.Designer.Blazor.PropertyEditing.Sections
@inherits PropertySectionComponent

<PropertyGridMetaSection Element="Context.Element"
                         Category="Expiry badge"
                         OnEditExpression="Context.OnEditExpression" />
```

Edite apenas `Context.Element`, que é o rascunho. Use `Context.Model` para ler a definição atual, como faz a [prévia do selo](../samples/Reporting.Samples.PropertyEditors/ExpiryBadgeEditor.razor.cs). O Designer cuida da confirmação e do histórico. Para trocar apenas um campo, como o calendário, use `AddOmniReportPropertyEditors`. O registro do editor inteiro é por tipo concreto e pode substituir um editor padrão. O REPX e o REPJSON guardam a definição do relatório. A aplicação escolhe os componentes de interface confiáveis.

### Abrir um sub-relatório

O exemplo **30 · Subreport** contém uma referência criada com `.Subreport("Expiry")`. No Designer, informe `ResolveSubreportAsync="ResolveChildAsync"`. O exemplo permite somente o identificador cadastrado.

```csharp
private static Task<Reporting.ReportDefinition?> ResolveChildAsync(string id, CancellationToken token)
{
    token.ThrowIfCancellationRequested();
    return Task.FromResult(id == "Expiry" ? ExpiryBadgeReport.Build().Definition : null);
}
```

Em produção, autorize a consulta no catálogo do usuário e retorne `null` para referências indisponíveis. Evite usar o identificador como caminho ou URL. Se a consulta falhar ou faltar o identificador, o Designer oferece o editor de vínculo, dados e parâmetros. A definição incorporada pode ser aberta diretamente.

Abra o filho, volte ao pai e repita o duplo clique. A guia do filho é reutilizada e mantém seu próprio histórico. **A edição da guia não atualiza automaticamente o catálogo nem a definição incorporada no pai.** A aplicação controla a persistência. A prévia do pai consulta o catálogo para as referências diretas e não utiliza rascunhos de outras guias.

## Editar texto diretamente na página

Dê dois cliques em um **Rótulo** ou em uma **Caixa de texto** desbloqueada. A área de edição acompanha o elemento e pode crescer temporariamente para acomodar várias linhas, sem alterar as dimensões impressas.

| Ação | Resultado |
|---|---|
| Enter ou clique fora | Confirma a edição em uma operação do histórico |
| Shift+Enter | Insere uma quebra de linha |
| Esc | Descarta o rascunho |
| Botão **fx** ou F8 durante a edição | Abre o editor de expressões com o rascunho. Aplicar salva a expressão e Cancelar preserva o valor original |
| Ctrl+Z ou Ctrl+Y depois de confirmar | Desfaz ou refaz a edição no relatório |

## Criar e editar parâmetros

Abra **Dados → Parâmetros** ou use **Relatório → Parâmetros** para abrir o grupo pelo menu. A antiga guia separada foi incorporada a **Dados**, junto com as fontes e as variáveis. Filtre por nome ou texto de apresentação. A busca também encontra fontes, campos e variáveis, sem modificar a ordem do relatório.

1. Clique em **+** no cabeçalho do grupo para criar um parâmetro. Para editar, clique no nome ou no lápis.
2. Em **Geral**, defina o nome usado nas expressões, o tipo, o texto de apresentação e as regras de preenchimento. O nome precisa ser único. Use **Oculto** quando o valor não deve ser solicitado na prévia.
3. Em **Valor padrão**, escolha entre ausência de padrão, valor fixo ou expressão. Uma data usa calendário. Para usar uma expressão, abra **fx** e experimente `Today()`. Os parâmetros anteriores estão disponíveis nesse contexto. Os campos das linhas ainda não estão disponíveis.
4. Em **Valores disponíveis**, inclua linhas de valor e rótulo. Para uma seleção de cidades, marque **Carregar valores de uma fonte de dados**, informe a fonte `Cities`, o valor `Id` e o rótulo `Name`. Para filtrar pelo parâmetro `State`, escolha-o em **Parâmetro pai** e informe `StateCode` como campo de filtro. O Designer sugere nomes conhecidos e permite informar nomes fornecidos pelo aplicativo.
5. Clique em **Aplicar**. **Cancelar** e **Esc** descartam o rascunho. A lixeira pede confirmação. Use **Ctrl+Z** e **Ctrl+Y** para desfazer ou refazer uma operação completa, inclusive uma exclusão.

Quando há lista fixa e consulta, os itens fixos aparecem primeiro. Para datas sem lista, o editor prioriza o calendário e omite a guia de valores disponíveis. Se uma data já tem opções, a guia continua acessível. Para definições com valor literal e expressão, o valor literal tem prioridade quando o aplicativo ou a prévia não fornecem um valor.

No exemplo **01 · Vendas**, renomeie `DataInicio` para `StartDate`. Antes de aplicar, confira a lista **Referências**. O cabeçalho passa a usar `{Parameters.StartDate:dd/MM/yyyy}`. **Ctrl+Z** restaura o nome e as referências juntos. Ao excluir, a lista serve de aviso. Confirmar a exclusão mantém as fórmulas existentes, que podem precisar de correção.

### O que muda ao renomear

O Designer reconhece referências explícitas como `Parameters.State` em expressões, trechos de modelos de texto, filtros e valores padrão. Atualiza também o parâmetro pai de uma cascata e o vínculo entre o parâmetro do relatório e o marcador da consulta. O marcador SQL mantém seu nome. Textos literais, como `'Parameters.State'`, e nomes maiores, como `Parameters.StateCode`, permanecem intactos.

Revise manualmente SQL livre, scripts e referências construídas dinamicamente. A busca nesses textos pode sinalizar coincidências e não identifica nomes montados em tempo de execução. Abrir o editor não executa consultas nem scripts.

### Valores múltiplos e cascata

Em **Geral**, marque **Permitir vários valores**. Em **Valor padrão**, escolha o valor fixo e informe um valor por linha. Use datas no formato `2026-05-01` e ponto decimal nos códigos de opções numéricas. Para restringir uma data a uma lista, clique em **Configurar datas disponíveis**. Os padrões múltiplos são gravados em REPX e REPJSON com o tipo de cada item.

Para reproduzir no Code First, registre a fonte `Cities` com os campos `Id`, `Name` e `StateCode` na aplicação. A definição equivalente fica assim.

```csharp
using Reporting.CodeFirst;
using Reporting.Parameters;

var cities = ParameterAvailableValues.FromCascadingQuery(
    "Cities", "Id", "StateCode", "State", "Name");

var report = ReportBuilder.Create("Orders")
    .Parameters(p => p
        .AddMultiple<string>("State", ["SP", "RJ"])
        .Add<int>("City", availableValues: cities)
        .AddMultiple<int>("Ids", [2, 7])
        .AddExpression<DateTime>("Day", "Today()"))
    .Build();
```

O nome começa com letra ou sublinhado e aceita letras, números e sublinhados. Evite nomes que difiram apenas por maiúsculas. Um padrão por expressão só pode consultar parâmetros anteriores. A cascata resolve o pai antes dos filhos mesmo quando a ordem de exibição é diferente. Ciclos, pais ausentes e opções fixas de tipo incompatível impedem a aplicação ou construção. Se o esquema da fonte estiver disponível, um campo inexistente gera erro. Sem metadados, confirme os nomes no provedor.

### Prévia e Viewer

Use **F5** para testar. Ao alterar o pai, o Designer conserva apenas as seleções que ainda estão disponíveis no filho. Com vários estados, a lista reúne as cidades de todos os estados escolhidos. O Viewer precisa que a aplicação forneça `ResolveValuesAsync` para opções consultadas. Use `ParameterValueResolver.ResolveAsync` com os mesmos dados da prévia.

A prévia não grava os valores digitados como padrões do relatório. Desmarque **Lembrar valores** para perguntar novamente na próxima execução. Editar, desfazer ou refazer a definição invalida os valores memorizados do parâmetro e de seus dependentes apenas no documento afetado. Parâmetros ocultos não abrem a janela. No Viewer, use `ReportViewerSource.FixedValues` para impedir a edição dos valores definidos pela aplicação. `InitialValues` apenas preenche os valores iniciais.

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

Na guia **Papel**, escolha o formato e a orientação. Os ícones mostram a folha em pé (**Retrato**) ou deitada (**Paisagem**). **Aplicar** atualiza a folha na área de desenho. **Cancelar** descarta as alterações do diálogo. Para um tamanho personalizado, informe a largura e a altura em milímetros na orientação retrato.

As quatro margens delimitam a área útil da página. As **colunas da página** distribuem os registros na impressão. Por exemplo, com duas colunas e 5 mm de espaçamento, os registros descem pela primeira coluna, continuam no topo da segunda e passam à folha seguinte quando ambas estão cheias. Essa configuração é independente das colunas de uma tabela ou matriz. No Designer, desenhe o detalhe uma vez, dentro da primeira coluna. As guias indicam o espaço disponível, e os elementos conservam suas larguras. Abra a **Prévia** para ver a repetição com os dados e as quebras de página.

Em papel contínuo (altura zero), o relatório cresce com o conteúdo e usa uma única coluna em retrato. O campo de espaçamento só fica disponível a partir da segunda coluna.

Em **Configuração de página → Marca-d’água**, edite o texto e a imagem que acompanham cada folha. Consulte o [guia com exemplos e formatos de saída](marca-dagua.md).

### Conferir o fluxo com uma folha de etiquetas

Na aplicação `Reporting.Samples.BlazorServer`, abra **Designer → 27 · Inventory labels**. Cada registro contém um produto, o endereço de estoque e um código de barras Code 128. Em **Configuração de página → Papel**, confira o formato A4 em retrato, as margens de 12,5 mm, as duas colunas e o espaçamento de 5 mm. O modo **Usar etiquetas de altura fixa** define 42 mm de altura e 3 mm de espaço entre linhas. O detalhe tem uma única etiqueta com 90 mm de largura. O sombreado mostra onde os próximos registros serão impressos. Consulte a [configuração e os limites de edição](etiquetas.md).

Pressione **F5** para abrir a prévia e confira os números em cada coluna.

| Folha | Coluna esquerda, de cima para baixo | Coluna direita, de cima para baixo |
|---|---|---|
| 1 | Label 001 a Label 006 | Label 007 a Label 012 |
| 2 | Label 013 a Label 018 | Label 019 e Label 020 |

Para testar só o espaçamento, mantenha as duas colunas e reduza o valor de **5 mm** para **1 mm**. A primeira coluna continua na margem esquerda. A segunda começa cerca de 2 mm mais à esquerda, pois o motor reparte os 4 mm recuperados entre as duas colunas. O contorno desenhado para cada etiqueta conserva seus 90 mm de largura.

Para testar a paginação, mude a quantidade para **1**, clique em **Aplicar** e abra a prévia novamente. As mesmas 20 etiquetas passam a ocupar **quatro folhas**. Para conferir o espaçamento original em papel, exporte o PDF da configuração de duas colunas e imprima em **tamanho real (100%)**. No menu da galeria, **27 · Inventory labels** abre diretamente a configuração original no Viewer.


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

## Encontrar e editar uma propriedade

Selecione um elemento e clique em **Buscar propriedades** no painel **Propriedades**. A busca inclui as subpropriedades recolhidas e mostra o caminho completo de cada resultado. Também é possível usar **Ctrl+K** para procurar comandos e propriedades na mesma janela.

No exemplo 29, selecione o selo de vencimento e digite **Espessura**. Escolha **Borda › Direita › Espessura** com um clique ou com as setas e **Enter**. O Designer abre a categoria e o lado da borda e coloca o foco no valor em milímetros. Digite o valor e pressione **Tab** para confirmá-lo. Para calcular a espessura por expressão, clique em **fx** ou navegue com **Tab** até **fx**, pressione **Enter** e aplique a fórmula. Também é possível buscar pelo caminho do Code First, como `Style.Border.Right.Thickness`.

Dentro do editor de expressões, se **Tab** inserir uma tabulação, use **Ctrl+M** para alternar a navegação por foco. Em seguida, use **Tab** até **Aplicar** e pressione **Enter**.

### Revisar as propriedades com expressão

Na guia **Propriedades**, use a lista abaixo da busca para alternar entre **Todas as propriedades**, **Modificadas**, **Favoritas** e **Com expressão**. O botão **A–Z** ordena os nomes no idioma da interface. Clique no ícone de categorias para voltar ao agrupamento anterior. Os mesmos editores e ações ficam disponíveis nas duas ordenações.

Use a estrela ao lado do nome para favoritar uma propriedade. A estrela preenchida indica que ela foi salva nas preferências. Cada lado de uma borda tem um caminho próprio. Por exemplo, favoritar a cor da borda superior mantém a cor da borda inferior fora da lista. Para remover uma favorita, clique novamente na estrela ou use Tab e Espaço.

Passe o mouse sobre o nome para consultar a origem do valor e a descrição disponível. O **fx** contornado abre o editor para vincular uma propriedade. O **fx** preenchido indica uma expressão em uso. Selecione **Com expressão** para revisar os vínculos do elemento selecionado. A expressão principal de uma caixa de texto ou de um código de barras também aparece quando está preenchida.

No exemplo 29, o filtro revela **Borda › Topo › Cor**, mesmo com a borda recolhida. A busca de propriedades passa a considerar os resultados filtrados. Use **fx** para editar a fórmula ou **×** para remover o vínculo e voltar ao valor fixo. Selecione **Todas as propriedades** para voltar à lista completa com as seções e os lados da borda como estavam.

### Navegar pelas categorias

Cada cabeçalho mostra quantos itens estão disponíveis naquela categoria. **Layout**, por exemplo, mostra quatro itens para um elemento com X, Y, largura e altura. Abrir os lados de **Borda** preserva a contagem da categoria. Com o filtro **Com expressão** ativo, o número passa a indicar quantas propriedades usam expressão, inclusive as subpropriedades. Categorias sem itens ficam ocultas.

Clique no cabeçalho para abrir ou recolher só aquela categoria. Pelo teclado, use **Tab** ou **Shift+Tab** até o cabeçalho e pressione **Enter** ou **Espaço**. A contagem continua visível quando a categoria está recolhida. Ao escolher um resultado na busca, o Designer abre a categoria correspondente e leva o foco até a propriedade.
