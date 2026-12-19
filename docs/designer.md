# Designer Blazor

O designer visual é distribuído como **Razor Class Library** (`Reporting.Designer.Blazor`)
e pode ser embedded em qualquer Blazor Web App ou MAUI Blazor Hybrid. O visual segue o
design system **Print Studio** (paleta ferrugem `#C2410C`, IBM Plex Sans/Mono, Bootstrap
5.3.3, ícones Lucide).

## Cores e preenchimentos

Veja [como escolher cores, aplicar gradientes e configurar paletas](designer-cores.md).

## Fontes

Veja [como escolher, registrar e validar fontes](designer-fontes.md) no Designer, no Code First e no Canvas.

## Texto formatado

[Abra os exemplos 32, 33 e 34](exemplos-texto-formatado.md) para testar formatação condicional, quebra de parágrafos e navegação por linha no aplicativo de demonstração.

1. No exemplo **01 · Vendas**, selecione uma caixa de texto da banda **Detalhe**. Pressione **F2** ou dê dois cliques. Para experimentar sem alterar o relatório, use **Esc** ao final.
2. Selecione o conteúdo e escreva `Total ` com um espaço no fim. Em **Dados**, clique em **Total** ou arraste o campo até a posição desejada. Com o campo selecionado, informe `C2` em **Formato**. Use **fx** ou **F8** para editar a expressão do campo.
3. Selecione só a palavra ou o campo que deseja destacar. Escolha fonte, tamanho, cor, fundo e estilos. Sem seleção, as alterações valem para a próxima digitação. **Limpar formatação** recupera o estilo herdado. Fora do editor, a barra principal altera o padrão da caixa.
4. **Enter** inicia outro parágrafo e **Shift+Enter** quebra a linha. Em **Parágrafo**, ajuste alinhamento, recuo, espaçamentos e marcador. A numeração de marcadores é manual. Habilite o crescimento da caixa se o texto puder ocupar mais linhas.
5. **Ctrl+Z** e **Ctrl+Y** atuam no rascunho. Confirme com **Aplicar** ou **Ctrl+Enter**. O Designer registra a edição como uma única operação. Abra a prévia para conferir os valores por registro e a paginação. Salve em `.omnireport` e volte ao conteúdo por **Propriedades → Dados → Texto formatado**.

Campos são unidades inteiras. Digitar chaves no texto cria texto literal. Use o painel de dados ou **fx** para criar valores dinâmicos. Copiar e colar dentro do editor mantém os trechos da última cópia da sessão. Ao colar de outro aplicativo, somente o texto simples entra no relatório. A disponibilidade de campos depende da banda. Para visualizar o valor de cada venda, use o detalhe associado à fonte.

### Expressões e ações por trecho

No exemplo **01 · Vendas**, abra uma caixa da banda **Detalhe**. Digite `Total `, insira o campo **Total** e selecione apenas o campo. Abra **Expressões e ações**.

1. Em **Propriedade**, escolha **Cor do texto** e pressione **fx**. Informe `IIf(Fields.Total > 26, 'Red', 'Blue')`. Use **Testar** em dois registros. O total de 25 aparece em azul e o de 27,40 em vermelho na prévia. A palavra anterior mantém a cor da caixa.
2. Escolha **Hiperlink** e informe `https://example.org/orders`. Para calcular o endereço por registro, use o **fx** ao lado do destino e informe, por exemplo, `Fields.OrderUrl` em uma fonte que contenha esse campo. Para voltar ao valor fixo, escolha **Destino da ação** e **Remover expressão**.
3. Para navegação interna, selecione o título e escreva `orders` em **Marcador**. Em outro trecho escolha **Ir para marcador** e informe `orders` no destino. Na prévia, clique no trecho ou use **Tab** e **Enter**. O foco vai até o título. Para destinos repetidos, use identificadores distintos por registro.
4. Para detalhamento, escolha **Abrir relatório**, informe o identificador permitido pelo host e adicione os parâmetros. O nome pertence ao relatório de destino. O valor é uma expressão no registro de origem. Use **Herdar ação** para retirar a substituição do trecho.

Dentro do editor, um sublinhado azul identifica uma ação, a borda tracejada indica uma expressão e a barra lateral identifica um marcador. A prévia mostra o resultado da avaliação. Se a seleção tiver configurações diferentes, a propriedade editada muda em todos os trechos selecionados.

| Propriedade | Caminho no Code First | Exemplo de expressão |
|---|---|---|
| Cor do texto | `Style.ForeColor` | `IIf(Fields.Total > 26, 'Red', 'Blue')` |
| Fundo | `Style.BackgroundColor` | `IIf(Fields.Total < 0, '#FFF0EF', '#FFFFFF')` |
| Família | `Style.Font.Family` | `'Arial'` |
| Tamanho em pontos | `Style.Font.Size` | `IIf(Fields.Total > 100, 14, 10)` |
| Estilo | `Style.Font.Style` | `IIf(Fields.Total > 100, 'Bold', 'Regular')` |
| Formato do valor | `Style.Format` | `'C2'` |
| Destino da ação | `Action.Target` | `Fields.OrderUrl` |
| Marcador de destino | `Bookmark` | `Concat('order-', Fields.Id)` |

#### Mesmo fluxo no Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Elements;

var report = ReportBuilder.Create("Orders")
    .DataSource("Orders", new[]
    {
        new { Id = 42, Total = 25m, OrderUrl = "https://example.org/orders/42" },
        new { Id = 43, Total = 27.40m, OrderUrl = "https://example.org/orders/43" }
    })
    .DetailDataSet("Orders")
    .Detail(d => d.Height(12).Text(t => t
        .Literal("Total ", r => r.Bookmark("orders"))
        .Expression("Fields.Total", r => r.Format("C2")
            .Bind("Style.ForeColor", "IIf(Fields.Total > 26, 'Red', 'Blue')")
            .Action(ElementAction.ToUrl("https://example.org/orders"))
            .Bind("Action.Target", "Fields.OrderUrl"))
        .Literal("  Details", r => r.Underline().Action(ElementAction.ToDrillthrough(
            "Invoice", new DrillthroughParameter("Id", "Fields.Id"))))
        .Literal("  Top", r => r.Action(ElementAction.ToBookmark("orders"))))
        .At(0, 0).Size(130, 12))
    .Build();

var document = await report.PaginateAsync();
```

#### Controle da navegação pelo aplicativo

`ReportViewer` e `ReportDesigner` aceitam `AllowHyperlink` e `OpenDetailAsync`. O primeiro restringe os destinos aceitos pela política interna. O segundo recebe um `ReportDrillthrough` e um `CancellationToken` e devolve um novo `Task<PreparedReport>`. O Viewer assume o descarte do documento aberto. Sem esse callback, o detalhamento fica inativo.

```razor
<ReportViewer Report="document" AllowHyperlink="AllowOrderUrl" OpenDetailAsync="OpenInvoiceAsync" />
```

```csharp
private static bool AllowOrderUrl(string value) =>
    Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
    uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort &&
    uri.Host == "example.org" && uri.AbsolutePath.StartsWith("/orders/", StringComparison.Ordinal);
```

O aplicativo fornece `OpenInvoiceAsync` segundo seu próprio catálogo. Verifique o nome do relatório, o tipo de cada parâmetro e a autorização do usuário para o registro solicitado. Evite interpretar o nome como caminho de arquivo. Destinos dinâmicos inválidos ficam inativos. A ação do trecho prevalece sobre a da caixa mesmo quando bloqueada. O botão **Voltar ao relatório** recupera a navegação anterior.

### Pesquisa, cópia e exportação de texto formatado

Na prévia, abra a pesquisa e digite parte de uma palavra que contenha mais de um estilo. O Viewer encontra a sequência na mesma caixa e destaca os trechos correspondentes. No modo SVG, arraste para selecionar e pressione **Ctrl+C**. Um clique sem arraste abre o link do trecho. Também é possível navegar com **Tab** e ativar o destino com **Enter**.

Para preservar a posição das linhas, prefira PDF ou impressão. Para editar o conteúdo, use Word. No Excel, as mudanças de estilo não criam colunas. Um hiperlink parcial é omitido para evitar que a célula toda se torne clicável. Veja os [limites de cada saída e os avisos do Excel](plano-p1-3-texto-formatado.md#fidelidade-por-saída).

## Editores de componentes

Selecione um componente e pressione **F2**, dê dois cliques nele ou use **Editar componente** no menu de contexto. **F8** continua abrindo o editor de expressões. O comando de edição atua sobre uma única seleção desbloqueada.

| Componente | Ação principal |
|---|---|
| Rótulo | Editar no local. Em um controle aninhado, abrir o editor de expressões |
| Caixa de texto da banda | Abrir o editor de texto formatado |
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

## Editar células do Tablix

Selecione a tabela na banda. Se houver espaço, a grade aparece no próprio controle. Use **Editar células** na barra de formatação para ampliar a edição sem mudar o tamanho do relatório. Em bandas baixas, o próprio controle selecionado oferece esse botão. Para voltar ao Tablix, use o canto superior esquerdo da grade ou **Tabela**.

| Ação | Como fazer |
|---|---|
| Selecionar | Clique na célula, na letra da coluna ou no número da linha. Use Tab para entrar na grade e as setas para navegar. |
| Selecionar um intervalo | Arraste entre duas células ou use Shift com as setas. A seleção inclui a área inteira de cada mesclagem que interceptar. |
| Selecionar células separadas | Use Ctrl e clique nas células que deseja incluir ou retirar. |
| Usar o toque | Abra **Editar células**, toque na primeira célula, em **Intervalo** e na última célula. Toque em **Propriedades** para editar os valores comuns. |
| Editar texto ou expressão | Dê dois cliques ou pressione F2. Enter confirma, Esc descarta o rascunho. Use **fx** no painel para editar uma expressão. |
| Formatar em conjunto | Selecione as células e altere uma propriedade comum no painel ou na barra de formatação. Ctrl+Z desfaz a operação inteira e Ctrl+Y a refaz. |
| Limpar | Delete limpa o conteúdo de uma seleção de rótulos e caixas de texto. Para remover o controle inteiro, volte à seleção do Tablix antes de excluir. |

No exemplo **13 · Tablix**, altere o título de uma coluna e confira a expressão de detalhe. No **21 · Order schedule**, selecione o cabeçalho *Schedule*. O endereço B1:C1 identifica uma única célula mesclada. No **20 · Sales matrix**, escolha *Revenue*. A expressão pertence ao modelo da medida e vale para todas as repetições. Os títulos de eixos gerados servem de referência. Edite os agrupamentos nas propriedades do Tablix.

A seleção e o rascunho ficam no Designer. Os formatos `.omnireport` e `.omnireport.json` guardam a definição confirmada. A grade não consulta registros para selecionar uma célula. Use a prévia para conferir os dados e a paginação.

### Inserir ou excluir linhas e colunas

Selecione uma tabela simples ou multilinha e abra **Editar células**. No exemplo **13 · Tablix**, clique na letra B e abra **Coluna B**. Use **Inserir coluna antes** ou **Inserir coluna depois**. A nova coluna fica selecionada. Para removê-la, abra o mesmo menu e escolha **Excluir coluna**. O painel **Propriedades** e a barra de formatação continuam disponíveis.

Clique no número da linha para abrir as ações de linha. **Inserir linha acima** e **Inserir linha abaixo** mantêm o bloco da linha de referência. Uma linha acrescentada ao detalhe se repete por registro. A última linha de detalhe e a última coluna ficam protegidas. Se excluir o último cabeçalho, use **Adicionar linha de cabeçalho** no menu de linha para recriá-lo.

No exemplo **21 · Order schedule**, insira uma coluna entre B e C. O cabeçalho *Schedule* passa a ocupar três colunas. A exclusão de uma delas reduz a mesclagem e preserva o conteúdo da âncora. Para atuar em uma única posição de uma mesclagem, selecione a letra ou o número desejado. Excluir uma linha ou coluna remove o conteúdo que pertence exclusivamente a ela. Ctrl+Z desfaz a operação inteira.

### Fonte de dados e repetição por registro

Para adicionar uma fonte da aplicação, ler JSON ou verificar a diferença entre arquivo de amostra e recurso permanente, consulte [Fontes da aplicação](fontes-catalogo.md), [Importação CSV](importacao-csv.md), [XML com NF-e](importacao-xml.md) e [Serviços HTTP](servicos-http.md).

Em **Editar células**, confira o conjunto de dados da tabela. Escolha uma fonte explícita ou use a padrão. Quando o detalhe do relatório tem uma fonte, ela é a padrão. O Designer também mostra o nome quando existe uma única fonte cadastrada. O host pode definir a fonte principal na execução. Se a fonte estiver vinculada por expressão, altere-a pelo painel de propriedades.

Use **Adicionar linha de cabeçalho** ou **Adicionar linha de detalhe** para acrescentar uma linha ao final do bloco indicado. O cabeçalho pode se repetir nas páginas de continuação. Todas as linhas de detalhe usam o mesmo registro antes de avançar para o próximo.

No exemplo **21 · Order schedule**, as linhas 1 e 2 formam o cabeçalho. As linhas 3 e 4 mostram a separação e o envio de um pedido. Com cinco pedidos, a prévia contém dez linhas de detalhe. A célula A3:A4 exibe o número do pedido no espaço das duas linhas. Em uma quebra de página, o valor pode reaparecer na continuação do mesmo pedido.

Para listar todos os registros uma vez, coloque a tabela no cabeçalho do relatório ou em um detalhe sem fonte própria. Se a banda de detalhe e a tabela usarem a mesma fonte, dez registros podem produzir dez tabelas de dez registros. O aviso `TABLE004` sinaliza esse risco sem impedir a prévia. A análise considera fontes estáticas e dispensa o aviso quando há relação mestre configurada.

### Mesclar e desmesclar células

1. Selecione a primeira célula e use Shift e clique na última. No toque, use **Intervalo**. Selecione um retângulo completo dentro do cabeçalho ou dentro do detalhe.
2. Clique em **Mesclar células**. Se só uma célula tiver conteúdo ou formatação própria, ela será preservada. Quando houver várias, escolha pelo endereço e conteúdo e confirme. Esc ou **Cancelar** preserva a seleção original.
3. A célula escolhida ocupa o canto superior esquerdo e mantém sua expressão e seu estilo. **Desmesclar célula** conserva esse conteúdo e cria vizinhas vazias. Para recuperar todo o conteúdo anterior à mesclagem, use Ctrl+Z.

A mesclagem de detalhe vale separadamente para cada registro. Não une valores iguais de pedidos consecutivos. A grade protege seleções com lacunas, mesclagens entre blocos e operações acima de 16.384 posições. Matrizes com dois eixos dinâmicos continuam com edição de modelos, sem esses comandos estruturais.

No Code First, o exemplo abaixo usa a definição `table` do exemplo 21 para separar e reunir A3:A4. Os índices começam em zero. Cada operação devolve uma nova definição.

```csharp
var order = table.Cells.Single(c => c.RowIndex == 2 && c.ColumnIndex == 0);
var split = new FlatTablixEditor(table).PlanMerge([order]).Split();
var selection = split.Cells.Where(c => c.ColumnIndex == 0 && c.RowIndex is 2 or 3);
var plan = new FlatTablixEditor(split).PlanMerge(selection);
var merged = plan.Merge();
```

Confira `plan.Problem` para obter o motivo de uma seleção inválida. Se houver mais de uma candidata, passe a célula escolhida de `plan.Candidates` para `Merge`. O método recusa uma escolha ambígua.

### Arrastar campos e copiar intervalos no Tablix

Selecione o Tablix, clique em **Editar células** e abra a guia **Dados**. A grade ampliada permite arrastar um campo da fonte da tabela até uma célula. O contorno indica o destino. Ao soltar, a caixa de texto recebe `Fields.NomeDoCampo`. Um rótulo de cabeçalho recebe o nome do campo. Um rótulo de detalhe recebe o campo entre chaves. Para substituir o campo sem arrastar, selecione a célula e use **Inserir campo**.

Em matrizes, solte o campo em **Linhas**, **Colunas** ou **Valores** para adicionar um nível ou medida. As listas ao lado desses títulos oferecem a mesma operação por teclado ou toque. Soltar sobre uma medida existente substitui sua expressão e título. Campos numéricos e monetários usam soma, os demais usam contagem. Em **Dados da matriz**, também é possível arrastar a partir da lista interna de campos e ajustar a agregação antes de aplicar.

O arraste exige uma fonte identificável e compatível com a tabela. Para uma tabela sem fonte explícita, a grade usa a fonte do detalhe ou a única fonte disponível. Se houver ambiguidade, escolha a fonte antes. Uma fonte definida dinamicamente por expressão não expõe uma lista estática de campos.

#### Exemplo de cópia com o relatório 21

1. Selecione B3 e estenda a seleção até C3 com **Shift + →**. No celular, toque em B3, depois em **Intervalo** e em C3.
2. Pressione **Ctrl+C** ou use **Ações da célula → Copiar intervalo**.
3. Selecione B4 e pressione **Ctrl+V** ou escolha **Colar intervalo**. B4 e C4 passam a exibir os mesmos campos e a mesma formatação de B3 e C3.
4. Use **Ctrl+Z** para restaurar o conteúdo anterior em uma única operação.

A cópia é interna à instância do Designer. O início do destino é o canto superior esquerdo da seleção. A colagem substitui as células cobertas sem alterar a largura das colunas ou a altura das linhas. Cada elemento recebe um novo identificador e perde o nome opcional original para evitar duplicação. Expressões são copiadas literalmente. Só é possível copiar retângulos completos de tabelas simples, sem lacunas nem elementos aninhados. Uma mesclagem deve caber inteira, sem atravessar a divisão entre cabeçalho e detalhe. A operação é recusada se cortar outra mesclagem ou exceder os limites. Na matriz, edite o modelo da medida para alterar suas repetições.

| Comando | Ação |
|---|---|
| Botão direito, **Shift+F10** ou **Ações da célula** | Abrir ações da seleção. As setas percorrem os comandos habilitados e Esc fecha o menu. |
| Setas, Home e End | Navegar pelas âncoras ou ir ao início e ao fim da linha. Com Shift, estender o intervalo. |
| Ctrl+A | Selecionar as células da grade em foco. |
| F2 ou Enter | Editar o texto de uma célula. |
| Delete | Limpar conteúdo de texto editável. Para remover linhas ou colunas, use o comando estrutural correspondente. |

#### Cópia no Code First

Em `TemplateRows`, informe as células do modelo e depois use `CopyRange` com índices iniciados em zero. O exemplo abaixo reproduz a cópia de B3:C3 para B4:C4 em um modelo com duas linhas de cabeçalho, duas de detalhe e pelo menos três colunas.

```csharp
.Tablix(t => t.DataSet("Orders")
    .TemplateRows(2, 2, cells)
    .CopyRange(row: 2, column: 1, rows: 1, columns: 2,
        targetRow: 3, targetColumn: 1))
```

O construtor executa as cópias na ordem declarada após aplicar os estilos. Para copiar entre duas tabelas já construídas, use `FlatTablixRange.Copy(source, 2, 1, 1, 2)`, confira `range.CanPaste(destination, 3, 1)` e guarde o resultado de `range.Paste(destination, 3, 1)`. A tabela original permanece inalterada.

### Configurar os dados da matriz

Selecione o Tablix e abra **Dados da matriz** na barra contextual. O editor prepara um rascunho. **Cancelar** descarta as alterações e **Aplicar** cria uma única operação que pode ser desfeita com Ctrl+Z. Ao converter uma tabela simples, confira a amostra e confirme a substituição das células e dimensões antes de aplicar.

1. Escolha a fonte da matriz. Em **Campos**, use **+ Linhas**, **+ Colunas** ou **+ Valores**. Se a fonte não expõe campos, adicione o grupo ou a medida e digite a expressão.
2. Para agrupar por loja e depois por categoria, adicione `Fields.Store` e `Fields.Category` às linhas, nessa ordem. Nas colunas use `Fields.Month`. As setas movem o nível junto com sua ordenação. Em **Ordenar por**, informe uma expressão, como `Fields.MonthNumber`, e escolha a direção. Em branco, vale a ordem dos dados.
3. Adicione uma soma de `Fields.Amount` com formato `C2`. Para contar registros, adicione outra medida com **Contagem** e expressão `1`. A contagem de um campo considera apenas valores não nulos. Em **Expressão**, uma expressão escalar usa soma implícita. Não aninhe agregações.
4. Ative os subtotais e o total geral de cada eixo desejado. Use `{0}` no rótulo de subtotal para inserir o nome do grupo. Informe também a mensagem para uma matriz sem dados.
5. Use **Prévia de até 50 registros** para conferir os cruzamentos. **Cancelar prévia** interrompe a leitura sem descartar as edições. Abrir o editor não consulta os registros.

A prévia local usa os primeiros 50 registros da fonte antes do filtro por mestre. O resultado pode estar incompleto ou vazio mesmo quando há correspondências mais adiante. A grade mostra até 30 linhas e 30 colunas. A amostra aceita até oito níveis por eixo e 16 medidas, respeitando os limites de execução do host. Ela usa dimensões próprias e as configurações literais da matriz. Confira paginação, propriedades dinâmicas e totais definitivos na **Prévia** do relatório.

#### Uma matriz por mestre

No exemplo 23, o detalhe percorre `Stores` e a matriz usa `Sales`. Selecione a relação existente `StoreSales` entre `Stores.Id` e `Sales.StoreId`. **Registro mestre** escolhe apenas o registro usado na amostra, de 1 a 50. Confira os registros 1, 2 e 3 para ver 20,00, 31,50 e a mensagem de ausência de vendas. **Todos os registros** mostra o consolidado de 51,50, repetido para cada loja se o detalhe continuar vinculado a `Stores`. Para exibir o consolidado uma vez, use um detalhe sem fonte.

#### Equivalente em Code First

Com `Reporting.CodeFirst` e `Reporting.Elements`, configure os mesmos níveis, ordenação, medidas e totais. Neste exemplo, `sales` contém os campos referenciados e o detalhe é impresso uma vez.

```csharp
var report = ReportBuilder.Create("Sales")
    .DataSource("Sales", sales)
    .Detail(d => d.Height(12).Tablix(t => t.DataSet("Sales")
        .RowGroup("Fields.Store", "Fields.Store", descending: true)
        .RowGroup("Fields.Category")
        .ColumnGroup("Fields.Month", "Fields.MonthNumber")
        .Measure("Revenue", "Fields.Amount", style: s => s with { Format = "C2" })
        .Measure("Orders", "1", TablixAggregation.Count)
        .RowSubtotals().ColumnSubtotals()
        .TotalLabels("Total {0}", "Total").NoRowsMessage("No sales"))
        .At(0, 0).Size(180, 12))
    .Build();
```

Para repetir por loja, registre também `.DataSource("Stores", stores)`, `.Relation("StoreSales", "Stores", "Id", "Sales", "StoreId")` e `.DetailDataSet("Stores")` no relatório. Na matriz, encadeie `.MasterRelation("StoreSales")` após `.DataSet("Sales")`. Remova o nível de loja se o próprio detalhe já a identifica.

### Formatar células do Tablix

No exemplo **21 · Order schedule**, selecione a tabela e abra **Editar células**. A grade de autoria mostra as propriedades literais e as expressões de conteúdo. Abra **Prévia** para avaliar cores e outros valores dependentes dos registros.

1. Selecione B3 e, com Shift pressionado, clique em C3. Ative **Negrito** na barra de formatação. A alteração vale para as duas células em cada pedido. Ctrl+Z desfaz a operação inteira.
2. Selecione B3. Em **Propriedades → Borda**, abra **Todos os lados**. Escolha **Grade padrão** para voltar às linhas automáticas ou **Nenhuma** para retirar a borda da célula. Expanda a propriedade para ajustar o estilo, a espessura e a cor de um lado específico.
3. Selecione A3:A4. A célula mesclada exibe o pedido. Em **Cor de fundo**, use **fx** com a expressão abaixo. Na prévia, o segundo pedido fica amarelo e os demais ficam em azul-claro.

```text
IIf(Fields.Order = 'Order2', '#FEF3C7', '#CFFAFE')
```

**Como uma divisória é escolhida**

| Configuração | Resultado |
|---|---|
| Nenhum dos dois lados definiu borda | Grade automática |
| Um lado definiu ausência de linha ou espessura zero e o vizinho usa a grade automática | Sem linha |
| Um lado definiu uma borda visível e o outro definiu ausência de linha | A borda explícita visível permanece |
| Duas linhas visíveis | Prevalece a mais espessa. Em empate, vale a célula superior ou esquerda |
| Interior de uma mesclagem | Sem divisória |

Para remover uma linha que continua visível, confira também o lado correspondente da célula vizinha. Uma borda externa do próprio Tablix é independente das bordas das células.

**Code First**

Use `StyleCell` para o estilo literal e `BindCell` para expressões de estilo. As coordenadas começam em zero e incluem as linhas de cabeçalho. Informe a âncora superior esquerda de uma mesclagem. A chamada abaixo equivale à formatação do pedido no exemplo 21, aplicada depois de `TemplateRows`.

```csharp
.StyleCell(2, 0, new Style(
    Font: new Font("Arial", 9, FontStyle.Bold),
    ForeColor: Color.FromHex("#164E63"),
    Border: Border.None with
    {
        Right = new BorderSide(BorderLineStyle.Solid, Unit.FromPoint(1.5), Color.FromHex("#0E7490"))
    },
    Padding: Thickness.Symmetric(Unit.FromMm(3), Unit.Zero),
    VerticalAlignment: VerticalAlignment.Middle))
.BindCell(2, 0, "Style.BackgroundColor", "IIf(Fields.Order = 'Order2', '#FEF3C7', '#CFFAFE')")
```

O estilo literal fica disponível quando a expressão é removida. Para voltar à grade automática, use `Border = null`. Para desligar todos os lados, use `Border.None`. O espaçamento interno reduz a área de texto e participa da medição de `CanGrow`.

Em uma matriz, a expressão de aparência de uma medida pode consultar o agregado da interseção com `Value`. Por exemplo, `.BindCell(1, 1, "Style.ForeColor", "IIf(Value < 0, '#B91C1C', '#164E63')")` altera a primeira medida. Totais gerados pelo motor conservam seu estilo de total.

**Viewer, PDF e Excel**

Viewer e PDF usam a mesma geometria paginada. O XLSX preserva o texto e os valores, a fonte, as cores sólidas, o alinhamento e as bordas por lado. A exportação usa a posição da célula antes do espaçamento interno para localizar a coluna. As mesclagens são limitadas ao fragmento da página e a áreas sem outros valores. O Excel usa espessuras discretas e recuo horizontal aproximado. Se uma borda mesclada contiver segmentos diferentes, a planilha usa o segmento mais forte para o lado inteiro. Gradientes e espaçamentos verticais não têm reprodução exata na planilha.

### Altura das linhas

Em **Editar células**, arraste a divisória inferior do número da linha. A prévia do arraste é local. Soltar grava uma única alteração e Esc cancela. Com a divisória em foco, as setas para cima e para baixo ajustam 0,5 mm por vez e Home restaura 6,5 mm. Para informar a medida exata, selecione o número da linha e edite **Altura (mm)**. Ctrl+Z desfaz a alteração.

Cada linha guarda uma altura mínima em milímetros. As demais mantêm suas próprias medidas. O editor ampliado reserva ao menos 24 pixels para facilitar a seleção, mesmo para linhas muito baixas. Confira o tamanho impresso na prévia. Uma linha nova começa com 6,5 mm.

No exemplo **21 · Order schedule**, o cabeçalho usa 7 e 6 mm, e o detalhe também usa 7 e 6 mm. A célula do pedido ocupa os 13 mm do detalhe. Altere a linha 3 para 11,5 mm e abra **Prévia**. Cada pedido passa a ocupar 17,5 mm e os cinco pedidos aparecem em cinco páginas.

No Code First, aplique `RowHeights` na ordem das linhas do modelo, começando pelo cabeçalho. Este exemplo usa uma linha de cabeçalho e duas de detalhe.

```csharp
.Tablix(t => t.DataSet("Orders")
    .TemplateRows(1, 2,
        new(0, 0, new LabelElement { Text = "Order" }, ColumnSpan: 2),
        new(1, 0, new TextBoxElement { Expression = "Fields.Order", CanGrow = true }, RowSpan: 2),
        new(1, 1, new TextBoxElement { Expression = "Fields.Pick" }),
        new(2, 1, new TextBoxElement { Expression = "Fields.Ship" }))
    .RowHeights(7, 11.5, 6))
```

Com `CanGrow`, o motor mede o texto na largura útil da célula para cada registro. Uma mesclagem vertical usa a soma das alturas e acrescenta o espaço que faltar à última linha. As próximas ocorrências recomeçam com as alturas do modelo. O paginador divide o bloco entre linhas e repete o cabeçalho quando sobra espaço para uma linha de detalhe. Uma linha individual mais alta que a área útil de uma página fica limitada à área disponível e pode ter conteúdo cortado.

A edição de altura vale para tabelas simples e multilinha. Matrizes dinâmicas continuam com as alturas do próprio motor. Nos formatos nativos, `rowHeights` guarda as medidas em milímetros. Em RDL, o exportador usa a altura de cada `TablixRow` nas tabelas estáticas.

### Redimensionar e distribuir

Arraste a divisória entre duas letras. A coluna à direita compensa o movimento da esquerda. A largura da tabela na banda permanece igual. Esc cancela antes de soltar. No editor ampliado, também é possível focar a divisória com Tab e usar as setas esquerda e direita. Cada passo corresponde a 2% da largura conjunta.

O arraste reserva pelo menos 5 mm para cada vizinha. Quando o par mede 10 mm ou menos, a divisória fica indisponível. A regra vale para essa interação. O relatório continua armazenando pesos relativos. **Distribuir todas as colunas** iguala os pesos. Para atuar em parte da tabela, selecione um intervalo contínuo com duas ou mais colunas e use **Distribuir colunas selecionadas**.

Os comandos estruturais atuam em tabelas de colunas físicas. Na matriz dinâmica, use grupos e medidas. Quando uma expressão controla `ColumnWidths`, retire a expressão para voltar a ajustar as larguras manualmente.

### Larguras no Code First

Em um bloco de autoria com `Tablix`, defina os pesos na ordem das colunas. O exemplo reserva um terço da largura para o código e dois terços para a descrição. A fonte `Products` deve expor `Code` e `Description`.

```csharp
.Tablix(t => t.DataSet("Products")
    .TemplateRows(2, 1,
        new(0, 0, new LabelElement { Text = "Products" }, ColumnSpan: 2),
        new(1, 0, new LabelElement { Text = "Code" }),
        new(1, 1, new LabelElement { Text = "Description" }),
        new(2, 0, new TextBoxElement { Expression = "Fields.Code" }),
        new(2, 1, new TextBoxElement { Expression = "Fields.Description" }))
    .ColumnWidths(1, 2))
.At(0, 0).Size(150, 20)
```

Para alterar uma definição existente, `FlatTablixEditor` devolve um novo `TablixElement` a cada operação. Os índices começam em zero. Em `InsertRow`, o índice é relativo ao bloco escolhido. Em `RemoveRow`, o índice conta a partir da primeira linha da tabela.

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
