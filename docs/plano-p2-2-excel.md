# P2.2 · Planilhas para apresentação e análise

**Etapas A, B, C, D e E implementadas** · Base [fcc1757](https://github.com/afernandes/Omni.Report/tree/fcc1757b63dab26a0a46b7b674de63e752de3850) · [Roadmap](../ROADMAP.md)

## Direção do produto

Manter uma entrada Excel no Viewer, com **Layout do relatório** como padrão e **Dados para análise** quando existir uma projeção autorizada. O primeiro modo parte das páginas preparadas. O segundo recebe um conjunto de colunas e linhas lógicas definido pelo autor e permitido pelo host. Ambos geram XLSX. O primeiro preserva a estrutura visual que o Excel consegue representar. O segundo prioriza filtragem, ordenação, fórmulas do usuário e tabelas dinâmicas.

## Diagnóstico anterior à etapa A

Em uma execução local do [exemplo 01](../samples/Reporting.Samples.CodeFirst/Reports/Sample01_VendasPorCliente.cs), a leitura do XLSX gerado com ClosedXML mostrou uma página, uma aba, `SplitRow = 1` e `AutoFilter = false`. A primeira linha continha o título, a segunda o período, a terceira os nomes das colunas e a quarta o cliente. A quinta linha continha a descrição e três números. Os 26 testes de `Reporting.Output.Excel.Tests` passaram. A inspeção foi programática, sem abrir o Excel de desktop.

- [ExcelExporter](../src/Output/Reporting.Output.Excel/ExcelExporter.cs) recebe `RenderedReport`, cria um `XLWorkbook`, projeta a grade em uma aba, congela uma linha, ajusta larguras e salva. [AsyncExport](../src/Output/Reporting.Output/AsyncExport.cs#L47) usa memória intermediária para a cópia assíncrona. Escrita assíncrona e consumo limitado de memória são metas distintas.
- [LayoutPrimitiveGrid](../src/Reporting.Document/Tabular/LayoutPrimitiveGrid.cs) classifica a primeira linha como cabeçalho e usa texto para identificar subtotais e grupos. Esse comportamento não deve controlar filtros, agrupamento ou separação de abas. A grade é compartilhada com outras saídas.
- [DrawTextPrimitive](../src/Reporting.Document/Primitives/DrawTextPrimitive.cs) já distingue texto, valor original, fórmula explícita e geometria de célula. [ExcelTableAppearance](../src/Output/Reporting.Output.Excel/ExcelTableAppearance.cs) trata estilos e mesclagens. [ExcelFormattedText](../src/Output/Reporting.Output.Excel/ExcelFormattedText.cs) trata trechos. Preservar esses recursos e os avisos de perda de fidelidade.
- O [leitor sequencial](../src/Reporting.Layout/Pagination/PaginationSession.Sequential.cs) tem restrições de agrupamento, ordenação, fontes e expressões. O custo de ler e ordenar os dados deve ser medido separadamente do custo de escrever a planilha.

## Referências de mercado

Comparação documental das opções de relatórios. Não foram executados os produtos concorrentes.

| Produto | Comportamento documentado | Lição para o Omni.Report |
| --- | --- | --- |
| [FastReport .NET](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/PreviewPrintExport/Export/ExportToExcel2007.html) | Alterna fidelidade e redução de linhas e colunas. Permite dividir por página ou por grupo. | Separar divisão por grupo da paginação física. |
| [DevExpress Reporting](https://docs.devexpress.com/XtraReports/6284/feature-guide-to-devexpress-reports/store-and-distribute-reports/export-reports/export-to-xlsx) | Permite exportar o valor de um campo vinculado e escolher a distribuição de páginas. A exportação visual pode gerar colunas extras e mesclagens. | Separar valor, texto exibido e formato numérico. |
| [Telerik Reporting](https://www.telerik.com/products/reporting/documentation/styling/rendering-and-paging/design-considerations-for-report-rendering/excel-rendering-design-considerations) | Usa uma aba por padrão e admite divisão por quebra. Documenta o efeito de células mescladas na ordenação. | Manter uma área retangular, sem mesclas, no modo analítico. |
| [Stimulsoft Reports](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.Programming.Manual/Engine/Exports/Spreadsheets/Excel_2007_2010) | Permite exportar componentes das bandas de dados, reduzir cabeçalhos repetidos e separar páginas por aba. | Oferecer uma escolha simples, com o escopo dos dados visível. |

## Exemplo de uso e comportamento esperado

No exemplo 01, **Layout do relatório** mantém o título, o período, as seções de clientes e os totais. O congelamento automático fixa o bloco até a linha 3, pois o Excel congela todas as linhas acima da divisão. Quando não houver cabeçalho reconhecido, o modo automático deixa a planilha sem congelamento. Oferecer também desativado e quantidade explícita.

**Dados para análise** gera `Cliente`, `Produto`, `Quantidade`, `Preço unitário` e `Total` na linha 1. O nome do cliente se repete em cada venda. Cada linha representa uma venda. Títulos de página, subtotais e totais gerais ficam fora dos registros para evitar dupla contagem. Aplicar filtro na tabela e congelar a linha 1. Se solicitado, dividir por cliente com a mesma estrutura em cada aba.

| Entrada disponível | Layout | Dados |
| --- | --- | --- |
| Relatório com definição e execução autorizada | Sim | Somente projeções declaradas e permitidas |
| Prévia limitada | Apenas as páginas disponíveis | Exigir ação explícita para nova execução integral, com nova autorização |
| REPDOC, Canvas ou documento preparado isolado | Sim, conforme as primitivas disponíveis | Indisponível sem projeção explícita fornecida pelo host |
| Tablix com várias medidas | Manter matriz e mesclagens representáveis | Escolher matriz retangular ou registros normalizados quando a projeção existir |

## Plano de implementação

### A · Contratos e correções de layout (concluída)

1. **A.1**. Criar testes de caracterização com o exemplo 01, cabeçalho duplo, relatório sem cabeçalho e Tablix largo. Cobrir os nomes das abas, valores, formatos e avisos. Preservar o registro `UseExcelOutput` e o identificador `xlsx`.
2. **A.2**. Identificar o papel de cada linha na composição do relatório, distinguindo título, cabeçalhos de coluna, detalhe, grupo e total. Usar metadados de origem quando disponíveis. Evitar decisões baseadas em palavras como “Total”. Testar páginas repetidas e títulos traduzidos. Se novos dados precisarem ser gravados em REPDOC, avaliar o contrato separadamente antes de mudar o formato.
3. **A.3**. Corrigir o congelamento automático, normalizar nomes de abas e separar valor e formatação. Manter `decimal` nos cálculos, respeitar cultura e formato do campo e preservar identificadores como `001`. Evitar moeda fixa em reais. Verificar o valor e o código de formato após reabrir a planilha.

**Aceite**. No exemplo 01 o cabeçalho continua visível após a rolagem. Um documento sem cabeçalho não perde a primeira linha para o congelamento. Permanecem válidos os testes de fórmulas, Rich Text, quebras e Tablix.

#### Como usar a etapa A

O Designer e o Code First passam pelo mesmo paginador. Em ambos, use o cabeçalho do relatório para o título e o cabeçalho da página para os nomes das colunas. O Tablix informa quais linhas pertencem ao cabeçalho mesmo quando está dentro de outra banda. A planilha fixa os títulos e o bloco de cabeçalho consecutivo no início da primeira página. Se encontrar um detalhe antes do cabeçalho, não fixa a linha. Cabeçalhos repetidos em páginas posteriores permanecem na planilha sem ampliar a área congelada.

No [exemplo 01](../samples/Reporting.Samples.CodeFirst/Reports/Sample01_VendasPorCliente.cs), o relatório declara `pt-BR`. No Designer, informe `{Fields.PrecoUnitario:C}` na expressão da caixa de texto. No Code First, a chamada equivalente é `.Text("{Fields.PrecoUnitario:C}")`. A célula C5 guarda o número `2,50` com formato `"R$" #,##0.00`. A expressão `{Fields.Quantidade:N2}` mantém duas casas sem símbolo monetário. Para um identificador como `001`, forneça uma string na fonte de dados.

```csharp
using Reporting.Hosting;
using Reporting.Output.Excel;

var options = new ExcelExportOptions
{
    SheetName = "Sales",
    FreezeHeader = true,
    FrozenRowCount = null
};
builder.Services.AddReporting(reporting => reporting.UseExcelOutput(options));
```

Em uma aplicação sem registro de serviços, use o mesmo objeto de opções ao exportar uma instância `report` de `Reporting.CodeFirst.Report`.

```csharp
var rendered = await report.PaginateAsync();
await using var output = File.Create("Sales.xlsx");
await new ExcelExporter(options).ExportAsync(rendered, output);
```

- `FrozenRowCount = null` seleciona o modo automático. Um inteiro positivo fixa até essa quantidade de linhas existentes. Zero ou `FreezeHeader = false` desativa o congelamento. O segundo tem precedência.
- O nome da aba usa `SheetName` ou o nome do relatório. Caracteres proibidos viram sublinhados. A normalização limita o nome a 31 unidades UTF-16 sem dividir pares substitutos e usa `Report` se o resultado ficar vazio.
- O formato embutido na expressão prevalece sobre a propriedade `Format`. A tradução cobre `C`, `N`, `F`, `P`, `D` numérico, máscaras numéricas simples e padrões de data e hora compatíveis. Símbolo monetário, posição e precisão usam a cultura do relatório. Separadores visíveis dependem das configurações do Excel. Formatos sem tradução conservam o tipo com a apresentação padrão do Excel. Valores decimais que perderiam precisão na conversão de 15 dígitos ficam em texto.
- `LayoutPrimitiveGrid.BuildSemantic` utiliza os papéis informados pela composição. As outras saídas continuam usando a grade anterior. O cache temporário preserva os papéis, os formatos e o nome da cultura. Esses campos ficam fora do contrato portátil. Um REPDOC v4 reaberto ou desenho de Canvas sem essas informações não permite deduzir o cabeçalho ou a moeda. Use a contagem explícita para fixar linhas nesse caso.

#### Validação do exemplo 01

Gerei uma planilha a partir do Code First e outra após carregar, salvar e reabrir a definição com `DesignerState`. As 56 células preenchidas coincidiram em endereço, valor, tipo e formato na leitura com ClosedXML. No Excel 16.0, após rolar a área inferior até a linha 12, as linhas 1 a 3 permaneceram fixas nos dois arquivos. A célula C5 exibiu `R$ 2,50` com valor numérico `2,5`.

### B · Dados para análise (concluída)

1. Definir uma projeção nomeada com colunas, títulos, tipos, formatos, expressões e ordem. Começar pelo detalhe de uma única fonte. Permitir selecionar as colunas no Designer e declarar a mesma configuração pelo Code First. Salvar somente a configuração nos formatos nativos.
2. Reaproveitar a avaliação do relatório para parâmetros, campos calculados, filtros, ordenação e visibilidade dos registros. Evitar uma segunda implementação dessas regras no projeto Excel. Os campos exportáveis precisam de autorização específica do host. Não incluir automaticamente campos técnicos, ocultos ou mascarados.
3. Criar uma capacidade adicional para exportar linhas tipadas. Preservar `IReportExporter` para documentos paginados. O provedor de dados recebe o contexto da execução e o destino. O módulo de dados não depende de ClosedXML. Usar inicialmente a mesma biblioteca para validar a semântica.
4. Gerar cabeçalhos únicos, filtros, faixa contínua sem mesclagens e formatação de datas, números, booleanos e nulos. Células com texto iniciado por `=`, `+`, `-` ou `@` continuam texto. Fórmula somente por metadado explícito e autorização.

**Aceite**. Designer e Code First produzem os mesmos registros, tipos e soma. Conferir nulos, zeros à esquerda, inteiros extensos, datas e valores monetários. Se o vínculo foi revogado ou a projeção não puder reproduzir a regra do relatório, interromper com diagnóstico. Não consultar a fonte bruta como alternativa.

#### Configuração no Designer

1. Vincule a banda **Detalhe** a uma fonte de dados. O exemplo **01 · Vendas** já está configurado.
2. Abra **Dados → Dados para análise** e informe o nome da projeção. O nome é usado como sugestão para a aba.
3. Clique nos campos que deseja incluir ou em **+ Expressão**. Selecione uma linha da lista e ajuste título, expressão escalar, tipo e formato. O botão **fx** abre o editor de expressões. Use `Fields.PrecoUnitario` como expressão e `C2` como formato, em campos separados.
4. Use as setas para ordenar as colunas. Para remover uma coluna, use o botão × da linha. **Aplicar** registra a alteração no histórico do Designer. **Cancelar** descarta o rascunho. **Remover projeção** desativa essa declaração.
5. Salve o relatório. A projeção é preservada em `.omnireport`, `.omnireport.json`, REPX e REPJSON. A declaração contém somente configuração. As permissões e os resultados pertencem à execução.

O seletor de modo no Viewer e na prévia faz parte da etapa E. Nesta etapa o aplicativo solicita a exportação pela API. O comando Excel existente continua gerando a planilha de layout.

#### Configuração no Code First

O [exemplo 01](../samples/Reporting.Samples.CodeFirst/Reports/Sample01_VendasPorCliente.cs) usa a mesma declaração da guia Dados. Para definir uma projeção em outro relatório, adicione a chamada a seguir ao encadeamento do `ReportBuilder`, antes de `Build()`. Os tipos ficam em `Reporting.Data`.

```csharp
.Analysis("Vendas", "Vendas",
    new AnalysisColumn("Cliente", "Fields.Cliente", AnalysisValueType.Text),
    new AnalysisColumn("Produto", "Fields.Produto", AnalysisValueType.Text),
    new AnalysisColumn("Quantidade", "Fields.Quantidade", AnalysisValueType.Number, "N2"),
    new AnalysisColumn("Preço unitário", "Fields.PrecoUnitario", AnalysisValueType.Number, "C2"),
    new AnalysisColumn("Total", "Fields.Total", AnalysisValueType.Number, "C2"))
```

#### Executar com autorização

Exemplo executável em um projeto que referencia o exemplo Code First e `Reporting.Output.Excel`. Aqui a aplicação conhece a definição confiável, os dados locais e a lista autorizada. A função de autorização roda para cada coluna antes de abrir as fontes.

```csharp
using Reporting;
using Reporting.Data;
using Reporting.Output;
using Reporting.Output.Excel;
using Reporting.Samples.CodeFirst.Reports;

var report = Sample01_VendasPorCliente.Build();
var trusted = report.Definition;
var permitted = new HashSet<string>(StringComparer.Ordinal)
{
    "Fields.Cliente", "Fields.Produto", "Fields.Quantidade",
    "Fields.PrecoUnitario", "Fields.Total"
};

bool Allow(ReportDefinition definition, AnalysisColumn column) =>
    definition == trusted && permitted.Contains(column.Expression);

var table = await report.ProjectAsync(Allow);
IAnalysisExporter exporter = new ExcelExporter();
await using var output = File.Create("Vendas.xlsx");
await exporter.ExportAnalysisAsync(table, output);
```

Para uma definição do Designer, carregue-a com o serializador correspondente, associe o registro de fontes no host e use `new Report(definition, registry)` em `Reporting.CodeFirst`. Também é possível chamar `new ReportPaginator().ProjectAsync(request, Allow, cancellationToken)` com um `PaginationRequest` de `Reporting.Layout` para informar funções, parâmetros e limites. A API `ValidateAnalysis` permite conferir a configuração sem abrir a fonte.

**Atenção ao limite de confiança.** Em produção, consulte a versão aprovada e os direitos do usuário no servidor. Não use o próprio arquivo recebido como referência de confiança. Confira a origem, o vínculo, os campos calculados, as expressões completas e os filtros de acesso. Autorizar somente pelo título ou nome da projeção permitiria substituir a expressão. Um campo mascarado no layout exige uma expressão de saída aprovada com o mesmo mascaramento. O catálogo também verifica a permissão de execução a cada consulta. A revogação interrompe a operação, mesmo que exista uma fonte local homônima.

#### Resultado e limites da etapa B

- Cada chamada a `ProjectAsync` inicia uma execução explícita. O paginador aplica parâmetros, filtros, ordenação, agrupamento, campos calculados, variáveis e visibilidade do detalhe. A planilha recebe uma linha por detalhe visível. Cabeçalhos impressos, rodapés e totais das bandas ficam de fora.
- A planilha tem uma única faixa com autofiltro, sem mesclagens. Títulos repetidos recebem sufixos como `(2)`. Por padrão a linha 1 fica congelada. Use `FreezeHeader = false` para desativar. A quantidade explícita de linhas da etapa A é uma opção de layout.
- Nulos geram células vazias. Use `Text` para preservar identificadores, `Integer` para inteiros, `Number` para valores numéricos, `Boolean` para valores lógicos e `DateTime` para datas. `Auto` mantém o tipo escalar. Incompatibilidades geram diagnóstico. Texto iniciado por `=`, `+`, `-` ou `@` permanece texto mesmo com `EmitFormulas` ligado.
- Há uma projeção nomeada por relatório nesta etapa. Para uma projeção de detalhe, a execução exige uma única fonte declarada e vinculada ao detalhe, sem relações, subdetalhe, Tablix ou sub-relatório. Referências a páginas e a valores de controles físicos são rejeitadas. Prévias limitadas e arquivos REPDOC isolados não fornecem essa execução.
- A chamada a `ProjectAsync` materializa os registros. O limite por planilha é de 16.384 colunas e 1.048.575 registros mais o cabeçalho. Para leitura sequencial, veja a etapa D.

#### Validação da projeção do exemplo 01

A planilha contém 10 vendas e 5 colunas, com filtro em `A1:E11` e a primeira linha congelada. Comparei os arquivos após carregar e salvar a definição pelo Designer nos quatro formatos. As 55 células preenchidas coincidiram com o Code First em valor, tipo, formato e endereço. No Excel 16.0, o total foi R$ 337,70. Ao filtrar `Cliente` por `Ana Beatriz`, restaram 3 registros com subtotal de R$ 88,10.

### C · Abas, grupos e Tablix (concluída)

1. Layout em uma aba ou uma aba por página. Dados em uma aba ou por chave de grupo declarada. Tratar nomes vazios, caracteres inválidos, colisões, limite de 31 caracteres e limites configuráveis de quantidade de abas.
2. Para o Tablix, projetar os dados antes da divisão em páginas. Em uma matriz com duas medidas, a forma normalizada terá, por exemplo, `Loja`, `Produto`, `Período`, `Quantidade` e `Receita`. Uma linha por combinação lógica. A forma retangular usa nomes de colunas únicos. Não duplicar cabeçalhos, células ou totais pela divisão horizontal da matriz.
3. Conferir matrizes consolidadas e por mestre. Tratar explicitamente relatórios com várias regiões ou subdetalhes. Não forçar uma junção implícita de conjuntos independentes.

**Aceite**. A soma das abas corresponde ao consolidado. Mudar o tamanho do papel não altera os dados analíticos. Verificar grupos homônimos, matrizes largas e repetição de linhas ou colunas.

#### Uma aba por página

A aplicação escolhe a divisão do layout na exportação para ambas as formas de autoria. Por padrão, as páginas ficam juntas. Com os namespaces da etapa B e o [exemplo 24](../samples/Reporting.Samples.CodeFirst/Reports/Sample24_PaginatedSalesMatrix.cs), use o seguinte código.

```csharp
var report = Sample24_PaginatedSalesMatrix.Build(byStore: true);
var pages = await report.PaginateAsync();
var exporter = new ExcelExporter(new ExcelExportOptions
{
    SheetPerPage = true,
    MaxWorksheets = 256
});
File.WriteAllBytes("Pages.xlsx", exporter.ExportToBytes(pages));
```

#### Uma aba por grupo

No Designer, abra **Dados → Dados para análise → Divisão em abas**. Escolha a coluna Cliente no exemplo 01 ou **Aba única** para voltar ao padrão. Registros com a mesma chave ficam juntos mesmo em páginas diferentes. A ordem das abas segue a primeira ocorrência da chave.

No Code First, acrescente `.AnalysisGroupBy(0)` à declaração `.Analysis(...)` da etapa B para agrupar pela primeira coluna da projeção. Execute `ProjectAsync(Allow)` e `ExportAnalysisAsync` como na etapa B. Adapte a autorização à definição aprovada, incluindo a chave, a relação mestre, as dimensões e cada medida. A divisão por grupo independe de `SheetPerPage`.

Nos dois modos, `MaxWorksheets` limita o número de abas a 256 por padrão. Exceder o limite interrompe a exportação antes de gravar o arquivo. O exportador ajusta nomes vazios, caracteres inválidos e títulos com mais de 31 caracteres. Nomes que coincidirem após o ajuste recebem sufixos como `(2)`, mantendo os grupos separados.

#### Escolha do Tablix

No Designer, selecione **Região da matriz** e **Formato dos dados**. Confira os títulos e formatos, escolha a divisão em abas e clique em **Aplicar**. No Code First, defina um identificador estável no Tablix com `.Id("salesMatrix")` e escolha uma das declarações abaixo.

- **Registros normalizados** com `builder.MatrixAnalysis("Sales", "salesMatrix").AnalysisGroupBy(0)`. Cada combinação com dados gera uma linha com as dimensões e todas as medidas. Veja o [exemplo 20](../samples/Reporting.Samples.CodeFirst/Reports/Sample20_SalesMatrix.cs).
- **Matriz retangular** com `builder.MatrixAnalysis("Sales", "salesMatrix", rectangular: true)`. As colunas combinam os níveis do eixo e o título da medida. Interseções ausentes ficam vazias. A divisão em abas aceita a chave mestre ou dimensões de linha. Veja o [exemplo 19](../samples/Reporting.Samples.CodeFirst/Reports/Sample19_CrosstabLargo.cs).

A projeção usa as interseções lógicas antes da paginação e exclui subtotais, totais gerais e repetições de cabeçalhos. Os rótulos dos eixos são texto e as medidas são numéricas. Escolha uma matriz diretamente no cabeçalho do relatório, no detalhe ou no rodapé do relatório. Um detalhe repetido exige relação mestre explícita. Nesse caso a primeira coluna identifica o mestre. Subdetalhes e junções implícitas entre regiões ficam fora deste escopo.

#### Validação da etapa C

| Exemplo | Conferência no Excel desktop |
| --- | --- |
| 01 | 4 abas por cliente, 10 vendas, total de R$ 337,70 |
| 19 | 12 linhas e 18 produtos em colunas, sem repetição pela divisão horizontal |
| 20 | 3 combinações, 2 medidas e receita total de 88 |
| 24 | 19 abas de layout por página na versão por loja. Na análise, 12 linhas consolidadas ou 96 combinações em 2 abas por loja, com receita de 15.026,40 nas duas formas |

Os cinco cenários analíticos também foram comparados após passar pelo Designer e reabrir `.omnireport`, `.omnireport.json`, REPX e REPJSON. A comparação incluiu abas, endereços, valores, tipos e formatos.

### D · Escrita progressiva e limites (concluída)

O modo **Dados para análise** grava as partes da planilha na ordem de criação. A folha usa XML sequencial, textos embutidos e largura fixa de 22 caracteres. O SDK Open XML gera o livro e os estilos. A gravação direta do pacote evita manter o XML descompactado da folha em memória. O **Layout do relatório** continua usando ClosedXML para tratar a grade visual.

#### Exportar uma projeção autorizada

Com o relatório e a política `Allow` da etapa B, use a mesma chamada para uma definição criada no Designer ou no Code First.

```csharp
var exporter = new ExcelExporter(new ExcelExportOptions
{
    OnAnalysisProgress = count => Console.WriteLine($"Rows written: {count}"),
    OnWarning = warning => Console.WriteLine($"{warning.Code}: {warning.Count}")
});

using var cancellation = new CancellationTokenSource();
await using var destination = File.Create("Sales.xlsx");
await exporter.ExportAnalysisAsync(
    report.StreamAnalysis(Allow), destination, cancellation.Token);
```

- **D.1 · Escrita**. A sobrecarga com `AnalysisTable` usa o mesmo escritor. Se o chamador já executou `ProjectAsync`, as linhas dessa tabela continuam em memória. Para uma execução adiada, use `StreamAnalysis`. Cada execução reavalia as permissões e consulta a fonte. Uma prévia limitada continua bloqueada.
- **D.2 · Leitura**. Listagens simples podem escrever o primeiro registro antes de solicitar o segundo. A elegibilidade segue as [regras do leitor sequencial](../src/Reporting.Layout/Pagination/PaginationSession.Sequential.cs). Ordenações, filtros, grupos, dependências de histórico e matrizes podem exigir preparação completa. O exemplo 01 contém grupos. Uma aba por grupo acumula as linhas por chave e as matrizes calculam as interseções antes da escrita. Uma fonte que já carrega tudo em memória também limita o ganho.
- **D.3 · Limites**. Cada aba aceita 1.048.575 registros mais o cabeçalho, 16.384 colunas e 32.767 caracteres por célula. A exportação falha ao excedê-los. Inteiros longos e decimais que perderiam precisão ficam como texto com aviso `number-preserved-as-text` por coluna afetada em cada aba. Textos iniciados por `=` permanecem literais. O progresso indica linhas escritas, incluindo a primeira, múltiplos de 4.096 e a contagem final. Aguarde a conclusão da tarefa para anunciar sucesso.
- **D.4 · Entrega**. A aplicação precisa de espaço e permissão de escrita no diretório temporário do processo. O arquivo temporário é removido ao fechar. O destino pode aceitar apenas escrita assíncrona e permanece aberto. A cópia começa após fechar o XLSX. Erros de geração e cancelamento antes da cópia preservam o conteúdo do destino. Se a conexão cair durante a transferência, o destinatário pode receber um prefixo e a tarefa falha. Para substituir um arquivo existente com segurança, grave em outro caminho e faça a substituição somente após sucesso. `File.Create` trunca o arquivo imediatamente.
- **D.5 · Medição**. O [programa de medição](../benchmarks/Reporting.Benchmarks/ExcelMeasurement.cs) usa dados sintéticos com identificador, texto único, data e valor decimal. Cada caso roda em processo separado. Após fechar o arquivo, uma leitura sequencial do XML confere todas as linhas, a quantidade de células e a soma exata dos valores. A verificação fica fora do tempo medido.

```powershell
dotnet build benchmarks/Reporting.Benchmarks -c Release
foreach ($mode in 'stream', 'snapshot', 'closedxml') {
    foreach ($count in 10000, 100000, 1000000) {
        dotnet benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll --excel $mode $count "$mode-$count.xlsx"
    }
}
```

#### Resultados locais

Windows, Intel Core i7-12700H, SDK .NET 10.0.405, Release. Uma execução por combinação na tabela, sem aquecimento explícito. Os números variam com a carga da máquina. `stream` usa leitura sequencial e Open XML. `snapshot` materializa a projeção e usa o mesmo escritor Open XML. `closedxml` é uma referência com as quatro colunas materializadas e estilos equivalentes, sem paginação visual.

| Caminho | Registros | Primeira linha (ms) | Total (ms) | Pico do processo (MiB) | Alocações acumuladas (MiB) | XLSX (bytes) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| stream | 10.000 | 192 | 525 | 67,6 | 89,3 | 241.587 |
| stream | 100.000 | 184 | 2.235 | 73,2 | 874,4 | 2.432.593 |
| stream | 1.000.000 | 193 | 8.341 | 69,8 | 8.729,8 | 24.485.014 |
| snapshot | 10.000 | 360 | 432 | 97,5 | 116,5 | 241.586 |
| snapshot | 100.000 | 1.600 | 2.144 | 249,7 | 1.142,2 | 2.432.593 |
| snapshot | 1.000.000 | 9.256 | 12.394 | 1.860,1 | 11.386,4 | 24.485.016 |
| closedxml | 10.000 | 422 | 1.078 | 109,6 | 166,8 | 278.310 |
| closedxml | 100.000 | 1.783 | 4.255 | 310,6 | 1.586,7 | 2.764.975 |
| closedxml | 1.000.000 | 11.340 | 34.310 | 2.685,8 | 15.852,4 | 27.545.826 |

O tempo até a primeira linha mede a inclusão da primeira linha de dados no escritor, incluindo o preparo da fonte. O total inclui a entrega em arquivo local. Alocações acumuladas incluem memória já reciclada pelo coletor. O pico mede o conjunto de trabalho do processo. A leitura sequencial consumiu exatamente um registro até a primeira linha em todos os volumes. As outras duas estratégias consumiram a fonte inteira nesse intervalo.

O Excel desktop abriu os três arquivos sequenciais com cabeçalho congelado, autofiltro até o último registro e soma conferida em centavos. No Edge, o download dos arquivos prontos por HTTP local levou 262, 145 e 326 ms, respectivamente, com igualdade byte a byte. Essa medição isolada inclui o acionamento do download e a gravação pelo navegador. A integração com o Viewer pertence à etapa E.

### E · Integração e validação final (concluída)

#### Exportar pelo navegador

1. No ReportViewer, clique em **XLSX**. Na prévia do Designer, abra a seta ao lado de PDF e escolha **Excel**.
2. **Layout do relatório** usa as páginas preparadas. Escolha todas, a página atual ou um intervalo contínuo como `2-4`. Se marcar **Uma aba por página**, os nomes preservam a numeração original. As opções do diálogo valem para este download.
3. **Dados para análise** aparece quando a aplicação disponibiliza uma região autorizada. Confira o nome da região. A exportação vai consultar novamente os dados com os parâmetros da execução. O resultado pode mudar entre a prévia e a consulta. O intervalo físico de páginas não se aplica.
4. Escolha **Aba única** ou uma chave de agrupamento. Em matrizes retangulares, somente as colunas estáveis do eixo de linhas e do mestre podem dividir abas. Ative ou desative os filtros e o congelamento. Os nomes e a forma da matriz são definidos na autoria.
5. Clique em **Exportar**. A análise mostra a contagem de linhas gravadas. Use **Cancelar** ou Escape para interromper a operação. Fechar o diálogo antes da confirmação não executa a consulta.

O arquivo usa um único formato XLSX. A aplicação que registra apenas um exportador legado de formato `xlsx` mantém o download direto. Sem exportador registrado, a opção fica oculta. Um REPDOC ou Canvas isolado permite exportar o layout. O documento preparado não contém permissão para acessar registros.

#### Registro no host

Referencie o pacote opcional `Reporting.Output.Excel` e registre o exportador em `IReportExporter`. Em um host que usa o construtor de serviços, a extensão fica em `Reporting.Hosting`.

```csharp
builder.Services.AddReporting(options => options.UseExcelOutput(new ExcelExportOptions
{
    MaxWorksheets = 64,
    FreezeHeader = true,
    AutoFilter = true
}));
```

O registro `AddOmniReportExporters()` da aplicação de exemplos já inclui o Excel. Use uma estratégia de registro. O contrato `IExcelExporter` cria opções independentes a cada confirmação e mantém os limites, os avisos e o progresso definidos pelo host.

#### Autorizar uma consulta no Viewer

No componente Razor, associe o documento ao objeto `ExcelAnalysis` de `Reporting.Viewer.Blazor`.

```razor
<ReportViewer Report="_rendered" ExcelAnalysis="_analysis" />
```

No arquivo C# do componente, reaproveite a política `Allow` da etapa B. Prepare a prévia e a oferta de dados com a mesma definição e os mesmos valores de parâmetros.

```csharp
var values = new Dictionary<string, object?>(parameters);
_rendered = await report.PaginateAsync(values);
_analysis = report.Definition.Analysis is null
    ? null
    : new ExcelAnalysis(report.Definition, report.StreamAnalysis(Allow, values));
```

Ao trocar o documento ou os parâmetros, substitua também `_analysis`. Retorne `null` quando o usuário não tiver acesso. A política de `StreamAnalysis` é verificada na execução, inclusive se a permissão tiver sido revogada depois que o diálogo abriu. Uma falha de autorização encerra a exportação. Para receber o fluxo no servidor, prefira `OnExportStream`. `OnExported` mantém uma cópia dos bytes. O download padrão cria um Blob no navegador.

#### Autorizar a prévia do Designer

```razor
<ReportDesigner ResolveExcelAnalysis="ResolveExcelAnalysis" />
```

O callback recebe a definição da prévia e os valores efetivamente usados, inclusive quando o usuário optou por não lembrá-los. Ele deve fornecer uma consulta adiada. O [exemplo oficial](../samples/Reporting.Samples.BlazorServer/Components/Pages/DesignerPage.razor.cs) compara a definição com a versão aprovada da demonstração e usa o relatório criado pelo servidor. Uma alteração sem aprovação mantém apenas o layout disponível.

```csharp
private ExcelAnalysis? ResolveExcelAnalysis(
    ReportDefinition current, IReadOnlyDictionary<string, object?> values)
{
    if (_trustedSample is null || current != _approvedPreview) return null;
    return SampleExcelAnalysis.Create(_trustedSample, values);
}
```

Veja a [implementação da política de demonstração](../samples/Reporting.Samples.BlazorServer/Components/Pages/SampleExcelAnalysis.cs). Em produção, confira também a empresa, o usuário, a versão aprovada, os parâmetros permitidos, as fontes e as expressões. Uma mudança na definição requer nova aprovação pela aplicação. Não autorize um arquivo recebido apenas pelo nome do relatório.

#### Exercícios e evidências

| Rota do exemplo Blazor Server | Verificação |
| --- | --- |
| `/report/vendas` e `/designer` com **01 · Vendas** | Uma aba por cliente. Os dois arquivos têm quatro abas, dez vendas e total de R$ 337,70. |
| `/report/matrix-by-store` | Layout das páginas 2 a 4 em três abas. Análise com duas lojas, 96 linhas e total de 15.026,40, com filtros desativados. |
| `/report/excel` | Cancele durante o progresso e tente novamente. O download completo tem 100 mil registros e soma de 50.000.500,00. |

O diálogo foi exercitado no Edge em inglês e pt-BR, com verificação de largura em 390, 768 e 1.366 px. Os arquivos de vendas e da matriz foram abertos no Excel desktop. A conferência do arquivo de 100 mil linhas usou leitura do XML do download. LibreOffice não estava instalado no ambiente de validação.
