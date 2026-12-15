# Design — PropertyGrid orientado a metadados (herança automática de propriedades)

Para começar com uma biblioteca pronta para editar, consulte [Criar uma biblioteca de componentes pelo Visual Studio ou dotnet new](template-biblioteca-componentes.md).

## Etapa A · editores de propriedades implementados

O Designer permite substituir o editor de uma propriedade por um componente Blazor da aplicação. A linha mantém o botão **fx**, a remoção do vínculo e a restauração do valor padrão. O literal e a expressão têm armazenamento independente. Remover a expressão revela o literal anterior. O Designer registra as alterações no histórico para desfazer e refazer.

### Exemplo executável com um calendário externo

Execute `dotnet run --project samples/Reporting.Samples.BlazorServer`, abra a entrada **Property editors · Delivery window** no menu lateral ou acesse `/designer/property-editors`. As duas datas do período de entrega são `DateOnly?`. **Starts on** usa o campo de data do navegador. **Expires on** usa o `OmniDatePicker` do pacote `AndersonN.Omni.Blazor`, configurado para desabilitar sábados e domingos na seleção pelo calendário. A dependência desse pacote pertence à biblioteca do exemplo. [Biblioteca externa](../samples/Reporting.Samples.PropertyEditors) · [Página do exemplo](../samples/Reporting.Samples.BlazorServer/Components/Pages/PropertyEditorsPage.razor)

1. Escolha datas diferentes nos dois campos. Abra o calendário de **Expires on**, escolha um dia útil e confira a data inicial.
2. Use **Undo** e **Redo** para desfazer e refazer a mudança de vencimento. Use **Clear** no calendário para voltar ao valor nulo.
3. Defina um vencimento literal. Com o foco no **fx** dessa propriedade, pressione **Enter**, digite `Parameters.CutoffDate` e aplique. A linha mostra a expressão. Remova o vínculo pelo botão **×** e confira o vencimento anterior.

### Como registrar no host

Crie uma Razor Class Library com referência ao Designer e à biblioteca de interface escolhida. Um editor deriva de `PropertyEditorComponent`. O contexto expõe o descritor, o rótulo localizado, o valor CLR e `SetValueAsync`, que valida o tipo e encaminha a alteração ao proprietário. O editor de literal pode ser um calendário, uma caixa de texto ou outro componente Blazor. [Contrato do editor](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/PropertyEditorContext.cs) · [Adaptador do calendário](../samples/Reporting.Samples.PropertyEditors/BusinessCalendarEditor.razor)

```csharp
using Omni.Blazor;
using Reporting.Designer.Blazor.PropertyEditing;
using Reporting.Samples.PropertyEditors;

builder.Services.AddOmniComponents();
builder.Services.AddOmniReportPropertyEditors(editors => editors
    .Register<BusinessCalendarEditor>("business-calendar")
    .ForProperty<DeliveryWindow, DateOnly?>(window => window.ExpiresOn, "business-calendar"));
```

Carregue a folha de estilos da biblioteca na página que usa o calendário. O exemplo usa `_content/Omni.Blazor/css/omni.css`. Para registrar o calendário para todas as datas do host, use `.ForType<DateOnly>("business-calendar")`. Esse registro atende também a `DateOnly?`. Para escolher o editor no próprio modelo, use `[PropertyGrid(Editor = "business-calendar")]`. Mantenha o identificador estável entre os registros do host e os atributos.

A resolução segue a prioridade abaixo.

1. Registro de caminho e tipo proprietário por `ForProperty`. Entre tipos herdados prevalece o mais específico.
2. Identificador explícito no atributo `PropertyGrid`.
3. Registro por tipo CLR feito com `ForType`.
4. Editor nativo inferido do tipo da propriedade.

Um identificador desconhecido gera um diagnóstico na própria linha. O botão **fx** continua acessível. Para propriedades de modelos externos, a seção de metadados reconhece propriedades públicas graváveis, inclusive as decoradas com `Category`, `DisplayName` e `Description`. Use `[Browsable(false)]` para ocultar uma propriedade. As datas nativas incluem `DateOnly`, `TimeOnly`, `DateTime` e `DateTimeOffset`. Ao editar o horário de um valor com deslocamento, o campo preserva o deslocamento existente.

O caminho usado pelo Designer também é o caminho do vínculo no Code First. Por exemplo, `Bounds.Width` identifica a largura tanto em `.ForProperty<LabelElement, Unit>(label => label.Bounds.Width, ...)` quanto em `.Bind("Bounds.Width", "Parameters.LabelWidth")`. A configuração do calendário fica no host. O relatório guarda literais e expressões.

### Alcance da linha de propriedades

A linha comum atende às propriedades da seleção, incluindo as coleções apresentadas por editores especializados. Uma coleção, como `Cells` no Tablix, possui um caminho próprio. A edição de seus itens continua nas ferramentas de grupos, células e medidas. Comandos do Designer, como travar o arraste, atuam durante a autoria. O exemplo de calendário usa a mesma seção de propriedades do Designer, hospedada diretamente sobre um modelo do exemplo.

## Etapa B · compostos, opções contextuais e seções especializadas

### Editar um lado da borda

1. Selecione uma caixa de texto no Designer. Na grade, clique em **Borda** e depois em **Topo** para editar o estilo, a espessura e a cor. Pelo teclado, use **Tab** para focar o nome da propriedade e **Enter** ou **Espaço** para expandir ou recolher. A espessura do membro usa milímetros. A cor conserva a opacidade ao trocar o RGB. Uma borda inicialmente ausente começa transparente. Para torná-la visível, escolha um estilo, uma espessura positiva e uma opacidade maior que zero (255 é opaco).
2. Para alterar a borda inteira, abra **Todos os lados** no editor de borda. Para ajustar apenas o recuo esquerdo ou o tamanho da fonte, expanda o preenchimento interno ou a fonte e edite o membro correspondente.
3. Use **fx** na propriedade desejada. Por exemplo, `Style.Border.Top.Color` e `Style.Border.Bottom.Color` podem ter expressões independentes. Para substituir esses vínculos por um vínculo em `Style.Border`, remova primeiro os vínculos dos membros. O Designer identifica o caminho em conflito. A validação de um arquivo importado também informa a sobreposição.

Os caminhos são os mesmos no Code First. O trecho abaixo define a aparência da borda superior do rótulo conforme o parâmetro `Highlight` do relatório.

```csharp
detail.Label("Total")
    .Bind("Style.Border.Top.Style", "'Solid'")
    .Bind("Style.Border.Top.Thickness", "1")
    .Bind("Style.Border.Top.Color", "IIF(Parameters.Highlight, '#B45309', '#334155')");
```

O Designer e o motor materializam um composto ausente a partir do padrão declarado pelo tipo. A autoria pode usar `[ReportCompound(nameof(MyValue.Default), nameof(MyValue.Member))]` em um record. O primeiro nome identifica um campo, uma propriedade estática ou uma fábrica estática sem parâmetros que devolve o valor inicial. Os demais nomes identificam os membros graváveis, em ordem de exibição. Os valores e os caminhos de expressão ficam no REPX e no REPJSON. [Metadados de compostos](../src/Reporting.Core/Metadata/ReportCompoundAttribute.cs)

### Oferecer opções no host

Use `OptionsFor` para registrar valores tipados e legendas para uma propriedade. Uma lista fechada aceita os valores fornecidos. Se um relatório contiver um valor ausente da lista atual, a grade o sinaliza e o preserva até a próxima escolha. Para uma propriedade de texto, `allowCustomText: true` mantém a digitação livre. O provedor recebe o elemento e o esquema do relatório a cada atualização. O host fornece as legendas na cultura da interface.

```csharp
services.AddOmniReportPropertyEditors(editors => editors
    .OptionsFor<LineElement, LineDirection>(line => line.Direction, _ =>
    [
        new(LineDirection.Horizontal, "Horizontal"),
        new(LineDirection.Vertical, "Vertical")
    ])
    .OptionsFor<TextBoxElement, string>(box => box.Expression,
        context => context.Fields.Select(field =>
            new PropertyOption<string>($"Fields.{field}", field)),
        allowCustomText: true));
```

Sem personalização, o editor de enum usa a legenda de `Display`, seguida de `Description` e do nome do membro. Enums anuláveis permitem limpar a seleção. Em enums com `[Flags]`, cada escolha altera somente o bit correspondente. A legenda pode ser traduzida sem mudar o valor salvo.

### Seções de propriedades e dados da matriz

A grade resolve as seções de imagem, código de barras/QR e Tablix pelo tipo do elemento. Uma aplicação pode acrescentar uma seção com `editors.Section<TElement, TSection>()`. O componente Razor deriva de `PropertySectionComponent`. Seu `Context` expõe o elemento selecionado, o modelo, as fontes, as relações e as ações de edição. Use `ElementPropertyRow` com o caminho do membro para manter o botão **fx** e as alterações no histórico. [Registro de editores e seções](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/PropertyEditorRegistry.cs) · [Seção do Tablix](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Sections/TablixPropertySection.razor)

Para verificar no exemplo **23 · Sales by store**, selecione a matriz e troque o conjunto de dados de `Sales` para `Stores`. Os seletores de grupos e as sugestões de campos passam a oferecer `Id` e `Name`. As expressões já digitadas permanecem como estavam. Selecione um campo da nova fonte para acrescentá-lo ao grupo ou edite a fórmula manualmente. Confira as fórmulas antes de gerar a prévia quando os esquemas das fontes forem diferentes.

## Etapa C · selo de vencimento externo

O exemplo **29 · Expiry badge**, em `/designer` no projeto Blazor Server, abre um relatório criado pelo Code First. A mesma biblioteca fornece o componente **Selo de vencimento** na seção **Extensões** da toolbox. É possível inseri-lo com um clique ou arrastá-lo para uma banda. O projeto do selo referencia o Code First e pode ser usado por uma aplicação de console. [Biblioteca do selo](../samples/Reporting.Samples.ExpiryBadge/) · [Relatório do exemplo](../samples/Reporting.Samples.ExpiryBadge/ExpiryBadgeReport.cs)

### Registrar o componente

O modelo deriva de `ReportComponentElement`. O atributo `[ReportComponent("sample.expiry-badge", "Expiry badge", "calendar")]` declara o identificador persistente, a chave de tradução da legenda e o ícone. O construtor público sem parâmetros define o tamanho e a borda iniciais. Os atributos das propriedades configuram a categoria, o rótulo e a ordem na grade.

Use o mesmo catálogo para a toolbox e para abrir arquivos. Cada host escolhe as extensões que aceita. O identificador deve ser estável mesmo se a classe ou o assembly mudar de nome. [Modelo do selo](../samples/Reporting.Samples.ExpiryBadge/ExpiryBadgeElement.cs)

```csharp
using Reporting.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Samples.ExpiryBadge;
using Reporting.Serialization;

var catalog = ReportComponentCatalog.Empty.With<ExpiryBadgeElement>();
var state = new DesignerState { Components = catalog };
var xml = new RepxSerializer(migrations: null, components: catalog);
var json = new RepJsonSerializer(catalog);
```

No Blazor, passe o estado ao componente com `<ReportDesigner InitialState="state" />`. Um leitor sem o registro recebe um diagnóstico com `sample.expiry-badge`. No Designer, uma tentativa de abertura que falha preserva o documento em edição.

### Criar e editar

```csharp
using Reporting.CodeFirst;
using Reporting.Samples.ExpiryBadge;

var report = ReportBuilder.Create("Renewal")
    .Detail(detail => detail.Height(28)
        .ExpiryBadge(new DateOnly(2030, 6, 30))
        .At(12, 6)
        .Bind("Style.Border.Top.Color", "'#B45309'"))
    .Build();
```

O atalho `ExpiryBadge(...)` chama `BandContent.Element(...)`. Uma extensão pode usar esse mesmo ponto para inserir o próprio modelo e continuar com os métodos fluentes de posição, tamanho e expressões. No Designer, selecione o selo para editar a data, o formato, a legenda e cada lado da borda. O formato ISO produz `2030-06-30`. Os formatos curto e longo usam a cultura de execução do relatório. A propriedade **Exibir legenda** controla o prefixo `Expires:`.

### Reabrir, visualizar e exportar

1. No exemplo 29, confira a data e a expressão **fx** na cor da borda superior. Para criar outro selo, selecione a banda e use a toolbox.
2. Use **Arquivo → Salvar** para gravar o documento. Para obter a definição em JSON, use **Salvar uma cópia REPJSON**. **Abrir relatório** aceita tanto `.repx` quanto `.repjson`. **Salvar** conserva o formato do documento aberto.
3. Abra o arquivo salvo, confira as propriedades, execute **Prévia** e exporte para **PDF**. A data literal fica no arquivo em formato ISO e as expressões permanecem editáveis.

O paginador avalia as expressões e chama `CreateVisual(culture)` na instância resultante. O selo devolve um `LabelElement`. O motor aplica a posição, o estilo, a borda e as interações do selo à raiz desse visual. Prévia e PDF consomem as primitivas da mesma paginação. A projeção deve ser determinística, pois medição e desenho podem chamá-la separadamente. Exportadores orientados a dados, como planilhas, e a conversão para RDL têm contratos próprios.

## Plano das extensões da aplicação

Uma aplicação que referencia os pacotes do Omni.Report deve poder registrar um componente próprio e editar suas propriedades usando o Designer distribuído. Um segundo caso, independente, é substituir apenas o editor de uma propriedade de um componente existente. A proposta a seguir complementa a migração descrita no histórico deste documento.

### Diagnóstico anterior às etapas A, B e C

- A grade principal já delega parte do trabalho a `PropertyGridMetaSection`, mas seleciona por tipo os blocos de imagem, código de barras, QR e Tablix. A seção de metadados descobre membros herdados anotados e escolhe editores por tipo. A última escolha ainda é um `switch (d.Editor)` em Razor. Um identificador novo cai no editor de texto. [Grade](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGrid.razor) · [Seção de metadados](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGridMetaSection.razor) · [Descoberta de propriedades](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGridDescriptors.cs)
- O seletor de enum usa o nome do membro como chave de tradução. O editor atual de borda aplica a mesma configuração aos quatro lados. O modelo já representa lados independentes. O editor precisa conseguir alterar apenas `Style.Border.Top.Color` e preservar as demais arestas e fórmulas. [Editor de borda](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGridMetaSection.razor.cs) · [Modelo da borda](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Reporting.Core/Styling/Border.cs)
- A toolbox é construída a partir dos membros de `DesignerElementKind`. Ao reconstruir um elemento, o caso genérico de `ElementViewModel.FromElement` escolhe `TextBox`. O serializador já descobre certos tipos externos por convenção, mas sua lista de tipos escalares não inclui `DateOnly`, `DateTimeOffset` nem `decimal`. A emissão no layout também possui despacho por tipo. Assim, exibir um editor de data resolve apenas uma parte da experiência. [Toolbox](../src/Blazor/Reporting.Designer.Blazor/Features/Creation/Toolbox/ToolboxCatalog.cs) · [Modelo do Designer](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs) · [Serialização](../src/Reporting.Serialization/Internal/ElementSerializationRegistry.cs) · [Emissão de elementos](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs)

### Referências de mercado

| Produto e superfície consultada | Mecanismo documentado | Aplicação ao Omni.Report |
|---|---|---|
| DevExpress Reporting, Designer web para Blazor baseado em JavaScript | A aplicação registra os tipos na toolbox. Os exemplos usam atributos para metadados e serialização. Os editores web também podem receber listas com valor e legenda próprios. [Registro de controle](https://docs.devexpress.com/XtraReports/404446/web-reporting/blazor-reporting/web-report-designer/customization/create-custom-control) · [Enums e propriedades compostas](https://supportcenter.devexpress.com/ticket/details/t1101608/grouping-custom-controls-properties-in-web-report-designer) | Registro explícito pelo host, propriedades herdadas e valores persistidos independentes das legendas. |
| FastReport Online Designer | O SDK registra o componente, a paleta, os valores iniciais e as propriedades. O plugin do navegador e a classe .NET de execução compartilham a identificação do tipo. O plugin entra no build do Designer. [SDK e exemplo oficial](https://www.fast-report.com/blogs/online-designer-custom-components) | Usar uma identidade estável entre autoria, arquivo e execução. Como nosso Designer é Blazor, um editor pode ser distribuído em uma Razor Class Library referenciada pela aplicação. |
| Telerik Reporting | Um vínculo especifica o caminho e a expressão, inclusive em membros aninhados como `Style.Font.Bold`. A documentação indica que o suporte depende da propriedade. [Bindings do Telerik](https://www.telerik.com/products/reporting/documentation/designing-reports/connecting-to-data/expressions/using-expressions/bindings) | Reaproveitar os caminhos tipados do Omni.Report e dar acesso direto a **fx** em cada propriedade de autoria. |

### Contrato proposto

```mermaid
flowchart LR
    M[Modelo e atributos] --> P[Descritores e caminhos do Core]
    H[Registro fluente da aplicação] --> E[Registro de editores Blazor]
    P --> G[Linha da grade com valor e fx]
    E --> G
    G --> C[Comando de edição reversível]
    C --> R[Definição do relatório]
    F[Code First] --> R
    R --> V[Validador por fase e paginação]
    R <--> S[REPX e REPJSON]
```

1. **Descritores e valores.** Usar o tipo concreto registrado e seus membros herdados. Descobrir as propriedades públicas de autoria por convenção, respeitar `Browsable`, `Category`, `DisplayName`, `Description` e `DefaultValue`, e aproveitar o `PropertyGridAttribute` existente para ordem, editor, agrupamento e dicas. O host pode complementar ou sobrescrever metadados via configuração fluente, inclusive para um tipo que não controla. Manter um único caminho canônico e a fase de avaliação no Core. O cache precisa respeitar a configuração do host.
2. **Editores substituíveis.** Resolver, nesta ordem, uma configuração do host para a propriedade, a indicação explícita por atributo, o registro para o tipo e a convenção padrão. Um identificador explicitamente configurado e desconhecido deve produzir um diagnóstico identificável. A linha da grade controla expressão, remoção de vínculo, restauração do valor inicial, validação e histórico. O editor Blazor recebe o valor tipado, o contexto e o comando de alteração. Assim, um calendário criado em outra biblioteca recebe **fx** e desfazer/refazer automaticamente.
3. **Opções e compostos.** Fornecer descrições localizáveis de enum por `Display` ou `Description`, com fallback para o nome. Persistir o valor estável. Aceitar um provedor de opções que entregue pares valor/legenda, suporte listas dependentes de outras propriedades e indique se a lista é fechada ou apenas sugere valores. Expandir objetos compostos em membros. Ao editar um caminho cujo pai é nulo, criar o composto pelo valor inicial ou fábrica registrada. A ação **Todos os lados** deve ser explícita. Para fórmulas simultâneas no pai e num descendente, apresentar o conflito de caminhos e preservar a fórmula existente até a decisão do autor.
4. **Componente de relatório externo.** Registrar identidade persistente, tipo de modelo, fábrica com valores iniciais, metadados da toolbox e integração de medição/desenho. O Designer mantém o tipo concreto ao selecionar, copiar, colar e reabrir. Quando o componente produz primitivas existentes, Viewer e PDF podem reutilizar o mesmo desenho. Os formatos estruturados podem precisar de um adaptador próprio, conforme a semântica do conteúdo. Registrar no host a implementação disponível para cada tipo de arquivo. O relatório armazena a identidade do componente e seus valores.

### Editores incluídos na distribuição

| Tipo ou configuração | Comportamento inicial |
|---|---|
| Texto, inteiro, decimal e demais numéricos | Texto simples ou multilinha, numérico tipado, cultura de edição e limites declarados. Preservar a precisão de `decimal`. |
| `bool`, `bool?` | Caixa de seleção; terceiro estado para valor ausente ou herdado quando aplicável. |
| `enum`, `enum?`, `[Flags]` | Combo com legenda localizada; opção vazia para anuláveis e seleção múltipla para flags. |
| `DateOnly`, `TimeOnly`, `DateTime`, `DateTimeOffset` | Calendário, hora ou combinação; preservar o deslocamento quando o tipo o contém. |
| Cor, `Unit`, fonte, borda, preenchimento interno | Editores próprios e acesso aos membros independentes dos compostos. |
| Listas, dicionários e referências a campos, fontes ou estilos | Editor de coleção ou seletor contextual. Preservar chaves, ordem e tipos dos valores. |

### Ordem de entrega e critérios de aceite

| Entrega | Comprovação |
|---|---|
| A · Registro de editores e linha comum | Uma aplicação usando os pacotes substitui apenas o calendário de uma propriedade. Outra propriedade do mesmo tipo conserva o calendário padrão. Validar teclado, en/pt-BR, valor nulo, **fx**, desfazer/refazer e restauração do literal. |
| B · Compostos, opções e migração dos controles nativos | Alterar somente o topo de uma borda assimétrica; selecionar um enum por sua descrição; trocar a fonte e atualizar a lista de campos. Registrar a edição especializada de grupos e medidas do Tablix como seção própria e migrar os blocos específicos de imagem e códigos. Reabrir o mesmo relatório e conferir os valores. |
| C · Componente externo de ponta a ponta | Exemplo em biblioteca separada, consumindo somente APIs públicas. Inserir um selo de vencimento pelo Designer e pelo Code First, editar data, enum, booleano e borda, vincular uma propriedade por expressão, salvar e reabrir REPX e REPJSON. Conferir a mesma data, borda e posição na prévia e no PDF. Ao abrir sem a extensão, identificar o tipo ausente e evitar conversão silenciosa para outro elemento. |

As etapas A, B e C foram implementadas. O exemplo 29 exercita a extensão de ponta a ponta.

---

## Histórico do desenho e das entregas anteriores

> Status: **proposta para revisão** · Autor: análise multi-agente · Alvo: `Reporting.Designer.Blazor`
>
> Objetivo: ao criar um elemento que **herda** de um existente, ele deve **automaticamente** ganhar
> as propriedades (e os editores) do pai, mais as próprias, com o **editor certo por tipo** — sem
> escrever lógica nova de UI (`@if (Kind == X)`, `HasTextContent`, …) a cada propriedade/elemento.

## 1. Problema — como é hoje e por que dói

O `PropertyGrid.razor` é uma **união discriminada** sobre `DesignerElementKind`: cada elemento tem um
bloco `@if (Element.Kind == X)` com editores escritos à mão, e seções compartilhadas são gateadas por
helpers como `HasTextContent(Element)`.

**Custo de adicionar UMA propriedade nova** — ~6 pontos acoplados:

| # | Arquivo | O que muda |
|---|---|---|
| 1 | `Reporting.Core/Elements/*.cs` | o campo no record de domínio |
| 2 | `ViewModels/ElementViewModel.cs` | backing field + getter/setter no VM |
| 3 | `ElementViewModel.ToElement()` | branch por kind que emite o campo |
| 4 | `ElementViewModel.FromElement()` | branch que lê o campo de volta |
| 5 | `ElementViewModel.Clone()` | cópia campo-a-campo |
| 6 | `Components/PropertyGrid.razor` | o editor + o gate de visibilidade |

(+ os 4 switches de serialização `.repx`/`.repjson` quando o campo precisa persistir — ver §10.)

### Insight estrutural decisivo

A **maior parte das props de aparência** (Font, ForeColor, BackgroundColor, Border, Padding, Horizontal/
VerticalAlignment, WordWrap, Format) **não fica no record do elemento** — fica no record `Style`
(`Reporting.Core/Styling/Style.cs`) anexado em `ReportElement.Style`. Ou seja, a "herança de
aparência" **já existe de fato** via `Style`; o gate `HasTextContent` apenas a **esconde
artificialmente** das formas (Rectangle/Ellipse). O bug recente — *o `FillColor` de um Rectangle não
era editável no Designer* — é um **sintoma** desse gate, não um caso isolado.

Outros pontos:
- Todos os records de elemento são `sealed` → **não há herança real entre tipos** hoje. Um
  `RectangleComSombra` exigiria novo `DesignerElementKind`, novas branches em todos os switches e novo
  `@if`, **sem reuso automático** de `FillColor`/`CornerRadius`.
- Os elementos avançados opacos (Tablix/Gauge/DataBar/Sparkline/Map/Indicator) **já** usam um padrão
  mais limpo — `Src<T>()`/`Mutate<T>()` (`ElementViewModel.cs`) que faz `_sourceElement with { Prop =
  value }` direto sobre o record imutável, **sem backing fields**. Isso é meio caminho andado para o
  setter imutável genérico.

## 2. Como as engines maduras resolvem

WinForms/WPF `System.ComponentModel` PropertyGrid, DevExpress XtraReports, Telerik Reporting, e os
inspectors de Unity/Godot convergem na **mesma arquitetura de 3 camadas**:

1. **Metadados na definição da propriedade** — atributos no modelo (`[Category]`, `[DisplayName]`,
   `[Description]`, `[Browsable]`, `[Editor]`/`UITypeEditor`, `[TypeConverter]`) ou registro fluente.
   Os fatos sobre a propriedade vivem **junto da propriedade**, não num switch de UI distante.
2. **Descoberta por reflection que caminha a hierarquia de tipos** — `TypeDescriptor.GetProperties()`
   / `type.GetProperties(BindingFlags.Public | Instance)` já devolve props **declaradas + herdadas da
   base**. É por isso que a herança é "de graça": uma base `TextElement { ForeColor }` faz
   `LabelElement : TextElement` exibir `ForeColor` sem uma linha extra. O resultado é **cacheado por
   tipo** para evitar reflection por render.
3. **Resolução de editor por tipo** — primeiro o `[Editor]` explícito; senão um mapa por tipo da
   propriedade (`bool`→checkbox, enum→dropdown, `Color`→color picker, `double`+`[Range]`→slider,
   `string`→textbox). Um **único** componente genérico itera os descritores e despacha por tipo.

> Nota importante: o **switch discriminativo de serialização** (`RepxWriter`/`Reader`, `ToElement`/
> `FromElement`) **permanece manual** em todas as engines — reflection/codegen não o eliminam porque
> precisam conhecer todos os tipos concretos. Mas deixa de ser um problema de **UI**.

## 3. Opções consideradas

| Opção | Herança automática? | Esforço | Observação |
|---|---|---|---|
| **A — Atributos no modelo + reflection cacheada + setter `with` por Expression Tree** | ✅ de graça | **baixo** | **Recomendada** |
| B — Source generator (metadados + setters em build-time) | ✅ em compile-time | médio | Evolução futura; peso de Roslyn desnecessário p/ ~18 tipos |
| C — Fluent builder type-safe (registro explícito) | ❌ precisa `.Inherit<T>()` manual | médio | Mata justamente o objetivo (herança automática) |

### Opção A — detalhe
Atributos `[PropertyGrid(Category, Order, Editor, Description, Nested)]` nos records de
`Reporting.Core` (elemento **e** `Style`). Um `PropertyGridDescriptorService` faz `GetProperties()`
caminhando a hierarquia, agrupa por `Category`, infere o editor pelo tipo, e gera um
`Func<ReportElement, object?, ReportElement>` via **Expression Tree** (cacheado) que executa
`record with { Prop = value }`. Um `PropertyGridGenericSection.razor` itera os descritores e despacha
por tipo de editor. **Convive com as seções hand-coded** como fallback por kind.
- **Prós:** herança 100% automática (alinhado a WinForms/DevExpress/Unity); metadado no model =
  single source of truth (mesmo lugar que a serialização já consulta → paridade preservada); reusa o
  `record with {}` já provado em `Mutate<T>`; cache por tipo zera o custo de reflection.
- **Contras:** Expression Tree para setter de record `init-only` é não-trivial (testar imutabilidade);
  props de aparência no `Style` aninhado exigem 1 nível de recursão (`[Nested]`); `EquatableArray<T>`
  (séries, conditional formats) exige componente de lista custom.

### Opção B — source generator
Mesmos atributos, mas um Roslyn generator emite tabelas de descritores + setters fortemente tipados em
compile-time (zero reflection em runtime, type-safe, rename quebra o build). **Contra:** infra de
generator é peso novo e overkill para ~18 kinds; o payoff de performance só importa com 100+ tipos.
**É a evolução natural da Opção A** quando/se o volume crescer.

### Opção C — fluent builder
`PropertyGridBuilder<TElement>.Property(e => e.Expression, p => p.Category("Data").Editor<TextArea>())`,
herança via `.Inherit<TBase>()`. **Contra decisivo:** a herança **não** é automática — exige
`.Inherit<T>()` manual em cada tipo, contrariando o objetivo central; e o metadado fica na camada
Designer, separado do model (risco de dessincronizar).

## 4. Decisão: **Opção A**

É a **única** opção em que a herança é **realmente automática** (o objetivo do pedido): basta a
reflection caminhar a hierarquia de records. Coloca o metadado no **mesmo lugar que a serialização já
consulta** (single source of truth, paridade `.repx`/`.repjson` preservada) e **reusa o padrão `record
with {}`** já provado em `Mutate<T>`, então o atrito conceitual é mínimo. A reflection **cacheada por
tipo** neutraliza o custo de performance — único trunfo real de B/C neste volume. B fica como evolução
futura; C sacrifica a herança automática que motivou o trabalho.

## 5. Sketch concreto

**1) Atributo no model** (`src/Reporting.Core/Metadata/PropertyGridAttribute.cs`):
```csharp
[AttributeUsage(AttributeTargets.Property)]
public sealed class PropertyGridAttribute : Attribute
{
    public string? Category { get; init; }
    public int Order { get; init; }
    public string? Editor { get; init; }       // sobrescreve a inferência por tipo
    public string? Description { get; init; }
    public bool Nested { get; init; }           // recursa nos descritores de um record aninhado (Style)
}
```

**2) Hierarquia de records para a herança** (resolve o bug do `FillColor` e habilita derivados):
```csharp
public abstract record ShapeElement : ReportElement
{
    [PropertyGrid(Category = "Forma", Order = 1, Editor = "color-picker")]
    public Color? FillColor { get; init; }
}
public sealed record RectangleElement : ShapeElement
{
    [PropertyGrid(Category = "Forma", Order = 2, Editor = "unit-spinner")]
    public Unit CornerRadius { get; init; } = Unit.Zero;
}
public sealed record EllipseElement : ShapeElement { }  // ganha FillColor de graça
```
E em `ReportElement.Style` marcar `[PropertyGrid(Category = "Appearance", Nested = true)]` para puxar
os descritores de `Style` (Font/ForeColor/BackgroundColor/Border/Padding/Align) para **qualquer** elemento —
**matando o gate `HasTextContent`**.

**3) Resolver de editor por tipo + descritor com setter imutável**
(`Designer.Blazor/Services/PropertyGridDescriptorService.cs`):
```csharp
sealed record PropDescriptor(
    string Name, Type Type, string Editor, string? Category, int Order,
    Func<object, object?> Get,
    Func<ReportElement, object?, ReportElement> Set);

static string InferEditor(Type t) => t switch
{
    _ when t == typeof(bool)                                            => "toggle",
    _ when t.IsEnum                                                     => "enum",
    _ when t == typeof(Color) || t == typeof(Color?)                    => "color-picker",
    _ when t == typeof(Unit)                                            => "unit-spinner",
    _ when t.IsGenericType
        && t.GetGenericTypeDefinition() == typeof(EquatableArray<>)     => "list",
    _                                                                   => "text",
};
// Setter imutável genérico via Expression Tree, cacheado por (Type, prop):
//   monta `elem => (ReportElement)(elem with { Prop = (TProp)value })`
//   usando o método <Clone>$ do record + MemberInit. Mesma semântica de Mutate<T>.
// GetSections(element):
//   element.GetType().GetProperties()        // já inclui herdadas
//     .Where(p => tem [PropertyGrid])
//     .Concat(descritores virtuais do Style se [Nested])
//     .GroupBy(Category).OrderBy(Order);
```

**4) Componente genérico** (`Designer.Blazor/Components/PropertyGridGenericSection.razor`) faz
`@switch (prop.Editor)`: `"toggle"`→checkbox; `"enum"`→`<select>` com `Enum.GetValues`;
`"color-picker"`→`<ColorPickerEditor/>` (reusa o bloco de cor atual do PropertyGrid); `"unit-spinner"`→
`<input type=number step=0.1>` + "mm"; `"list"`→componente de lista dedicado; default→`<input
type=text>`. Cada `onchange` chama `prop.Set` sobre o record e re-materializa o VM.

## 6. O fluxo que você pediu — novo elemento herdado ganha tudo

Cenário: criar um `RoundedShadowRectangle` que herda de `RectangleElement` e adiciona `ShadowColor`.

```csharp
public sealed record RoundedShadowRectangle : RectangleElement
{
    [PropertyGrid(Category = "Forma", Order = 3, Editor = "color-picker")]
    public Color? ShadowColor { get; init; }
}
```

**Pronto.** O PropertyGrid já mostra:
- `FillColor` (herdado de `ShapeElement`),
- `CornerRadius` (herdado de `RectangleElement`),
- `ShadowColor` (próprio),
- **+ toda a seção Appearance** (vinda do `Style` aninhado),
- **+ Layout/Bounds** (da base `ReportElement`),

…**sem tocar `PropertyGrid.razor`, sem backing field, sem branch de editor, sem `@if`**, com o editor
escolhido pelo **tipo** de cada prop (`Color?` → color-picker), e **fx** (expressão) em cada prop marcada
`Bindable`.

> **Validado por teste** (`PropertyGridDescriptorsTests.A_derived_element_inherits_the_base_editors_plus_its_own`):
> um record derivado ganha os descritores `[PropertyGrid]` do pai **+** os próprios, com editor inferido
> pelo tipo, e o setter imutável (`<Clone>$`) funciona até numa prop **herdada**.

**Ressalva (`sealed`):** os records de elemento em produção são `sealed` hoje, então derivar de fato exige
**remover o `sealed`** da base (ex.: `RectangleElement`). Feito isso, o PropertyGrid dá os editores
herdados automaticamente. Suporte **completo** ao novo tipo (serialização + render) é um passo à parte
(os switches por tipo concreto tratariam o derivado como a base) — é o tópico de **extensibilidade de
componentes**, distinto desta questão de *propriedades*.

O **único** trabalho manual restante para a parte de propriedades é a **paridade de serialização** (§10) —
inerente ao formato de arquivo e que nenhuma engine elimina, mas que deixou de ser um problema de UI.

## 7. Migração incremental (sem big-bang) — **ENTREGUE**

> Status: a Opção A foi implementada e **a remoção do `HasTextContent` está completa**. Abaixo, o que
> foi entregue (PRs reais) — mais do que o plano original, pois também incluiu o **expression-binding
> por propriedade** (botão `fx`, ver §11), que o pedido pediu em paralelo.

| Fase | PR | Escopo entregue |
|---|---|---|
| **0 — Infra** | #34 | `PropertyGridAttribute` + `PropertyGridDescriptors` (reflection + cache + setter imutável via `<Clone>$`) + testes |
| **A — Expression-binding** | #35/#36 | `ReportElement.PropertyExpressions` (qualquer prop por expressão, render + serialização + code-first `.Bind`); metadado `Bindable`; o VM passa a preservar `PropertyExpressions` (fix de perda) |
| **1 — Editor genérico + fx** | #37 | `PropertyGridMetaSection.razor` (editor por tipo + toggle `fx`); substitui as seções hand-coded de `Line`/`Forma`; bridge `ApplyMetaSet`/`LoadFrom` no VM |
| **2a — Flattening `[Nested]`** | #38 | O serviço achata um record aninhado (`Style.X`) com path pontilhado + setter encadeado imutável |
| **2b — Aparência/Borda → metadados, sem `HasTextContent`** | #39/#40/#41 | Marcador `[TextStyled]` (herdável); `Style` anotado (fonte/cor/alinhamento/borda/padding) com editores ricos **portados**; seções Appearance + Border&Padding hand-coded removidas; **`HasTextContent` eliminado** (gate da Data via `Element.IsTextStyled`) |
| **Polimento** | #42 | Meta-grid agrupado por categoria (cabeçalhos "Aparência"/"Borda"/"Forma"/"Linha") |

**Resultado:** nenhuma seção do PropertyGrid depende mais de kind-list hardcoded; aparência, borda e o
gate de texto vêm todos dos metadados (`[PropertyGrid]` + `[TextStyled]`), respeitando herança e o tipo
da propriedade, com `fx` (expressão) em qualquer propriedade bindável. A seção "Data" (conteúdo
primário texto/expressão + Monaco fx + preset de formato) permanece dedicada, mas com visibilidade
metadata-driven. **Pendências conhecidas (fora do escopo):** migrar a seção Data para metadados;
preservar a semântica "inherit" (null) de `ForeColor`/`Font` no VM (o designer materializa Black/Arial
hoje — pré-existente).

## 8. Riscos e mitigações

1. **Setter de record `init-only`/`required` via Expression Tree** — usar o método `<Clone>$` do
   compilador ou um hook `IWith` por tipo. *Mitigação:* testes de imutabilidade no CI (o `with` não
   muta o original); fallback para a Opção B (source generator) se a árvore ficar frágil.
2. **Props de aparência no `Style` aninhado** — exigem descritores "virtuais" (1 nível de recursão por
   `[Nested]`) cujo setter faz `elem with { Style = elem.Style with { Prop = v } }`. Adiciona
   complexidade ao gerador de setter.
3. **Introduzir bases intermediárias (`ShapeElement`)** muda a hierarquia de records que a
   serialização consulta — rodar a suíte de round-trip `.repx`/`.repjson` antes do merge (ver
   `MEMORY: serializer-parity`; a auditoria trata advisory como erro de build).
4. **`EquatableArray<T>` não covariante** — o descritor precisa de branch `IsGenericType` específico +
   componente de lista. Deixar para o fim para não bloquear o ganho dos tipos triviais.
5. **`required string Expression` em `TextBoxElement`** impede `new T()` vazio — usar a factory
   `CreateDefault` por tipo (já existe `CreateDefaultAdvanced` em `ElementViewModel.cs`).

## 9. Critérios de aceite (quando estiver pronto)

- Uma propriedade nova num elemento **anotado** aparece no PropertyGrid **sem** tocar `.razor`.
- Um elemento que herda de outro **anotado** mostra as props do pai + as próprias automaticamente.
- O editor é escolhido pelo **tipo** (Color→picker, enum→dropdown, bool→toggle, Unit→mm-spinner).
- Round-trip `.repx`/`.repjson` **lossless** preservado (suíte verde).
- `HasTextContent` removido; formas acessam Appearance/Border/Padding.

## 10. O que **não** muda (escopo honesto)

A **paridade de serialização** (`ToElement`/`FromElement` + os 4 switches `.repx`/`.repjson`) continua
**manual** — é inerente ao formato de arquivo e nenhuma engine a elimina (codegen/reflection precisam
conhecer os tipos concretos). O ganho é que ela passa de **6 pontos para ~4**, e **nenhum** deles é de
UI. Uma evolução possível (fora deste escopo) é um registry `Type → handler` que centraliza esses 4
switches num só lugar — mas isso **não reduz** a paridade, só a concentra.

## 11. Propriedades dirigidas por **expressão** (modelo SSRS `fx`)

> Requisito: *"todas as propriedades poderem ser alteradas via expressions do relatório"* — i.e. qualquer
> propriedade pode ser uma **constante** OU uma **expressão** avaliada por instância/linha, como o botão
> `fx` do SSRS. Isso **complementa** o PropertyGrid de metadados (é onde o `fx` por campo encaixa) e **não**
> impede o code-first/low-level (o valor estático continua sendo o caminho padrão).

### Como as engines resolvem (convergência)

Todas usam uma **coleção lateral** `propriedade → expressão`, avaliada no render, **em vez de embrulhar
cada tipo** num union (`ColorOrExpression`, `UnitOrExpression`… × 50 props — explode o type-system):

| Engine | Armazenamento | UI |
|---|---|---|
| **SSRS / RDL** | cada prop é um `ReportExpression` (prefixo `=` distingue literal de expressão) | botão `fx` por campo |
| **DevExpress XtraReports** | `XRControl.ExpressionBindings` (lista `PropertyName + Expression`); a prop real continua `Color` | diálogo coletor |
| **Telerik Reporting** | `Bindings` com `PropertyPath` aninhado (`"Style.Font.Bold"`) resolvido por reflexão | árvore de props |
| **JasperReports** | cada atributo aceita constante ou `$F{...}` | inline |

**Timing idêntico:** ao renderizar cada instância, avalia a expressão, **coage ao tipo** da propriedade e
**sobrescreve** o valor estático. O OmniReport segue o modelo **DevExpress/Telerik** (coleção lateral +
`PropertyPath` aninhado + reflexão) — viabilizado pelos records imutáveis + o setter por `<Clone>$`.

### Design adotado — **Fase A entregue** (núcleo, sem UI)

- **Modelo:** `ReportElement.PropertyExpressions : EquatableDictionary<string,string>` (path → expressão).
  Reusa o tipo que **já** round-trippa (provado por `SubreportElement.ParameterBindings`). O valor estático
  permanece como **fallback**. A chave `Visible` controla a visibilidade. As regras de formatação condicional são aplicadas em seguida.
- **Render:** `BandRenderer` aplica `ApplyPropertyExpressions` no início do loop, **antes** de
  `IsVisible`/`ResolveStyle`, produzindo um elemento efetivo → **zero mudança** nos renderers especializados.
  O `PropertyPathBinder` (`Reporting.Layout/Internal`) navega o path (`"Style.Font.Size"`), clona a cadeia
  de records de baixo p/ cima via `<Clone>$`, coage a folha (`Color.FromHex` / `Unit.FromMm` / `Enum.Parse`
  / `Convert.ChangeType`) e seta. Planos cacheados por `(Type, path)`. **Falha = skip gracioso** (mantém o
  estático), nunca quebra o render.
- **Serialização:** espelha o padrão `ParameterBindings` nos 4 switches (`.repx` `<PropertyExpressions>` /
  `.repjson` `propertyExpressions`), emitido só quando `Count > 0`.
- **Code-first/low-level:** `.Bind("Style.ForeColor", "Fields.Total > 1000 ? '#C00' : '#000'")` no
  `BandContent` — só concatena no dict; o estático (`.Color(...)`, `e.Style with {…}`) é intocado. Os dois
  **convivem no mesmo elemento**.
- **Coerção:** centralizada no binder; tipos de domínio (`Color`, `Unit`, enums) + `Convert.ChangeType`,
  respeitando `Nullable<T>` e a cultura do contexto.

### Autoria no Designer e no Code First

O Core fornece o contrato por meio de `ReportPropertyPath.Find(tipo, caminho)`. Ele identifica o proprietário, o tipo do resultado, o valor inicial e a primeira fase que precisa do resultado. Por exemplo, `Visible` participa da medição, enquanto `Style.BackgroundColor` pode esperar pelo desenho. O atributo `DrawingProperty` declara essa diferença e evita executar uma fórmula de cor só para medir uma caixa.

Os descritores do Designer usam o tipo e os atributos para escolher o editor, localizar a categoria e o rótulo e mostrar **fx**. O valor restaurado vem de uma instância nova do tipo concreto. Isso preserva os padrões de cada família e permite limpar uma cor local para voltar ao estilo herdado.

O Code First valida o caminho antes de registrar o vínculo. A geometria usa `Bounds.X`, `Bounds.Y`, `Bounds.Width` e `Bounds.Height`. Para uma faixa, use `.Band.Visible(...)` e `.Band.BackgroundColor(...)`. O escopo explícito continua válido depois de adicionar um elemento. [Exemplo de banda zebrada](user-guide.md#fundo-e-visibilidade-de-uma-banda)
