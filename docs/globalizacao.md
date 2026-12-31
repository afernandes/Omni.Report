# Globalização do conteúdo do relatório

A globalização permite emitir o mesmo modelo em idiomas diferentes. A aplicação escolhe o idioma do conteúdo em cada execução. O Designer mantém os textos originais na área de autoria. Os menus continuam seguindo a [localização da interface](localizacao.md).

## Emitir uma fatura por Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Globalization;

var invoice = ReportBuilder.Create("Invoice")
    .Language("pt-BR")
    .Parameters(p => p.Add<decimal>("Amount", "Price", 1234.50m))
    .Translate("pt", "title.Text", "Invoice", "Fatura")
    .Translate("pt", "Parameters.Amount.Prompt", "Price", "Preço")
    .Translate("pt", "total.Expression", "Amount {Parameters.Amount:C2}",
        "Valor {Parameters.Amount:C2}")
    .Detail(d => d.Height(18)
        .Label("Invoice").Id("title").At(0, 0).Size(80, 7)
        .Text("Amount {Parameters.Amount:C2}").Id("total").At(0, 8).Size(80, 8))
    .Build();

var language = new ReportLanguage("pt-BR", "en-US");
var localized = await invoice.WithLanguage(language).PaginateAsync();
var original = await invoice.PaginateAsync();
```

A primeira execução procura textos em `pt-BR` e depois em `pt`. Exibe “Fatura” e usa separadores numéricos dos EUA com o símbolo R$ da cultura de origem. A segunda conserva “Invoice” e a formatação brasileira. O modelo, os valores e a cultura da thread permanecem intactos.

- `Language("pt-BR")` define a cultura do modelo e mantém a semântica de Language do RDL. Sem cultura declarada o motor usa pt-BR.
- O segundo argumento de `ReportLanguage` é opcional. Sem ele, a formatação segue a definição. Para escolher um símbolo explicitamente use `new ReportLanguage("en", "en-US") { CurrencySymbol = "BRL" }`. A alteração é visual, sem conversão cambial.
- Na API de paginação defina `PaginationRequest.Language`. Para inspecionar o conteúdo antes de emitir, use `invoice.Definition.Localize(language)` com `using Reporting.Layout;`. Salve a definição original no arquivo `.omnireport`. Aplicar a projeção duas vezes pode sinalizar traduções desatualizadas.

## Escolher as chaves

| Propriedade | Chave de exemplo | Regra |
|---|---|---|
| Rótulo | `title.Text` | Texto literal associado ao ID persistente. |
| Caixa de texto simples com marcadores | `total.Expression` | Preserve cada marcador inteiro, inclusive formato e repetições. Pode mudar a ordem. |
| Título de parâmetro | `Parameters.Amount.Prompt` | `ReportParameter.PromptKey` permite uma chave semântica. O editor mantém a chave anterior ao renomear. |
| Detalhe vazio | `Detail.NoRowsMessage` | Mensagem literal. |
| Subdetalhe vazio com marcadores | `SubDetails.Items.NoRowsMessage` | Use o nome do subdetalhe e as mesmas regras de marcadores. |

Use IDs únicos e estáveis. O motor percorre bandas, grupos, retângulos e conteúdo das células do Tablix. A chave acompanha o ID do conteúdo mesmo ao mover a célula. Uma cópia com novo ID precisa de tradução própria. Expressões executáveis isoladas, scripts e texto rico ficam fora dessa substituição. Por exemplo, trocar `{Parameters.Amount:C2}` por `{Parameters.Amount:N2}` invalida a tradução. O motor resolve os textos antes da medição e da paginação. Para acomodar textos maiores, configure quebra automática e crescimento do controle e da banda.

## Integrar ao Designer e ao Omni Localization

Passe a opção ao componente que já abre o modelo com o catálogo.

```razor
<ReportDesigner InitialState="_state" ContentLanguage="_language" />
```

A prévia, o diálogo de parâmetros e as saídas geradas a partir da prévia usam o idioma solicitado. O catálogo acompanha o modelo no formato nativo. O idioma da prévia é uma escolha temporária por guia. A opção Original usa os textos do modelo e a opção Padrão, quando disponível, restaura a configuração do host.

## Traduzir no Designer

1. Abra **Relatório → Globalização…**. Também é possível buscar o comando com Ctrl+K ou selecionar um rótulo e usar o botão **Traduzir propriedade** no painel de propriedades.
2. Digite um código de cultura, como `en-US`, e escolha **Adicionar idioma**. Para reservar um idioma vazio pelo Code First, use `.TranslationLanguage("en-US")`. O formato nativo conserva os idiomas ainda sem tradução.
3. Busque por texto, chave ou tradução. Selecione uma propriedade à esquerda e edite a tradução à direita. **Copiar original** preserva os marcadores para facilitar a edição. Um marcador removido, repetido ou com formato alterado bloqueia **Aplicar**.
4. Em campos literais, **Deixar em branco** grava uma tradução vazia. **Usar padrão** remove a entrada e volta à busca por cultura. Ao mudar o original, compare com o texto anterior e use **Marcar como revisada** somente se a tradução continuar correta.
5. A cobertura conta apenas traduções válidas para o idioma selecionado e as chaves descobertas no modelo. Traduções herdadas e do host ficam fora do percentual. Filtre as pendentes, desatualizadas ou inválidas para revisar.
6. **Aplicar** registra o lote no histórico do documento. Ctrl+Z desfaz e Ctrl+Y refaz. **Cancelar** descarta o rascunho. A lixeira pede confirmação antes de retirar um idioma e suas traduções do rascunho.
7. Abra a prévia e escolha o idioma na barra superior. O Designer pagina novamente. Salve em `.omnireport` para compartilhar o modelo com o catálogo.

### Componentes externos

Para participar da descoberta e da emissão, um componente externo pode implementar `Reporting.Components.ILocalizableReportComponent`. Em um componente do tipo record com uma propriedade literal `Caption`, implemente o método assim.

```csharp
public ReportElement Localize(Func<string, string, string> resolve) =>
    this with { Caption = resolve(nameof(Caption), Caption) };
```

O motor acrescenta o ID à chave. Retorne uma cópia e mantenha a resolução sem efeitos colaterais, pois o Designer também a usa para descobrir os textos. Use `definition.DiscoverMessages()` para listar os mesmos itens pelo código. O Canvas pode reutilizar o catálogo por meio de `language.Bind(definition.Translations)` ou receber diretamente uma coleção de traduções da aplicação.

Para usar recursos da aplicação, injete um `IOmniLocalizer<TResource>` do Omni Localization. No exemplo, `InvoiceResource` é a classe de recursos registrada pelo host.

```csharp
using Omni.Localization;
using Reporting.Globalization;
using Reporting.Localization;

static ReportLanguage CreateLanguage(IOmniLocalizer<InvoiceResource> resources) =>
    new("pt-BR")
    {
        Lookup = ReportTranslationLookup.From(resources),
        Diagnostic = (key, culture, issue) => Console.WriteLine($"{culture} {key} {issue}")
    };
```

A busca consulta primeiro o host e depois o catálogo incorporado para a cultura exata. Repete a sequência para cada cultura-pai e por fim usa o original. O adaptador ignora respostas de outras culturas para preservar essa ordem. Em um provedor próprio, devolva `null` para ausência e `""` para um literal intencionalmente vazio. Um modelo com campos obrigatórios continua exigindo seus marcadores.

O diagnóstico identifica ausência (`Missing`), original alterado (`Outdated`) ou marcadores inválidos (`Invalid`). A comparação com o original vale para o catálogo incorporado. A aplicação é responsável pela revisão de seus recursos externos. Pares duplicados de idioma e chave são rejeitados. Não há cache global. Vincule o provedor ao cliente da execução e descarte o escopo ao terminar.

## Desenhar no Canvas Low Level

O Canvas utiliza os contratos de `Reporting.Globalization` sem depender do Core ou do Blazor. Resolva uma vez por documento e reutilize o catálogo em todas as páginas.

```csharp
var messages = new ReportLanguage("pt-BR", "pt-BR")
    .Bind([new("pt", "order", "Order", "Pedido")]);

recorder.DrawPage(PageSetup.A4Portrait, page =>
{
    page.Text(messages, "order", "Order", text => text.Size(50, 10));
    page.Text(messages.Format(1234.50m, "C2"), text => text.At(0, 12).Size(50, 10));
});
```

Para desenho direto, obtenha `messages.Text("order", "Order")` antes de medir e desenhar pelo `page.Context`. O Canvas mantém as coordenadas escolhidas pela aplicação. Um arquivo `.repdoc` guarda a via já desenhada. Para trocar o idioma, gere outra via a partir do modelo ou do desenho original.

## Mensagens em expressões, Lua e C# — P3.6D.1 e D.2

Uma mensagem nomeada tem uma chave estável, um texto original e traduções opcionais. A propriedade do componente continua com uma única expressão. O tradutor pode alterar a ordem dos argumentos sem escrever código.

### Experimente no Designer

Abra o exemplo **41 · Localized orders** em `/designer`. A prévia mostra uma coluna por forma de chamada. Selecione `pt` ou `es` e compare as três colunas. Volte ao Designer, selecione uma das caixas de texto, pressione F8 e use **Testar**. No segundo registro, com `es`, as três chamadas produzem “R$ 1.234,75 · Pedido B200”.

1. Acesse **Relatório → Globalização… → Nova mensagem**. Informe a chave `order.summary` e o original `Order {0} · {1:C2}`. No exemplo 41 a chave já existe, então use **Editar mensagem**.
2. Adicione o idioma desejado. Em português use `Pedido {0} · {1:C2}` e em espanhol use `{1:C2} · Pedido {0}`. Confirme em **Aplicar**.
3. No editor de expressões, procure a chave em **Mensagens do relatório**. Substitua os argumentos sugeridos `arg0` e `arg1` pelos campos que contêm o número e o total.
4. Salve em `.omnireport` para preservar os originais e as traduções. Revise as traduções sinalizadas ao alterar o texto de origem.

| Expressão | Resultado |
|---|---|
| `Tr('order.summary', Fields.Number, Fields.Total)` | Resolve a mensagem e formata os argumentos. |
| `ReportLanguage()` | Retorna o idioma solicitado. Na opção Original retorna uma cadeia vazia. |
| `ReportCulture()` | Retorna a cultura de formatação, por exemplo `pt-BR`. |

A numeração começa em zero. Preserve os índices, os formatos e a quantidade de ocorrências de cada marcador. Use `{{` e `}}` para chaves literais. São aceitos argumentos de 0 a 63, formatos numéricos como `C2` e `N2` e padrões de data como `dd/MM/yyyy`. Não use expressões dentro de uma tradução. Valores fornecidos à função entram como dados e não voltam ao avaliador. Uma tradução incompatível é descartada. Sem tradução válida, vale o original. Sem uma declaração ou recurso aplicável, a chave literal é a última alternativa.

### Code First e função registrada em C#

```csharp
using Reporting.CodeFirst;
using Reporting.Globalization;

var report = ReportBuilder.Create("Orders")
    .Language("pt-BR")
    .Message("order.summary", "Order {0} · {1:C2}")
    .Translate("es", "order.summary", "Order {0} · {1:C2}", "{1:C2} · Pedido {0}")
    .UseFunctions(functions => functions.Register("OrderSummary",
        (ReportMessages messages, string number, decimal total) =>
            messages.Tr("order.summary", number, total)))
    .DataSource("Orders", new[] { new { Number = "B200", Total = 1234.75m } })
    .DetailDataSet("Orders")
    .Detail(row => row.Height(16)
        .Text("Tr('order.summary', Fields.Number, Fields.Total)").Bounds(0, 0, 90, 7)
        .Text("Code.OrderSummary(Fields.Number, Fields.Total)").Bounds(0, 8, 90, 7))
    .Build();

var result = await report.WithLanguage(new ReportLanguage("es-MX")).PaginateAsync();
```

O motor injeta `ReportMessages` quando é o primeiro parâmetro da função registrada. A assinatura apresentada ao autor inclui somente os argumentos do relatório. Use `messages.Language` e `messages.Culture.Name` para consultar as duas escolhas. O registro fica na aplicação. Abrir o arquivo em outro host requer registrar a função nesse host. Essa API não habilita a compilação de C# incorporado por Roslyn.

### Lua no processo isolado

```lua
function LuaSummary(number, total)
    return Tr("order.summary", number, total)
end

function LanguageInfo()
    return Report.Language .. " / " .. Report.Culture
end
```

Chame `Code.LuaSummary(Fields.Number, Fields.Total)` na expressão. A aplicação mantém a responsabilidade de autorizar a execução. A cada execução, o processo recebe um catálogo limitado às mensagens nomeadas declaradas e já resolvidas. Um recurso externo só fica disponível no Lua se a chave estiver declarada no documento. Não são enviados o serviço de localização, os objetos de dados ou o catálogo de outras culturas. Cada chamada recria as variáveis globais do script.

Para executar o exemplo 41 por código, use o pacote do provedor Lua e disponibilize o executável do worker com seus arquivos de runtime no caminho indicado.

```csharp
using Reporting.Expressions.Lua;
using Reporting.Globalization;
using Reporting.Samples.CodeFirst.Reports;

var sample = Sample41_LocalizedOrders.Build();
var host = new LuaReportScriptExecution(
    Path.Combine(AppContext.BaseDirectory, "Reporting.Expressions.Lua.Worker.dll"),
    definition => definition == sample.Definition);
var pages = await sample.WithScripts(host)
    .WithLanguage(new ReportLanguage("pt-BR"))
    .PaginateAsync();
```

Ao criar `PaginationRequest` diretamente, use `ScriptRun` com uma execução aberta pelo host, descartada após a paginação. O delegado simples `ReportScriptResolver` continua disponível para funções sem contexto. O transporte Lua aceita escalares e usa números de precisão dupla. Faça cálculos monetários em C# com `decimal`. Para preservar formatos ou precisões que o Lua não representa, passe o valor já formatado e use um marcador sem especificador numérico.

### Canvas Low Level

```csharp
var language = new ReportLanguage("es-MX", "pt-BR");
var messages = language.Bind(
    [new("es", "order.summary", "Order {0} · {1:C2}", "{1:C2} · Pedido {0}")],
    messages: new Dictionary<string, string> { ["order.summary"] = "Order {0} · {1:C2}" });

recorder.DrawPage(PageSetup.A4Portrait, page =>
    page.Text(messages.Tr("order.summary", "B200", 1234.75m),
        text => text.At(0, 0).Size(90, 8)));
```

Com uma definição existente, `definition.BindMessages(language)` em `Reporting.Layout` reutiliza o catálogo. No desenho direto, use o mesmo texto com `page.Context` para medir e desenhar. O Canvas continua independente do avaliador e dos provedores de script.

Consulte o [plano da P3.6](plano-p3-6-globalizacao.md) para os próximos recursos e critérios de aceite.

## Componentes avançados e exemplo 42

No Designer do projeto Blazor Server, abra **42 · Localized dashboard**. Em **Relatório → Globalização**, pesquise a chave da propriedade, edite a tradução em `pt` e aplique. Em **Prévia**, alterne entre **Original** e **pt**. Abra **Parâmetros**, selecione **Sul** e aplique. O trecho passa a mostrar **Região S**. Ao voltar ao original, aparece **Region S**. A escolha altera a legenda do exemplo. O conjunto de vendas é mantido para facilitar a comparação dos números.

| Componente | Chaves do exemplo | O que permanece igual |
|---|---|---|
| Rich Text | `intro.Paragraphs.0.Runs.0.Value`, `intro.Paragraphs.0.Runs.1.Value` | Tipografia, estilo, ação, endereço do link e expressões. |
| Tablix | `corner.Text`, `matrix.Measures.amount.Title`, `matrix.SubtotalLabel`, `matrix.GrandTotalLabel`, `matrix.NoRowsMessage` | Agrupamentos, expressões e valores das medidas. Preserve `{0}` no subtotal para incluir o nome do grupo. |
| Gráfico | `sales.Title`, `sales.CategoryAxisTitle`, `sales.ValueAxisTitle`, `sales.Series.0.Name` | Dados, valores das categorias, escalas e cores. Os títulos dos eixos aparecem nos gráficos cartesianos. |
| Medidor e indicador | `progress.Title`, `status.Title` | Faixas, ícones e valores. O título opcional ocupa espaço dentro dos limites do componente. |
| Parâmetro | `Parameters.Region.Prompt`, `Parameters.Region.Description`, `Parameters.Region.ValidationMessage`, `Parameters.Region.Values.S.Label` | Nome, tipo, valor e regras de validação. A mensagem é exibida quando falta uma escolha obrigatória. |
| Marca-d’água | `Page.Watermark.Text` e, para marcas nomeadas, `Watermarks.Nome.Text` | Imagem, rotação, camada, regras e expressões. Para texto dinâmico, use `Tr()` na expressão. |
| Mapa do documento | `intro.DocumentMapLabel` | Identificador do marcador e destino de navegação. |

Os índices de parágrafo, trecho e série começam em zero. Ao alterar a ordem, confira as traduções sinalizadas como desatualizadas. Em caixas com `TextRuns` sem parágrafo explícito, a chave começa diretamente com `id.Runs.0.Value`. Use `Literal` para texto fixo, `Template` para frases com marcadores e `Expression` para fórmulas. A tradução de um modelo precisa manter os marcadores e seus formatos.

### Autoria por código

Para reaproveitar traduções ao reconstruir o relatório, atribua identificadores estáveis aos cabeçalhos e às medidas. O exemplo abaixo configura uma matriz no detalhe sem fonte própria.

```csharp
.Detail(detail => detail.Height(48)
    .Tablix(table => table.DataSet("DashboardOrders")
        .Corner("Region", id: "corner")
        .RowGroup("Fields.Region").ColumnGroup("Fields.Month")
        .Measure("Sales", "Fields.Amount", id: "amount")
        .Measure("Orders", "Fields.Amount", TablixAggregation.Count, id: "count"))
    .Id("matrix").Bounds(0, 0, 170, 45))
.Translate("pt", "matrix.Measures.amount.Title", "Sales", "Vendas")
```

Em tabelas simples, use `.Column("Sales", "Fields.Amount", headerId: "salesHeader")` e a chave `salesHeader.Text`. Para listar todas as chaves, use `report.Definition.DiscoverMessages()` com `using Reporting.Layout;`.

Nas listas estáticas, cada rótulo é identificado pelo valor original codificado com `Uri.EscapeDataString`. O valor `A/B` gera o segmento `A%2FB`. Listas consultadas em tempo de execução usam a mesma chave na prévia. O editor não executa consultas para descobrir opções. O host pode fornecer os rótulos via `ReportLanguage.Lookup` e chamar `parameter.OptionLabel(option, messages)` em seu próprio seletor.

### Canvas Low Level

O Canvas recebe os textos já resolvidos antes de gravar os comandos. Use o mesmo catálogo para páginas desenhadas manualmente. O pacote de desenho não precisa conhecer bandas, controles ou consultas.

```csharp
using Reporting.Globalization;
using Reporting.Paper;

var messages = new ReportLanguage("pt-BR").Bind([
    new("pt", "Page.Watermark.Text", "Draft", "Rascunho"),
    new("pt", "sales.Title", "Monthly sales", "Vendas mensais")
]);
var original = new PageWatermark { Text = new("Draft") };
var watermark = original.Localize(messages);
var title = messages.Text("sales.Title", "Monthly sales");
```

Atribua `watermark` ao `Watermark` da página e desenhe `title` com o estilo e as coordenadas desejadas. Para gerar outra língua, repita o desenho com o catálogo correspondente. Um REPDOC preparado conserva a saída já desenhada.

## Intercâmbio de traduções em JSON — P3.6D.4

O catálogo v1 permite enviar os textos para tradução sem compartilhar o modelo inteiro. O arquivo contém idiomas, chaves, originais e traduções. Antes de enviá-lo, confira se os textos e os marcadores podem ser compartilhados. O catálogo é independente do idioma da interface e do formato de definição do relatório.

### Traduzir o exemplo 42 no Designer

1. Em **Relatório → Globalização**, adicione `fr`. Use **Exportar fr** para obter um arquivo com as entradas pendentes. **Exportar todos os idiomas** reúne os idiomas do rascunho em um único arquivo.
2. Abra o JSON em um editor UTF-8. Mantenha `key`, `language` e `original`. Preencha `text` com a tradução e mantenha todos os marcadores, inclusive formatos e repetições.
3. Use **Importar JSON**. A revisão mostra o texto atual e a proposta. Pesquise por chave, idioma ou conteúdo e filtre pelo estado. A seleção em lote abrange todas as páginas do filtro, inclusive as que ainda não estão visíveis.
4. Use **Adicionar ao rascunho**. **Voltar** ou Esc durante a revisão descarta a seleção do arquivo. No editor, **Cancelar** descarta todo o rascunho. **Aplicar** grava as alterações em uma única operação de histórico. Ctrl+Z desfaz a operação e Ctrl+Y a refaz.
5. Em **Prévia**, selecione `fr`. O título do gráfico deve mostrar **Ventes mensuelles**. Salve o relatório em `.omnireport` para persistir as traduções aprovadas.

[Exemplo de arquivo parcial válido para o relatório 42](../samples/Reporting.Samples.CodeFirst/SampleData/translations.fr.json)

```json
{
  "format": "omni-report-translations",
  "version": 1,
  "entries": [
    {
      "language": "fr",
      "key": "sales.Title",
      "original": "Monthly sales",
      "text": "Ventes mensuelles"
    },
    {
      "language": "fr",
      "key": "intro.Paragraphs.0.Runs.1.Value",
      "original": "Region {Parameters.Region}",
      "text": "Région {Parameters.Region}"
    }
  ]
}
```

### Como interpretar a revisão

| Estado | Significado e comportamento |
|---|---|
| Nova tradução | Ainda não existe nesse idioma. Pré-selecionada no Designer. |
| Alterada | Substitui uma tradução local. Exige seleção explícita no Designer. |
| Sem alteração | Já corresponde à tradução existente. |
| Desatualizada | O original mudou. Compare o original do arquivo com o atual e revise a redação antes de reenviar. |
| Órfã | A chave não existe no modelo atual. A importação não cria propriedades ou mensagens. |
| Inválida | A proposta altera os marcadores ou seus formatos. Corrija o arquivo antes de reenviar a tradução. |
| Pendente | `text` é `null`. Mantém a tradução local, se existir. |

Um texto vazio (`""`) é uma tradução intencional quando a propriedade permite. Chaves omitidas permanecem intactas. A exportação conserva o original associado a uma tradução desatualizada para evitar aprová-la automaticamente. São exportadas as chaves presentes no modelo e os textos locais, sem consultar o provedor do host.

O [esquema JSON](../schemas/translations/1.0/catalog.schema.json) descreve a estrutura. A leitura aceita UTF-8 com ou sem BOM e limita cada arquivo a 4 MiB e 20 mil entradas, com até 1.024 unidades UTF-16 por chave e 16.384 por texto. Uma versão desconhecida, campo ausente ou extra, tipo incorreto, cultura inválida ou par idioma/chave duplicado rejeita o arquivo inteiro. Os idiomas são normalizados e as chaves diferenciam maiúsculas de minúsculas. O motor usa as regras de marcadores do relatório local. O arquivo não pode definir novas regras de execução.

### Code First

Com `report` criado por `Sample42_LocalizedDashboard.Build()`, exporte o catálogo e importe o arquivo preenchido pelo tradutor. O argumento de idioma é opcional e permite gerar um catálogo para uma língua ainda ausente.

```csharp
using Reporting.Globalization;
using Reporting.Layout;

var catalog = report.TemplateDefinition.GetTranslationCatalog();
await File.WriteAllBytesAsync("translations.fr.json", catalog.ExportJson("fr"));
await File.WriteAllBytesAsync("translations.all.json", catalog.ExportJson());
```

Após a revisão externa, carregue o arquivo traduzido.

```csharp
var bytes = await File.ReadAllBytesAsync("translations.fr.json");
var review = catalog.ReviewJson(bytes);
foreach (var row in review.Rows)
    Console.WriteLine($"{row.Language} {row.Key} {row.Status}");

var localized = report
    .WithTranslations(bytes, row => row.Status == TranslationStatus.New)
    .WithLanguage(new ReportLanguage("fr"));
var pages = await localized.PaginateAsync();
```

Sem predicado, `WithTranslations`, `ImportTranslations` e `Apply` aceitam todas as traduções novas e alteradas válidas. Para reproduzir a seleção inicial do Designer, use o predicado do exemplo. Para trabalhar diretamente com a definição, use `report.TemplateDefinition.ImportTranslations(bytes, select)`. A operação devolve uma cópia e mantém intactos o relatório e os dados iniciais.

### Canvas Low Level

Declare as chaves que o desenho conhece. Um texto literal usa `TranslationSource`. Para argumentos posicionais use `TranslationSource.Pattern`. O exemplo lê o arquivo parcial acima e aproveita apenas a chave do gráfico. A outra entrada aparece como órfã.

```csharp
using Reporting.Globalization;

var canvas = new TranslationCatalog([
    new TranslationSource("sales.Title", "Monthly sales"),
    TranslationSource.Pattern("order", "Order {0}")
], languages: ["fr"]);
var input = await File.ReadAllBytesAsync("translations.fr.json");
var accepted = canvas.ReviewJson(input).Apply();
var messages = new ReportLanguage("fr").Bind(accepted.Entries);
var title = messages.Text("sales.Title", "Monthly sales");
await File.WriteAllBytesAsync("canvas.fr.json", accepted.ExportJson("fr"));
```

Use `title` diretamente em `page.Context.DrawText` ou em `page.Text`. A API de intercâmbio fica em `Reporting.Drawing` e não adiciona dependências do Designer, do motor de bandas ou de pacotes externos ao Canvas.

## Intercâmbio de traduções pelo Excel — P3.6D.5

Use uma planilha quando o tradutor precisar filtrar os textos, comparar idiomas ou preencher várias traduções de uma vez. A planilha contém os textos do catálogo, inclusive marcadores de campos. Confira o conteúdo antes de compartilhá-la.

### Ativar no Designer

No projeto que hospeda o Designer, referencie `Reporting.Output.Excel` e registre o adaptador antes de construir a aplicação.

```csharp
using Reporting.Output;
using Reporting.Output.Excel;

builder.Services.AddSingleton<ITranslationWorkbook, ExcelTranslationWorkbook>();
```

O registro do exportador de relatórios XLSX é independente. Sem o adaptador, o Designer continua oferecendo JSON. A instalação do Microsoft Excel não é necessária para gerar ou ler os arquivos. O pacote `Reporting.Drawing` continua independente de ClosedXML, Open XML e do motor de bandas.

### Preparar uma tradução no Designer

1. Abra **42 · Localized dashboard** e acesse **Relatório → Globalização**.
2. Adicione `fr`, escolha **Excel (.xlsx)** em **Formato de exportação** e clique em **Exportar fr**. Para trabalhar com vários idiomas, use **Exportar todos os idiomas**.
3. Abra a guia **Translations v1**. A primeira linha e as duas primeiras colunas ficam fixas. Filtre **Status** por **Pending** e edite a coluna **Translation**. Para a chave `sales.Title`, digite `Ventes mensuelles`. Para a chave `intro.Paragraphs.0.Runs.1.Value`, digite `Région {Parameters.Region}`.
4. Salve em XLSX. Em **Importar JSON ou Excel**, selecione o arquivo. A revisão usa o mesmo fluxo do JSON. Compare a tradução atual com a recebida. As novas já vêm selecionadas e as substituições exigem seleção explícita. Os filtros do Excel não limitam a leitura das linhas.
5. Clique em **Adicionar ao rascunho** e depois em **Aplicar**. A importação pode ser desfeita com Ctrl+Z e refeita com Ctrl+Y. Na prévia, escolha `fr` e confira o título. Salve o arquivo `.omnireport` para conservar o catálogo.

### Contrato da planilha v1

Mantenha uma única guia visível chamada `Translations v1`. Os cabeçalhos são invariáveis em todas as culturas e seguem esta ordem.

| Coluna | Uso |
|---|---|
| Language | Código do idioma de destino, como `fr` ou `pt-BR`. |
| Key | Chave persistente da propriedade ou mensagem. |
| Original | Texto de referência na última revisão, incluindo marcadores e formatos. |
| Translation | Texto proposto. Uma célula vazia mantém a tradução local. |
| Status | Indica a situação na exportação. Use `Blank` com a tradução vazia apenas para solicitar um texto intencionalmente vazio. |

A exportação destaca pendências em amarelo, traduções em verde e itens inválidos ou desatualizados em vermelho. A revisão recalcula os estados a partir do catálogo local. Alterar o estado para `Translated` não aprova uma tradução. Se precisar traduzir uma linha já marcada como `Blank`, preencha **Translation** normalmente. Uma chave ausente no arquivo não é excluída do relatório.

Use células de texto, inclusive para valores como `00123`. Fórmulas, números, datas armazenadas como números, booleanos, referências externas e arquivos com macros são recusados. Um marcador inválido bloqueia a linha na revisão. Erros estruturais, pares duplicados de idioma e chave ou idiomas inválidos rejeitam o lote inteiro. A versão atual aceita a estrutura da planilha gerada pelo adaptador, com limite de 4 MiB por arquivo, 32 MiB descompactados, 128 partes, 20 mil linhas de dados e 4.194.304 unidades UTF-16 somadas nas células de dados. Para volumes maiores, exporte um idioma de cada vez.

### Code First

Com `report` criado pelo exemplo 42, exporte uma planilha para o tradutor. Omitir o idioma reúne todos os idiomas existentes.

```csharp
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Output.Excel;

var workbook = new ExcelTranslationWorkbook();
var catalog = report.TemplateDefinition.GetTranslationCatalog();
await File.WriteAllBytesAsync("translations.fr.xlsx", workbook.Export(catalog, "fr"));
await File.WriteAllBytesAsync("translations.all.xlsx", workbook.Export(catalog));
```

Após receber o arquivo, leia e revise as linhas. O exemplo aplica somente traduções novas e preserva o relatório original.

```csharp
var rows = workbook.Read(await File.ReadAllBytesAsync("translations.fr.xlsx"));
var review = catalog.ReviewRows(rows);
foreach (var row in review.Rows)
    Console.WriteLine($"{row.Language} {row.Key} {row.Status}");

var translated = report
    .WithTranslations(rows, row => row.Status == TranslationStatus.New)
    .WithLanguage(new ReportLanguage("fr"));
var pages = await translated.PaginateAsync();
```

Sem predicado, a API aceita todas as traduções novas e alteradas válidas. Para uma definição avulsa, use `definition.ImportTranslations(rows, select)`. O método `Read` lê as células. A validação contra o catálogo, incluindo idiomas, duplicatas e marcadores, ocorre em `ReviewRows` ou na importação pela API do relatório.

### Canvas Low Level

O desenho declara suas próprias chaves. A mesma planilha pode conter outras propriedades que serão classificadas como órfãs nessa execução.

```csharp
var canvas = new TranslationCatalog([
    new TranslationSource("sales.Title", "Monthly sales")
]);
var accepted = canvas.ReviewRows(rows).Apply();
var messages = new ReportLanguage("fr").Bind(accepted.Entries);
var title = messages.Text("sales.Title", "Monthly sales");
await File.WriteAllBytesAsync("canvas.fr.xlsx", workbook.Export(accepted, "fr"));
```

Desenhe `title` com `page.Context.DrawText` ou `page.Text`. Para manter um consumidor mínimo sem dependências de Excel, faça a conversão em outro processo e entregue o resultado de `accepted.ExportJson()` ao consumidor.

### Executar o exemplo completo

Na raiz do repositório, execute

```powershell
dotnet run --project samples/Reporting.Samples.CodeFirst -c Release -- --sample 42 out/translations
```

O [exemplo executável](../samples/Reporting.Samples.CodeFirst/Reports/DashboardTranslationExample.cs) usa o [catálogo francês parcial](../samples/Reporting.Samples.CodeFirst/SampleData/translations.fr.json) para gerar `translations.fr.xlsx` e `translations.all.xlsx`. Em seguida, lê a planilha francesa e produz `dashboard.fr.pdf` e `canvas.fr.pdf`. Os dois PDFs mostram **Ventes mensuelles**. Os demais textos sem tradução continuam no idioma original.

## Idioma no ReportViewer e nas saídas (P3.6E.1 e E.2)

Abra o [exemplo 42](../samples/Reporting.Samples.BlazorServer/Components/Pages/LocalizedDashboardPage.razor.cs)
em `/report/localized-dashboard`. Selecione **português (Brasil)**, execute o relatório e escolha **Sul**.
O valor enviado continua sendo `S`. Alterne entre **Original** e português para conferir
“Region S” e “Região S”. O idioma da barra de ferramentas segue a interface do aplicativo.
A cultura numérica do exemplo continua sendo a do modelo. Para também trocar a formatação,
use `new ReportLanguage("pt-BR", "pt-BR")` na lista de idiomas.

### Code First e modelos do Designer

Crie a fonte uma vez por modelo. Recriar a fonte a cada renderização do componente reinicia a sessão.
O argumento `language` é nulo quando o leitor seleciona **Original**.

~~~csharp
var report = Sample42_LocalizedDashboard.Build();
var source = new ReportViewerSource(report.TemplateDefinition,
    (language, values, token) =>
        (language is null ? report : report.WithLanguage(language))
            .PrepareAsync(values, cancellationToken: token),
    languages: [new ReportLanguage("pt-BR")]);

var options = new ReportViewerOptions { ShowAdditionalExports = true };
~~~

~~~razor
<ReportViewer Source="source" Options="options" />
~~~

Sem lista explícita, a fonte oferece os idiomas incorporados. Para um catálogo do host, forneça
os objetos `ReportLanguage` com seus resolvedores. Use `initialLanguage` para iniciar em outro idioma.
Cada troca refaz a paginação a partir da definição e dos dados, reaplica os parâmetros confirmados e
fixos e volta à primeira página. Se a preparação falhar, a versão anterior continua disponível.
Durante a navegação em detalhes, volte à raiz antes de selecionar outro idioma.

No Designer, selecione o idioma na prévia. Para um modelo aberto pelo aplicativo, passe a definição
original ao mesmo construtor e prepare o documento no callback com as fontes e funções autorizadas
pelo host. Cada chamada deve devolver um novo `PreparedReport`. O Viewer assume sua liberação.

### Canvas Low Level

Acesse `/report/localized-dashboard?canvas=true`. A função de desenho recebe as mensagens do idioma escolhido.

~~~csharp
var catalog = report.TemplateDefinition.GetTranslationCatalog();
var canvas = new ReportViewerSource(catalog, (messages, token) =>
{
    token.ThrowIfCancellationRequested();
    using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
    recorder.DrawPage(PageSetup.A4Portrait, page =>
        page.Text(messages, "sales.Title", "Monthly sales", text => text.At(15, 15).Size(160, 12)));
    return Task.FromResult(recorder.ToRenderedReport());
}, languages: [new ReportLanguage("pt-BR")]);
~~~

O Canvas redesenha ao trocar de idioma. Um documento pronto ou arquivo REPDOC aberto isoladamente
preserva o texto gravado e não exibe o seletor.

### Exportação e impressão

PDF, Excel no modo **Layout do relatório** e impressão usam as páginas ativas. Para disponibilizar
Word, HTML e SVG, registre os exportadores no host e habilite `ShowAdditionalExports`.
O exemplo usa `AddOmniReportExporters()`. O menu **Mais formatos** mostra apenas os formatos adicionais registrados.
O modo de análise do Excel usa a fonte de análise fornecida pelo host. As regras de cada formato
continuam valendo. Por exemplo, a representação de gráficos no Word pode ser uma imagem.
Imprimir pelo navegador requer um leitor PDF integrado. Um driver registrado recebe o documento preparado.

## Interoperabilidade e documentos preparados (P3.6E.3)

O [adaptador RDL opcional](rdl-import.md) troca definições editáveis e preserva o catálogo
para reabertura no OmniReport. O REPDOC conserva a via preparada. Um desenho Canvas não
contém as bandas ou consultas necessárias para reconstruir uma definição RDL.

No Code First, salve o resultado da execução localizada.

```csharp
var localized = report.WithLanguage(new ReportLanguage("pt-BR", "de-DE"));
using var prepared = await localized.PrepareAsync();
RenderedReportFile.SavePackage(prepared, "Invoice.repdoc");

using var reader = RenderedReportFile.OpenPackage("Invoice.repdoc");
var language = reader.Globalization?.Language;
var format = reader.Globalization?.FormatCulture;
```

No Canvas Low Level, use o mesmo contexto para desenhar e fechar a gravação.

```csharp
var messages = new ReportLanguage("pt-BR", "de-DE").Bind(catalog.Entries);
using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
recorder.DrawPage(PageSetup.A4Portrait, page =>
    page.Text(messages, "sales.Title", "Monthly sales", text => text.At(15, 15).Size(160, 12)));
RenderedReportFile.Save(recorder.ToLocalizedReport(messages, "Sales"), "Sales.repdoc");
```

O manifesto v4 aceita o objeto opcional `globalization` com `language` e `formatCulture`.
O primeiro identifica o idioma solicitado, mesmo quando uma tradução usa o idioma pai.
Sem escolha explícita, indica a cultura declarada no modelo ou fica vazio para o texto original
sem idioma declarado. Cultura de formatação vazia significa invariável.
Documentos anteriores sem esse objeto retornam `null`. A abertura valida os identificadores
antes de ler as páginas. O arquivo não armazena o catálogo de traduções nem os resolvedores do host.

O ReportViewer e o exemplo CanvasViewer mostram os identificadores registrados na barra de ferramentas.
Passe o mouse para ver a descrição de cada valor. A interface pode mudar de idioma sem alterar
os textos, a formatação ou a paginação da via gravada.

## Desempenho em relatórios extensos

Declare uma chave estável para cada mensagem e passe os dados do registro como argumentos.
Por exemplo, `Tr('line', Fields.Id)` permite reutilizar o padrão e a tradução em todas as páginas.
O resolvedor deve pertencer ao contexto autorizado daquela execução. Consulte os
[limites, medições e testes de isolamento](desempenho-globalizacao.md).
