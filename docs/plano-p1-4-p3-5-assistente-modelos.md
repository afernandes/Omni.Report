# P1.4 e P3.5 — Assistente de criação e modelos

**P1.4A–D e P3.5A–C concluídas · 17/12/2026** · Base [1687445](https://github.com/afernandes/Omni.Report/tree/16874455c14b7cbb6d77757c47244a8393bc8ada) · [Roadmap](../ROADMAP.md)

## Direção do produto

Manter uma entrada em **Novo relatório** com três formas de começar. **Em branco** abre uma página editável. **Criar com dados** conduz o usuário pelas decisões do relatório. **Usar modelo** parte de uma definição pronta e pede apenas os vínculos ausentes. A lista de tipos e os modelos da aplicação aparecem juntos, identificados pela origem. Se não houver modelos do aplicativo, ocultar a categoria vazia.

A P1.4 cuida das escolhas, validação e geração. A P3.5 organiza a descoberta, reutilização e extensão dos modelos. Ambas produzem uma `ReportDefinition` comum. O documento salvo pode ser editado sem repetir o assistente.

## Referências e limites da comparação

Análise documental dos produtos e inspeção do código do Omni.Report. As edições desktop e web têm recursos diferentes. As referências abaixo demonstram padrões de interação e não estabelecem equivalência entre edições.

| Referência | Comportamento documentado | Aplicação proposta |
|---|---|---|
| [FastReport .NET, assistente padrão](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/YourFirstReport/YourFirstReportWizard.html) e [etiquetas](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Wizards.LabelWizard.html) | Tabela, campos, etapas opcionais, estilo e relatório editável. Assistente específico de etiquetas. | Encaminhar a lista simples rapidamente ao Designer e reservar os ajustes físicos para etiquetas. |
| [DevExpress Web, tipos e personalização](https://docs.devexpress.com/XtraReports/400946/web-reporting/end-user-report-designer-for-web/wizards/report-wizard-fullscreen) e [layout dos dados](https://docs.devexpress.com/XtraReports/400959/web-reporting/end-user-report-designer-for-web/wizards/report-wizard-fullscreen/table-and-vertical-report/define-report-layout) | Seleção por consulta e relação, bandas filhas, grupos, vários resumos e personalização pelo aplicativo. Permite concluir cedo e redesenhar um relatório existente. | Separar campos mestre e filho, permitir vários totais e parametrizar o modelo pelo aplicativo. Evitar regenerar o documento editado sem controle de diferenças. |
| [Telerik Desktop, bandas](https://www.telerik.com/products/reporting/documentation/designing-reports/report-designer-tools/desktop-designers/tools/report-wizards/band-report-wizard/overview) e [Telerik Web, Table/Crosstab](https://www.telerik.com/products/reporting/documentation/designing-reports/report-designer-tools/web-report-designer/tools/table-crosstab-wizard) | Assistente de relatório por seções no desktop. No web, o assistente de componente organiza campos em linhas, colunas e valores, com agregação por valor, estilo e subtotais. | Reaproveitar os comandos do Tablix no novo relatório e no componente existente. Oferecer botões e teclado além do arraste. |
| [Stimulsoft, galeria](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Getting_Started/Wizards/), [padrão](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Getting_Started/Wizards/Standard.html) e [etiquetas](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Getting_Started/Wizards/Label.html) | Fluxos especializados para mestre-detalhe, cruzamento e etiquetas. O padrão separa ordenação, filtros, grupos, totais e escolha entre banda e tabela. | Mostrar as opções relevantes para o resultado escolhido. Dar medidas reais e prévia da folha de etiquetas. |

## Diagnóstico inicial do Omni.Report

| Evidência no código | Consequência para a autoria |
|---|---|
| [Galeria e navegação](../src/Blazor/Reporting.Designer.Blazor/Features/Creation/NewReportWizard.razor) | Quatro etapas fixas. Um modelo do host passa pela tela de layout apenas para ler nome e papel. Sem fonte, o usuário precisa sair para cadastrá-la. |
| [Seleção inicial](../src/Blazor/Reporting.Designer.Blazor/Features/Creation/NewReportWizard.razor.cs) | Seleciona até seis campos. Em matriz e fatura, o último vira medida independentemente do tipo. A matriz exige campos marcados, mas usa grupo, coluna e medida separadamente. |
| [Gerador atual](../src/Reporting.Core/Authoring/ReportBlueprint.cs) | Uma ordenação configurável, um grupo de relatório, uma medida e soma ou contagem. Usa todos os campos físicos dos filhos, divide a largura igualmente, fixa a bobina em 80 mm e monta a fatura como lista com título e total. |
| [Campos](../src/Reporting.Core/Data/DataField.cs) e [calculados](../src/Reporting.Core/Data/CalculatedField.cs) | Existem tipo opcional, nome de exibição e tipo de resultado calculado. A chave da expressão precisa continuar sendo o nome técnico. |
| [Prévia do Designer](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/ReportDesigner.Preview.cs) | O assistente já passa pelo analisador e pelo paginador com limites. O caminho de criação envia parâmetros de prévia nulos. Verificar parâmetros obrigatórios e contexto de cada rascunho. |
| [Modelos do host](../src/Reporting.Core/Authoring/Templates/IReportTemplateProvider.cs), [assistente do host](../src/Reporting.Core/Authoring/Templates/IReportWizard.cs) e [amostra A5](../samples/Reporting.Samples.PropertyEditors/OrderTemplateProvider.cs) | Já há pontos de extensão. O provedor oferece definições prontas e o assistente recebe a configuração tabular. Faltam metadados de descoberta e declaração das opções necessárias por extensão. |

Verificação local em Release com nove casos aprovados. Os [oito modelos](../tests/Blazor/Reporting.Designer.Blazor.Tests/ReportBlueprintTests.cs) passam por gravação, reabertura, análise, paginação e verificação da assinatura PDF. O [nono caso](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Documents/DesignerDocumentManagerTests.cs) verifica a independência das abas e a cópia dos parâmetros declarados. A assinatura PDF não comprova valores, cortes ou geometria. Não houve ensaio de usabilidade no navegador nesta análise.

## Ordem de implementação e aceite

### P1.4A — Tornar as escolhas confiáveis

1. Caracterizar os oito tipos com testes do resultado. Separar as opções de campos, relações, grupos, medidas e papel do estado visual do modal. Reaproveitar `ReportBlueprint.Build` e extrair regras por família à medida que variarem.
2. Criar validação comum com código, gravidade, caminho da opção e argumentos localizáveis. Apresentar a correção junto ao campo. Separar erros de criação de falhas transitórias de prévia.
3. Usar nome de exibição, nome técnico e tipo. Permitir busca, seleção e ordenação por teclado. Tratar campos calculados. Impedir soma de texto conhecido. Para tipo desconhecido pedir confirmação ou propor contagem, sem trocar a operação silenciosamente.
4. Ao mudar fonte ou modelo, conservar opções compatíveis e apontar as invalidadas. Expor o mesmo comportamento em C# sem dependência de Blazor.

**Aceite.** Uma fonte com `Store`, `Month`, `Amount` decimal e `Notes` textual por último não sugere somar `Notes`. Uma combinação inválida produz o mesmo diagnóstico no Designer e em código. Trocar de fonte não conserva uma medida inexistente.

### P3.5A — Galeria e navegação contextual

1. Organizar os oito tipos atuais em cartões com miniatura de exemplo, objetivo, requisitos e papel. Identificar modelos do aplicativo. Evitar carregar dados ou executar scripts para exibir a galeria.
2. Nome, papel e orientação na criação em branco. Modelo pronto sem vínculos pendentes segue para inspeção ou criação. Tipos com dados mostram apenas as etapas aplicáveis.
3. Se não houver fonte, abrir o editor de dados disponível no rascunho e retornar ao mesmo ponto. Se o host bloquear a ação, indicar como obter uma fonte autorizada. Preservar o documento aberto ao cancelar.

**Aceite.** Criar em branco, iniciar com o modelo A5 externo e configurar uma lista a partir de um esquema vazio. Voltar preserva escolhas. Cancelar não modifica a aba original. Não criar novos conectores nesta etapa.

### P1.4B — Listas, agrupamentos e mestre-detalhe

- Listas com títulos, formatos, alinhamento, larguras ajustáveis e aviso de estouro. Vários critérios de ordenação, agrupamentos hierárquicos, filtros com o editor de expressões e totais por escopo.
- Escolher relação, campos mestre e campos filhos separadamente, incluindo calculados. Exibir as chaves de vínculo sem exigir sua impressão. Começar por uma relação filha. Confirmar que os campos de ordenação mantêm grupos contíguos.
- Implementar pelo mesmo serviço as escolhas do Designer e a API fluente de C#. O contrato compartilhado deve ficar fora do pacote Blazor.

**Aceite.** Dois pedidos com itens distintos e um sem itens. Conferir ausência de mistura, colunas omitidas, contagens e valores por grupo e gerais, inclusive após reabertura. Distinguir contagem de linhas e de valores presentes conforme a semântica real do motor.

### P1.4C — Matriz com o Tablix existente

- Organizar campos em **Linhas**, **Colunas** e **Valores**. Permitir várias medidas lado a lado, agregação, título, formato e subtotais. Validar as combinações realmente suportadas pelo Tablix antes de oferecê-las.
- Reutilizar a geometria e os comandos do editor de Tablix. Oferecer matriz consolidada e, quando houver relação válida, vinculada ao mestre. Evitar exigir seleção tabular sem uso e evitar substituir filtros preexistentes da fonte sem aviso.

**Aceite.** Lojas por mês, com soma do faturamento e contagem de pedidos. Conferir o caso geral e por mestre, valores nulos, subtotais, totais, paginação horizontal e vertical, PDF e XLSX.

### P3.5B — Modelos especializados e identidade visual

- Etiquetas com tamanhos reutilizáveis, margens, colunas, espaçamentos e número de posições por folha. Mostrar uma folha em escala e impedir sobreposição.
- Comprovantes de 58 e 80 mm, largura útil e altura contínua. Fatura com identificação, itens, totais e vínculos configuráveis. Separar a fatura de exemplo de qualquer compromisso fiscal.
- Reutilizar estilos nomeados e recursos existentes para fontes, cores e logotipo. Oferecer opções de apresentação compacta, corporativa e econômica sem criar um segundo sistema de estilos.

**Aceite.** Conferir dimensões físicas no PDF, última etiqueta e transição de folha, recibos curtos e longos e totais da fatura. Diagnosticar elementos fora da área útil. A impressão física exige validação por equipamento.

### P1.4D — Prévia, diagnósticos e conclusão

- Conservar o Viewer real desde a primeira etapa. Acrescentar prévia de amostra identificada, sob limites do host, e execução completa explícita quando permitida. Nunca apresentar um total amostral como total definitivo.
- Reaproveitar parâmetros e validações do Viewer. Mostrar separadamente fonte vazia, credenciais ausentes, campo inválido e limite atingido. Oferecer voltar à opção, cancelar e repetir. Ignorar respostas antigas e liberar documentos substituídos.
- Permitir concluir sem dados reais quando a definição for válida e o host permitir. Impedir criação com erros estruturais. Usar a mesma definição validada e abrir uma nova aba independente.

**Aceite.** Exercitar com fonte vazia, parâmetro obrigatório, 100 mil registros, cancelamento e troca rápida de fonte. Comparar prévia e documento final usando os mesmos dados e parâmetros. Medir tempo e memória antes de estabelecer metas.

### P3.5C — Extensão externa e validação integrada

- Evoluir os contratos existentes com identificador estável, categoria, descrição localizada, miniatura segura, requisitos e capacidades. Tratar colisões de identificadores explicitamente. Separar definições prontas de geradores parametrizados.
- Criar biblioteca externa de exemplo com um modelo de pedido e um gerador parametrizado registrado pelo host. Usar o mesmo gerador no Code First e no Designer. Nenhum código executável é carregado a partir do arquivo do modelo.
- Salvar o resultado como definição comum em `.omnireport` e `.omnireport.json`. Conferir reabertura, edição e nova geração sem o provedor inicial quando só houver elementos nativos. Componentes personalizados continuam exigindo o catálogo correspondente.

**Aceite.** Consumidor externo sem alterações no código do Designer, com modelos homônimos de origens distintas, fonte incompatível e provedor ausente. Validar que instâncias do mesmo modelo não compartilham estado de edição.

## Como usar a primeira entrega

Em **Novo relatório**, procure pelo nome ou objetivo. Em branco permite escolher nome, papel e orientação. Os cartões do aplicativo vêm de `IReportTemplateProvider` e `IReportWizard`. O modelo pronto preserva o papel definido pelo autor. O assistente personalizado recebe as opções e o esquema do rascunho. A galeria usa metadados e ilustrações estáticas. O provedor deve fornecer as definições sem consultar registros.

Em **Tabular**, escolha a fonte ou use **Adicionar fonte de dados**. Pesquise pelo título ou identificador, marque com Espaço e use os botões de subir e descer com Enter. Limpe a busca antes de reordenar. Ao voltar, as escolhas permanecem disponíveis. Ao trocar de fonte, confira o aviso de opções removidas. Filtros livres precisam ser revisados na nova fonte. Na matriz, configure os eixos e a medida diretamente na etapa seguinte.

**Criar** abre uma aba editável. **Prévia** é opcional e depende de dados disponíveis no aplicativo. Cadastrar o esquema de uma fonte em memória não fornece registros. Cancelar descarta as alterações do rascunho. Para ocultar a inclusão no assistente, configure `AllowWizardDataSourceCreation="false"` no `ReportDesigner`. O aplicativo continua responsável por autorizar o acesso aos dados.

### Code First

O mesmo contrato sugere campos, valida escolhas e gera a definição. O exemplo abaixo recebe o registro de fontes da aplicação, que deve conter `Sales` para a execução.

```csharp
using Reporting;
using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.Paper;

static Report CreateSalesReport(DataSourceRegistry registry)
{
    var sales = new DataSourceDefinition("Sales", Fields: new([
        new("Store", typeof(string)),
        new("Month", typeof(string)),
        new("Amount", typeof(decimal), "Net price"),
        new("Notes", typeof(string))
    ]));
    var schema = ReportDefinition.Empty("Catalog") with { DataSources = new([sales]) };
    var options = ReportBlueprint.Suggest("Sales", ReportTemplate.Matrix, PageSetup.A4Portrait, sales);
    var error = options.Validate(schema.DataSources).FirstOrDefault(issue => issue.IsError);
    if (error is not null)
        throw new ArgumentException(string.Format(error.Message, error.Field), error.Path);

    return ReportBuilder.FromBlueprint(options, schema, registry);
}
```

A matriz usa `Store`, `Month` e a soma de `Amount`. O título de exibição não altera a expressão. Para contar valores de texto use `options with { Total = "Notes", Count = true }`. `ConfirmNumeric` só autoriza soma quando o tipo é desconhecido. Um texto conhecido continua inválido. `Retarget` recebe a nova fonte e o tipo do relatório e sinaliza se descartou escolhas. Atualize também o esquema passado para validação e criação. `BuildFrom` reaproveita parâmetros em relatórios com dados e não copia os scripts do documento de origem.

## P1.4B na prática

### Lista agrupada

1. Em **Novo relatório**, escolha **Agrupado**, selecione a fonte e marque somente as colunas que devem ser impressas. Os demais campos continuam disponíveis para agrupar, filtrar, ordenar e calcular.
2. Abra **Layout das colunas**. Informe títulos e formatos como `N2`, `C2` ou `dd/MM/yyyy`, sem chaves. A largura é em milímetros. Deixe-a vazia para dividir o espaço restante. Se as colunas ultrapassarem a área útil, reduza as larguras ou mude a orientação.
3. Em **Agrupar por**, escolha primeiro a região e adicione a loja como segundo nível. Em **Ordenar por**, defina os critérios internos. A direção do agrupamento prevalece quando o mesmo campo aparece na ordenação. Isso mantém os registros de cada grupo juntos.
4. Use **fx** para editar o filtro da banda. Por exemplo, `Fields.Amount > 0` retém valores positivos.
5. Escolha o campo para soma ou contagem de valores não nulos. Para contar registros independentemente do preenchimento, marque **Contar todas as linhas**. Habilite os subtotais dos grupos, o total geral ou ambos.

Com valores `3`, `null` e `4`, a soma é 7, a contagem de valores é 2 e a contagem de linhas é 3. Um filtro que exclua o registro nulo muda a contagem de linhas para 2. A correção de `Count(Fields.X)` afeta também as expressões de banda escritas diretamente. No formato nativo, campos como `decimal?` são gravados com o identificador do tipo subjacente (`decimal`). A nulidade dos valores é independente desse identificador.

### Mestre e itens

No exemplo 23 do Designer, selecione **Novo relatório**, escolha mestre e detalhe e use `Stores` como fonte. Imprima apenas `Name` no mestre. Confirme a relação `StoreSales` e confira o vínculo `Stores.Id → Sales.StoreId`. Nos campos filhos escolha `Category` e `Amount`, defina a ordem e personalize os títulos. A chave filha começa desmarcada. Uma loja sem vendas mantém o mestre sem imprimir itens de outra loja.

Este incremento usa uma relação filha por relatório. Os filtros, grupos, ordenações e totais do assistente atuam sobre os registros mestres. O cabeçalho dos itens é preservado ao salvar, mas ainda não tem uma banda editável própria na faixa do Designer.

### Equivalência em C#

Os exemplos usam os mesmos tipos e importações do exemplo anterior, mais `Reporting.Styling`. A primeira fonte precisa expor `Region`, `Store` e `Amount`. A segunda usa as duas fontes e a relação do exemplo 23.

```csharp
static Report BuildGrouped(ReportDefinition schema, DataSourceRegistry registry)
{
    var sales = schema.DataSources.Single(source => source.Name == "Sales");
    var plan = ReportBlueprint.Suggest("Revenue", ReportTemplate.Grouped, PageSetup.A4Portrait, sales)
        .WithColumns(new("Store", "Branch"),
            new("Amount", "Revenue", "N2", 40, HorizontalAlignment.Right))
        .GroupBy(new("Region"), new("Store"))
        .OrderBy(new BlueprintKey("Amount", Descending: true))
        .WithTotal("Amount", subtotals: true, grandTotal: true);
    return ReportBuilder.FromBlueprint(plan with { Filter = "Fields.Amount > 0" }, schema, registry);
}

static Report BuildByStore(ReportDefinition schema, DataSourceRegistry registry)
{
    var stores = schema.DataSources.Single(source => source.Name == "Stores");
    var plan = ReportBlueprint.Suggest("Stores", ReportTemplate.MasterDetail, PageSetup.A4Portrait, stores)
        .WithColumns(new BlueprintColumn("Name", "Store"))
        .WithItems("StoreSales", new("Category"), new("Amount", "Revenue", "N2", 40, HorizontalAlignment.Right))
        .WithRowCount();
    return ReportBuilder.FromBlueprint(plan, schema, registry);
}
```

Use `WithTotal("Amount", count: true)` para contar valores não nulos. `WithRowCount()` inclui as linhas com valor nulo. `Validate` devolve `width.overflow` quando falta espaço e `child.required` quando nenhum campo filho foi escolhido.

## P1.4C na prática

### Montar uma matriz com duas medidas

1. Abra o exemplo 23 no Designer. Em **Novo relatório**, escolha **Matriz** e selecione a fonte `Sales`. A fonte da matriz é a que contém os registros a agregar.
2. No modo consolidado, use `StoreId` em **Linhas** e `Month` em **Colunas**. Adicione níveis pelos botões de cada eixo, do mais externo ao mais interno. Um campo só pode pertencer a um eixo. Use **Decrescente** para inverter o sentido de cada nível.
3. Em **Valores**, selecione `Amount`, **Soma**, título `Revenue` e formato `N2`. Adicione outro valor, selecione **Todas as linhas** e informe o título `Orders`. As setas trocam a ordem das medidas. Contar registros equivale a contar pedidos somente quando há um registro por pedido.
4. Habilite os totais dos dois eixos. Com um nível, o Tablix exibe o total geral. Com mais níveis, também calcula os subtotais externos. A largura mínima sugerida é 18 mm. Use zero para comprimir todas as colunas na página ou um valor positivo para permitir a continuação horizontal.
5. Confira na prévia os valores 20,00 e 31,50 e as contagens 2 e 1. O total consolidado é 51,50 em três registros. Volte e escolha **Por mestre** com `StoreSales`, título `Name` e `Category` nas linhas. Central e North passam a ter matrizes separadas. West mantém o título mesmo sem vendas.
6. Ao criar o documento, o resultado é um Tablix editável. Os campos e medidas podem ser alterados no editor de matriz. O filtro da matriz é combinado com o da fonte por `and`, com parênteses em cada condição.

### Code First

O exemplo utiliza a definição e o registro de fontes da aplicação com o mesmo esquema do exemplo 23. Importe também `Reporting.Elements` para acessar `TablixAggregation`.

```csharp
static Report BuildMatrix(ReportDefinition schema, DataSourceRegistry registry, bool perStore)
{
    var plan = new ReportBlueprint("Sales", ReportTemplate.Matrix, PageSetup.A4Portrait, "Sales")
        .WithMatrix(
            [new(perStore ? "Category" : "StoreId")],
            [new("Month")],
            new("Amount", "Revenue", Format: "N2"),
            new(null, "Orders", TablixAggregation.Count))
        .WithMatrixTotals(rows: true, columns: true);

    if (perStore)
        plan = plan.ForMaster("Stores", "StoreSales", "Name");

    return ReportBuilder.FromBlueprint(plan with { MinColumnWidthMm = 18 }, schema, registry);
}
```

Para contar apenas registros cujo identificador esteja preenchido, substitua o campo nulo por um nome de campo da fonte. Com `TablixAggregation.Count`, valores nulos são ignorados. Zero é um valor presente. A contagem não remove duplicatas. Para campos numéricos de tipo desconhecido, confirme a soma com `ConfirmNumeric: true`. A confirmação não autoriza soma de texto.

A opção por mestre exige uma relação sem ambiguidade e chaves disponíveis no esquema. O detalhe da matriz consolidada não tem fonte própria e é executado uma vez. No modo vinculado, ele percorre a fonte mestre. O título de total geral é gravado no idioma de autoria do Designer. No Code First, personalize `MatrixGrandTotalLabel` quando necessário.

## P3.5B na prática

### B.1 · Etiquetas

Abra **Novo relatório → Etiquetas**. Marque os campos na ordem de impressão. Os modelos A4 em retrato oferecem 2 × 7 ou 3 × 8 posições. São exemplos genéricos de folha, sem correspondência garantida com um fornecedor. Personalize as quatro margens, a altura, o número de colunas e os dois espaçamentos. A miniatura usa a escala do papel e mostra a largura útil de uma etiqueta e o número de posições completas. O fluxo percorre cada coluna de cima para baixo e muda de folha após a última posição.

A área útil desconta as margens e os intervalos entre as colunas. O intervalo vertical só se aplica entre etiquetas. O logotipo reserva 9 mm de altura. Se o conteúdo não couber, reduza o número de campos, aumente a altura ou use a apresentação compacta. Confira textos longos na prévia, pois o espaço da etiqueta é fixo.

### B.2 · Comprovantes

Escolha uma bobina de 58 ou 80 mm. Com margens de 3 mm nos dois lados, sobram 52 ou 74 mm para desenhar. A altura acompanha os itens. O PDF do Skia arredonda a caixa de mídia para pontos inteiros. Uma bobina nominal de 58 mm corresponde a 164 pontos, aproximadamente 57,86 mm. Para impressão física configure o papel no driver, desative o ajuste automático de escala e valide a área imprimível do equipamento.

### B.3 · Fatura comercial

É possível trabalhar com uma fonte de itens e uma soma geral ou vincular os itens a cada registro mestre. Preencha emitente, número e cliente para incluir textos fixos no cabeçalho do relatório. Para títulos variáveis por pedido, selecione os campos correspondentes no mestre. A fatura é um documento comercial de exemplo e não possui finalidade fiscal.

No exemplo 23, use `Stores` e selecione `Name`. Em **Relação**, escolha `StoreSales` e indique `Amount` em **Valor do item**. Nos campos filhos, mantenha as colunas desejadas e ajuste títulos, formatos e larguras. Os valores de linha devem representar o montante de cada item, já considerando a quantidade. O rodapé usa `Sum(Fields.Amount, 'Items')` para somar apenas os itens associados ao mestre atual. A loja sem itens apresenta total zero. A opção de registros atuais como itens volta ao modo de soma geral.

### B.4 e B.5 · Identidade visual e apresentação

Os três modelos usam os estilos nomeados `Heading`, `Body` e `Total`. Escolha fonte, cor de destaque e logotipo. No Designer, use PNG ou JPEG de até 4 MB e 16 megapixels. A imagem é incorporada ao relatório. A apresentação **Corporativa** destaca títulos, a **Compacta** reduz fonte e altura das linhas e a **Econômica** elimina os fundos e usa texto preto. A imagem original continua colorida quando fornecida.

### Code First

O exemplo recebe o esquema da aplicação com as fontes `Stores` e `Sales` do exemplo 23 e os bytes de uma imagem PNG ou JPEG válida. Use os espaços de nomes do exemplo anterior e `Reporting.Styling`. O mesmo objeto de identidade pode ser reaproveitado em outras definições.

```csharp
static Report[] BuildDocuments(ReportDefinition schema, DataSourceRegistry registry, byte[] logo)
{
    var identity = new ReportIdentity(
        FontFamily: "Arial",
        Accent: Color.FromRgb(35, 78, 121),
        Presentation: ReportPresentation.Corporate,
        Logo: new(logo));

    var labels = new ReportBlueprint("Labels", ReportTemplate.Labels, PageSetup.A4Portrait,
        "Sales", ["Category", "Amount"])
        .WithLabels(LabelStock.ThreeByEight)
        .WithIdentity(identity);

    var receipt = new ReportBlueprint("Receipt", ReportTemplate.Thermal, PageSetup.A4Portrait,
        "Sales", ["Category", "Amount"], Total: "Amount")
        .WithReceipt(58, marginMm: 3)
        .WithIdentity(identity with { Presentation = ReportPresentation.Compact });

    var invoice = new ReportBlueprint("Invoice", ReportTemplate.Invoice, PageSetup.A4Portrait,
        "Stores", ["Name"])
        .WithInvoice("Northwind", "INV-001", "Partner")
        .WithInvoiceItems("StoreSales", "Amount", new("Category"),
            new("Amount", "Value", "C2", 40, HorizontalAlignment.Right))
        .WithIdentity(identity);

    return new[] { labels, receipt, invoice }
        .Select(plan => ReportBuilder.FromBlueprint(plan, schema, registry)).ToArray();
}
```

Para criar um tamanho próprio, use `LabelStock` com unidades `Unit.FromMm` e margens `Thickness`. O cálculo `LabelStock.RowsPerColumn(plan.Page) * plan.Page.Columns` informa a capacidade da folha. Use `plan.Validate(schema.DataSources)` antes de criar o relatório para exibir os diagnósticos na aplicação.

## P1.4D na prática

### D.1 e D.2 · Amostra e execução completa

Em **Novo relatório**, selecione um modelo com dados, configure a fonte, os campos e o layout e escolha **Prévia**. O assistente solicita os parâmetros visíveis, respeitando os valores padrão, as listas dependentes e os campos obrigatórios. O botão **Parâmetros** permite alterá-los. Os valores digitados são usados apenas nessa revisão e não são persistidos no arquivo. O modelo em branco continua com criação direta.

Por padrão a prévia consome até 100 registros de cada fonte usada. O aviso indica que os totais são parciais, mesmo se a fonte devolver menos registros. **Limite da amostra atingido** significa que a leitura parou no limite. Não se lê um registro extra para confirmar se há mais dados. O contador é anterior aos filtros do relatório. Em mestre-detalhe cada fonte tem seu próprio limite, portanto podem faltar itens de um mestre. A ordem é a de leitura do provedor.

O limite atua na enumeração dos registros. Provedores que carregam tudo antes de entregar a primeira linha, consultas de opções dos parâmetros e o trabalho realizado no servidor de banco de dados podem exigir limites próprios. O host mantém os limites globais de `PreviewLimits` nas duas modalidades.

```razor
@using Reporting.Designer.Blazor.Features.Creation

<ReportDesigner WizardPreview="@(new WizardPreviewPolicy(
    SampleRows: 100, AllowFullRun: true, AllowCreateWithoutData: false))" />
```

`AllowFullRun` é falso por padrão. Habilite-o para oferecer **Executar com todos os registros**. `AllowCreateWithoutData` é verdadeiro por padrão e permite criar diretamente a partir do layout validado. Ao desativá-lo, os modelos com dados exigem uma prévia bem-sucedida com registros na fonte principal. Isso não substitui controle de acesso no provedor.

### D.3 e D.4 · Diagnóstico e conclusão

- Corrija erros estruturais antes de criar. Um campo inválido no filtro é indicado junto à expressão. O analisador verifica o espaço útil e o layout.
- A prévia diferencia fonte indisponível, ausência de registros, acesso negado, falha na expressão e limite de paginação. Falhas desconhecidas não expõem mensagens internas do provedor.
- Use **Parar prévia**, **Gerar amostra** ou **Voltar** para corrigir a configuração. Uma resposta atrasada não pode substituir a execução atual.
- Abra **Revisar configurações** para conferir os campos ou eixos da matriz, filtro e vínculo. **Criar** abre a definição validada em uma nova guia. A amostra e o documento temporário não são incorporados ao relatório.

### D.5 · Code First e validação integrada

O Code First pode usar a mesma sessão de leitura e o mesmo paginador. Crie uma sessão por execução. Use `new PreviewDataSession(null)` somente quando a aplicação autorizar a leitura completa.

```csharp
using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.DataSources;
using Reporting.Layout;

static async Task<PreparedReport> PreviewAsync(
    ReportBlueprint plan, ReportDefinition schema, DataSourceRegistry registry,
    IReadOnlyDictionary<string, object?> values, PaginationLimits limits,
    CancellationToken token)
{
    var sample = new PreviewDataSession(100);
    var report = ReportBuilder.FromBlueprint(plan, schema, sample.Wrap(registry));
    return await new ReportPaginator().PrepareAsync(new PaginationRequest
    {
        Definition = report.Definition,
        DataSources = report.DataSources,
        Parameters = values,
        Limits = limits
    }, cancellationToken: token);
}
```

O chamador deve liberar o `PreparedReport` com `using`. Consulte `sample.Counts` e `sample.ReachedLimit` após a preparação para identificar a amostra em uma interface própria. Para a geração definitiva, reutilize a definição e o registro original de fontes.

No exemplo Blazor Server, carregue **100k · Amostragem**, abra **Novo relatório** e selecione **Tabular**. Use `Orders` para testar 100 mil registros, preencha **Loja** e confira a contagem da amostra. Interrompa uma execução completa, volte e troque para `Empty` para conferir o estado vazio. Os dados são sintéticos e gerados sob demanda.

## P3.5C na prática

### C.1 · Contratos e descoberta

A biblioteca [Reporting.Samples.OrderTemplates](../samples/Reporting.Samples.OrderTemplates) referencia somente o projeto Code First. Os contratos ficam em [Reporting.Authoring](../src/Reporting.Core/Authoring/Templates) no Core. A biblioteca pode ser usada em um processo sem interface gráfica.

Cada `ReportTemplateDescriptor` declara um ID estável, título, categoria, descrição, origem e miniatura. Use uma chave como `sales.order` e mantenha-a independente do idioma. A galeria pesquisa também pela origem e pelo ID. Títulos iguais são permitidos. Se dois registros disputarem o mesmo ID, sem distinguir maiúsculas de minúsculas, a galeria informa o conflito e oculta os dois. Os IDs `builtin.*` dos modelos internos têm precedência. Corrija o registro na aplicação.

A miniatura é uma ilustração local escolhida pelo enum `ReportTemplate`. O cartão não interpreta HTML nem carrega imagens remotas. Use chaves traduzidas pelo catálogo do host para os textos do Designer. Para o conteúdo impresso, o exemplo usa os recursos `OrderText.resx` e `OrderText.pt-BR.resx` da biblioteca. O arquivo gerado mantém o texto no idioma em que foi criado.

### C.2 · Registrar um modelo pronto

Adicione a referência à biblioteca e registre as implementações no host antes de construir a aplicação.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Reporting.Authoring;
using Reporting.Samples.OrderTemplates;

builder.Services.AddSingleton<IReportTemplateProvider, PurchaseOrderTemplates>();
builder.Services.AddSingleton<IReportWizard, SalesOrderWizard>();
```

Em **Novo relatório**, pesquise por **Pedido**. Escolha **Pedido · Compras** para abrir o formulário A5. Defina o nome e clique em **Criar**. Cada `ReportStarter` fornece uma fábrica que cria uma nova definição quando o cartão é escolhido. O exemplo [PurchaseOrderTemplates](../samples/Reporting.Samples.OrderTemplates/PurchaseOrderTemplates.cs) usa somente bandas, rótulos e linhas. Não há leitura de dados para listar os cartões.

### C.3 · Registrar um assistente parametrizado

O [SalesOrderWizard](../samples/Reporting.Samples.OrderTemplates/SalesOrderWizard.cs) usa o layout tabular e exige ao menos um campo numérico selecionado. Para experimentar no exemplo Blazor Server, carregue **23 · Sales by store**, abra **Novo relatório**, escolha **Pedido · Vendas** e selecione `Sales`. Mantenha `Amount` marcado. Informe o número do pedido e escolha se deseja incluir a linha de aprovação. Confira a prévia e clique em **Criar**.

Para implementar outro gerador, defina `Descriptor`, escolha em `Layout` o conjunto de editores nativos de um modelo com dados e declare `Options` com chaves únicas. `new WizardOption("number", "Order number", Required: true)` solicita texto obrigatório. `new WizardOption("approval", "Include approval line", ToggleDefault: true)` exibe uma caixa de seleção inicialmente marcada. `RequiresNumericField` verifica o tipo no esquema sem consultar registros. Implemente `Generate` usando o plano e os valores validados. Use rótulos para texto literal do usuário. Não transforme esse texto em expressões ou scripts.

Os valores de construção são independentes dos parâmetros de execução. Cada assistente mantém seu próprio rascunho. Registre como singleton apenas implementações sem estado de edição ou dados privados de sessão.

### C.4 · Usar os mesmos modelos no Code First

```csharp
using Reporting.Authoring;
using Reporting.CodeFirst;
using Reporting.DataSources;
using Reporting.Paper;
using Reporting.Samples.OrderTemplates;

var rows = new[] { new { Product = "Pencil", Amount = 3.50m } };
var source = ReportBuilder.Create("Catalog").DataSource("Sales", rows).Build();
var starter = new PurchaseOrderTemplates().Templates.Single();
var form = ReportBuilder.FromTemplate(starter, new DataSourceRegistry());

var plan = ReportBlueprint.Suggest("Order", ReportTemplate.Tabular,
    PageSetup.A4Portrait, source.Definition.DataSources.Single());
var values = new Dictionary<string, string>
{
    ["number"] = "SO-843",
    ["approval"] = bool.FalseString
};
var order = ReportBuilder.FromWizard(new SalesOrderWizard(), plan,
    source.Definition, values, source.DataSources);
var pages = await order.PaginateAsync();
```

`FromWizard` aplica a validação do plano e das opções usada pelo Designer. Valores obrigatórios ausentes, chaves desconhecidas e valores booleanos inválidos geram `ArgumentException` antes da geração. Para obter diagnósticos sem gerar o relatório, use `plan.Validate(schema.DataSources)` e `wizard.CheckOptions(plan, schema, values)`.

### C.5 · Reabrir, editar e gerar sem o provedor

Use o menu **Arquivo** para baixar o pacote `.omnireport` ou o documento `.omnireport.json`. Abra as duas cópias e edite os títulos em guias diferentes. A alteração de uma cópia não modifica a outra.

O resultado é uma definição comum. O carregamento não procura nem executa a fábrica ou o gerador de origem. A aplicação continua responsável por fornecer os registros da fonte `Sales` para executar o pedido de vendas e por registrar o catálogo de eventuais componentes externos. Os dois exemplos usam apenas elementos nativos. Os [testes integrados](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Creation/ExternalTemplateTests.cs) cobrem os dois formatos, edição sem o provedor, paginação e PDF.

## Qualidade e limites

- Em cada entrega, código e testes em inglês, documentação em português e catálogos en e pt-BR. Razor, C# e CSS separados. Regras de geração independentes da interface, organização por funcionalidade e uma classe por arquivo.
- Validar no navegador a 390, 768 e 1.366 px, temas claro e escuro, teclado, toque, retorno de foco e textos longos. Usar os padrões visuais da Caixa de Ferramentas. Em telas estreitas, uma etapa por vez e prévia em tela inteira.
- Comparar definições equivalentes ignorando identificadores gerados e validar valores, vínculos, geometria e páginas. Voltar ao Designer para edição após criar. Não serializar dados de amostra, senhas ou valores de parâmetros privados.
- Fora da proposta inicial ficam reconstrução automática de documentos já editados, marketplace remoto, novos conectores, nova linguagem de modelos, alterações do REPDOC e publicação NuGet. O catálogo inicial é local ou fornecido pelo host.

**Próximo lote proposto** · P1.5, com foco nas fontes de dados do Designer.
