# Plano de evolução do Omni.Report

**Plano aprovado em 26/11/2026, com início pelo incremento 1A.** A base técnica é `main` em `f724c73`. A primeira entrega é uma matriz que apresenta quantidade e receita lado a lado por loja e período. O plano completo cobre as melhorias identificadas no [comparativo com o FastReport Open Source](comparativo-fastreport-opensource.md).

## Sequência de entregas

| Ordem | Contexto | Resultado para quem usa o produto | Dependência |
|---|---|---|---|
| 1 | Tablix com múltiplas medidas | Criar, editar, salvar e exportar uma matriz com duas ou mais medidas em colunas | Começa pela caracterização dos modelos atuais |
| 2 | Cabeçalhos e mesclagem vertical | Repetir cabeçalhos de várias linhas e desenhar `RowSpan` corretamente em tabelas paginadas | Reutiliza os casos de paginação da etapa 1 |
| 3 | Viewer Blazor | Abrir uma página sob demanda e navegar até uma seção do relatório | Pode avançar de forma independente após a primeira entrega |
| 4 | Exportação progressiva | Exportar um relatório preparado sem carregar toda a faixa de páginas de uma vez nos formatos habilitados | Reaproveita o acesso por índice de `PreparedReport` |
| 5 | Autoria e reuso no Designer | Configurar uma fonte JSON executável e compartilhar cabeçalhos e rodapés entre modelos | O fluxo JSON e o reuso visual podem ser entregues separadamente |

## Etapa 1 · Matriz com múltiplas medidas

### Contrato proposto

- A primeira versão apresenta as medidas **lado a lado**, na ordem definida pelo autor. Cada medida tem título, expressão, agregação, formato e estilo próprios. A ordenação das lojas e períodos continua pertencendo aos grupos. A linha de títulos das medidas aparece nas matrizes com várias medidas.
- Para o primeiro incremento, suportar **soma** de campo ou expressão numérica e **contagem de valores não nulos**. Campo numérico simples no builder atual continua representando soma. `Sum` e `Count` explícitos usam o escopo da interseção atual. Expressões agregadas fora do subconjunto implementado devem gerar diagnóstico identificável. Modelos anteriores com expressões além desse subconjunto precisam de testes de caracterização antes de alterar o seu comportamento.
- Usar `TablixElement.Cells` como representação canônica. Na forma horizontal suportada, as medidas ocupam a linha de corpo nas colunas consecutivas a partir de `(1,1)`. Associar o título à coluna correspondente e manter o canto em `(0,0)`. Na ausência de título, usar o nome da célula e, se ele também estiver ausente, gerar “Measure 1”, “Measure 2” conforme a coluna. O caminho com medida única continua com sua apresentação atual.
- Preservar o comportamento público de `.Cell(...)`, inclusive quando chamado novamente para substituir o valor. Introduzir uma operação aditiva explícita no builder para declarar medidas. A grade do Designer deve permitir adicionar, editar, reordenar e remover uma medida com desfazer/refazer. Alterar o título ou a ordem deve preservar o identificador, a expressão, o estilo e as regras condicionais da célula de origem.
- Tratar soma monetária em `decimal` desde a avaliação da expressão até o valor semântico do layout. Para dinheiro em centavos, usar arredondamento bancário e conciliá-lo uma única vez nas células de detalhe que alimentam os totais. Se o arredondamento individual produzir resíduo em relação ao total arredondado, distribuí-lo conforme os restos de arredondamento, com desempate estável pelas chaves dos grupos. Derivar os subtotais e o total geral das mesmas células conciliadas. Quantidades e contagens mantêm sua precisão própria. A regra se aplica à apresentação monetária do relatório, preservando os dados de origem.
- Manter o arquivo e as APIs de medida única legíveis. Modelos existentes com medidas horizontais reconhecíveis passam a exibi-las. Combinações que ainda perdem conteúdo, como medidas empilhadas ou mesclagem vertical, continuam sinalizadas. A retirada de `ORL025` para cada caso depende de demonstrar que a saída o representa corretamente.

### Fluxo do relatório

```mermaid
flowchart LR
    B["Builder C#"] --> D["Definição com células ordenadas"]
    E["Designer Blazor"] --> D
    R["RDL, REPX e REPJSON"] <--> D
    D --> A["Agrupar registros e agregar cada medida"]
    A --> T["Calcular subtotais e total por medida"]
    T --> P["Paginar linhas e colunas com seus cabeçalhos"]
    P --> L["Primitivas com texto, estilo e valor tipado"]
    L --> V["Preview"]
    L --> F["PDF pesquisável"]
    L --> X["XLSX com valores numéricos"]
```

### Divisão técnica

| Incremento | Intervenção | Evidência para encerrar |
|---|---|---|
| 1A · Contrato e compatibilidade | Caracterizar uma medida, chamadas repetidas de `.Cell`, agregações, ordenação das células, estilos e arquivos existentes. Implementar declaração aditiva e leitura da mesma representação pelo motor. Caracterizar células antigas fora da posição usual antes de mudar a seleção atual da primeira célula. | Definições antigas preservam aparência e semântica nos casos suportados. Duas e três medidas têm ordem estável e sobrevivem à gravação e reabertura em REPX e REPJSON. |
| 1B · Motor e paginação | Substituir o único acumulador por estados por interseção e medida. Agrupar a entrada uma vez por execução do plano da matriz e reutilizar o resultado nos recortes de página do mesmo contexto. Produzir colunas físicas para cada medida, inclusive nos subtotais. Propagar o valor tipado em `DrawTextPrimitive.SemanticValue` junto com o texto formatado. | Resultados corretos em grupos simples e aninhados, totais dos dois eixos, formatação condicional pela medida correta, nulos, negativos e fonte vazia. Em uma quebra horizontal, manter juntas as medidas de um período quando couberem. Se o bloco exceder a página, continuar na página seguinte identificando o período e as medidas, sem repetir ou omitir valores. Honrar `RepeatColumnHeaders` e `MinColumnWidth`. |
| 1C · RDL e Designer | Ler as células pela posição e pela hierarquia RDL e escrever o mesmo subconjunto. Distinguir folhas de medida, membros estáticos e células de total, inclusive quando repetem uma expressão. Disponibilizar a coleção de medidas na grade do Designer usando a infraestrutura de edição e histórico existente. | Uma matriz importada com duas medidas permite renomear, reordenar, desfazer, salvar, reabrir e exportar mantendo os valores. Testar também duas medidas com a mesma expressão e formatos distintos, para evitar deduplicação indevida. Formas RDL não representáveis geram aviso específico. |
| 1D · Validação integrada | Acrescentar a matriz de vendas aos exemplos e aos testes de referência. Executar as suítes afetadas e o build Release. Abrir o exemplo no Designer, extrair texto e conferir posições por página no PDF e reabrir o XLSX para verificar tipos, valores e associação aos cabeçalhos. | Os três destinos reproduzem a matriz abaixo. Repetir com área estreita e várias páginas. Comparar tempo e alocações para uma e várias medidas, com os mesmos dados, para identificar regressões na matriz de uma medida. |

**Situação na base `f724c73`.** O builder guardava a última expressão de `Cell`, o renderizador selecionava o primeiro corpo e acumulava em `double`. O importador escolhia o primeiro textbox com valor e o escritor projetava uma só célula de corpo. O Designer editava a posição `(1,1)`. O percurso de implementação precisa passar por todos esses pontos. [Builder](../src/Reporting.CodeFirst/TablixBuilder.cs) · [Renderizador](../src/Reporting.Layout/Internal/Tablix/TablixRenderer.cs) · [Diagnósticos](../src/Reporting.Layout/ReportPaginator.Diagnostics.cs) · [Importador](../src/Reporting.Serialization/RdlImporter.Tablix.cs) · [Escritor](../src/Reporting.Serialization/Internal/RdlWriter.Tablix.cs) · [Designer](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs)

### Caso de aceite

Em janeiro, as duas vendas da loja Centro têm quantidades 3 e 4 e receitas de R$ 12,34 e R$ 45,67. Em fevereiro, Centro tem uma venda de 2 unidades por R$ 20,00. A loja Norte vende 1 unidade por R$ 9,99 em janeiro. O exemplo usa zero para a interseção sem movimento nas medidas aditivas.

| Loja | Jan · qtd. | Jan · receita | Fev · qtd. | Fev · receita | Total · qtd. | Total · receita |
|---|---:|---:|---:|---:|---:|---:|
| Centro | 7 | R$ 58,01 | 2 | R$ 20,00 | 9 | R$ 78,01 |
| Norte | 1 | R$ 9,99 | 0 | R$ 0,00 | 1 | R$ 9,99 |
| **Total geral** | **8** | **R$ 68,00** | **2** | **R$ 20,00** | **10** | **R$ 88,00** |

Adicionar um caso de três medidas com contagem de vendas, inclusive registros com campo nulo, e outro com frações de centavo positivas e negativas. A conciliação deve produzir o mesmo resultado ao reordenar a entrada e ao trocar o formato de saída. Usar nomes de teste em inglês no padrão `Method_Scenario_ExpectedResult`, como `PaginateAsync_TwoMeasureMatrix_CalculatesTotalsPerMeasure`.

## Etapas seguintes

### 2 · Cabeçalhos e mesclagem vertical

Generalizar as linhas-modelo da tabela plana, reservar a altura do cabeçalho composto no paginador e desenhar uma célula mesclada com suas bordas e conteúdo. Definir como ela continua quando a quebra ocorre dentro da mesclagem. Verificar cabeçalho de duas linhas em todas as páginas, célula mais alta que a área útil e repetição desabilitada. Comparar preview e PDF e verificar no XLSX a relação entre cada rótulo e seus valores. Reduzir os diagnósticos por forma efetivamente coberta. [Diagnósticos atuais](../src/Reporting.Layout/ReportPaginator.Diagnostics.cs) · [Testes de paginação](../tests/Reporting.CodeFirst.Tests/TablixPaginationTests.cs)

A tabela declara quantas linhas formam o cabeçalho e quantas se repetem por registro. O padrão continua sendo uma linha em cada bloco. Uma célula pode ocupar um retângulo dentro do próprio bloco. Ao quebrar a página no meio de uma célula, cada fragmento recebe borda e conteúdo do mesmo registro. O cabeçalho se repete inteiro quando há espaço para ele e ao menos uma linha de detalhe. Se for maior que a página, a primeira ocorrência continua até terminar e os dados podem avançar nas páginas seguintes.

```mermaid
flowchart LR
    A["Definição das células e dos blocos"] --> B["Linhas físicas por registro"]
    B --> C["Janela de linhas da página"]
    C --> D["Recorte das células e das bordas"]
    D --> E["Prévia e PDF"]
    D --> F["Grade da planilha"]
```

O exemplo **21 · Order schedule** usa duas linhas em cada bloco e produz quatro páginas. No Designer, selecione a tabela e use **Add header row** ou **Add detail row**. Escolha a linha e a coluna da célula inicial, ajuste **Row span** e **Column span** e confirme em **Apply cell**. Uma sobreposição é recusada antes de alterar a definição. A planilha coloca o rótulo na primeira linha visível de cada fragmento; as ações e os horários permanecem nas colunas do pedido correspondente. [Exemplo completo](../samples/Reporting.Samples.CodeFirst/Reports/Sample21_OrderSchedule.cs) · [Conferência do PDF](../tests/Output/Reporting.Output.Pdf.Tests/OrderSchedulePdfTests.cs) · [Conferência do XLSX](../tests/Output/Reporting.Output.Excel.Tests/OrderScheduleExcelTests.cs)

**Etapa concluída em 27/11/2026.** A solução compilou em Release sem avisos ou erros. Os 2.188 testes dos 25 projetos passaram, incluindo os 30 testes de integração dos conectores SQL. No navegador, a prévia exibiu as quatro páginas e refletiu a edição do cabeçalho na segunda página. Os testes de exportação verificaram as palavras e suas posições nas quatro páginas do PDF, a correspondência entre os cinco pedidos e suas dez ações no XLSX, e a preservação dos blocos e mesclagens em REPX, REPJSON e RDL. O RDL gerado também foi validado contra o esquema 2016/01.

### 3 · Viewer sob demanda e navegação por seção

Extrair o cache de rasterização para uma dependência compartilhável entre Viewer e Designer. Manter a entrada existente de relatório renderizado e acrescentar o uso de um relatório preparado, com propriedade e descarte definidos. Reaproveitar os marcadores e rótulos já emitidos pelo layout para montar o índice de seções sem criar PNGs. **Aceite:** abrir um relatório de 100 páginas, saltar da página 1 à 90 gerando somente as páginas solicitadas, manter até três imagens, navegar por seção e validar troca de relatório, zoom e descarte. [Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs) · [Cache compartilhado](../src/Blazor/Reporting.Viewer.Blazor/ReportPageImageCache.cs)

O Viewer recebe um relatório renderizado ou um documento preparado emprestado. O componente que prepara o documento mantém o arquivo aberto enquanto ele está em uso e o descarta ao encerrar ou substituir a visualização. A troca de fonte reinicia a navegação na primeira página. Na entrega da etapa 3, exportar e imprimir exigiam carregar o documento completo. A etapa 4 introduz acesso por página para consumidores compatíveis.

```mermaid
flowchart LR
    A["Paginador"] --> B["Arquivo preparado + índice de seções"]
    C["Relatório renderizado"] --> D["Viewer"]
    B --> D
    D -->|"Página escolhida por número ou seção"| E["Cache de até três PNGs"]
    F["Prévia do Designer"] --> E
    E --> G["Imagem da página atual"]
```

**Etapa concluída em 27/11/2026.** No exemplo de 100 páginas, abrir a página 1 e saltar à 90 gerou dois PNGs. Voltar à primeira reutilizou a imagem. O teste repetiu a sequência com as duas entradas do Viewer e confirmou a remoção da imagem mais antiga ao visitar uma quarta página distinta. No navegador, a seção *Uptown* abriu a página 91 e recebeu o foco na posição do marcador. A 200% de zoom, a imagem passou de 605 para 1.210 pixels de largura. A troca para um relatório existente e o retorno ao exemplo reiniciaram a navegação na página 1. [Testes de aceitação](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.OnDemand.cs) · [Exemplo Blazor](../samples/Reporting.Samples.BlazorServer/Components/Pages/DispatchRegisterPage.razor.cs)

A solução compilou em Release sem avisos ou erros. Passaram os 2.195 testes dos 25 projetos, incluindo os 30 testes dos conectores SQL. O teste de impressão conferiu o documento completo entregue ao driver de teste.

### 4 · Exportação por página e leitura incremental das fontes

Começar pelo JSON, cujo escritor já percorre páginas individualmente. Adicionar uma capacidade opcional ao contrato de exportação e usá-la a partir de `PreparedReport` no Designer. Preservar a exportação por faixa e o suporte a exportadores existentes. Para o PDF, avaliar uma primeira passagem pelos glifos e uma segunda pela emissão, mantendo o subconjunto de fontes. Para formatos que constroem uma grade global, como CSV e XLSX, caracterizar primeiro as necessidades de alinhamento. Depois, habilitar leitura incremental das fontes para listagens sequenciais elegíveis. Ordenação, pivôs e totais globais exigem tratamento próprio.

**Aceite:** comparar a exportação atual e a incremental com as mesmas 100 e 1.000 páginas. Registrar pico de memória, páginas simultaneamente retidas, tempo até a primeira escrita e tempo total. Verificar que a primeira escrita ocorre antes da leitura de toda a faixa, que o cancelamento libera recursos e que o conteúdo exportado permanece equivalente. A impressão do Designer usa o mesmo ponto de materialização e deve ser tratada conforme a capacidade de cada driver. [Exportação por faixa](../src/Output/Reporting.Output/ReportExporterExtensions.cs) · [Exportador JSON](../src/Output/Reporting.Output.Json/JsonExporter.cs) · [Paginação progressiva](../src/Reporting.Layout/ReportPaginator.Streaming.cs)

#### Fluxos de execução da etapa 4

```mermaid
flowchart TD
    A[Fonte de dados] --> B{Listagem sequencial elegível?}
    B -->|Sim| C[Ler a linha e renderizar o detalhe]
    B -->|Não| D[Reunir os dados para o planejamento]
    C --> E[Páginas preparadas em disco]
    D --> E
    E --> F{Consumidor aceita páginas individuais?}
    F -->|Sim| G[Ler a página solicitada e gravar a saída]
    F -->|Não| H[Materializar a seleção e chamar o contrato existente]
```

A paginação decide a estratégia de leitura antes de abrir a fonte. A exportação decide a estratégia de saída depois de validar a faixa. O Designer usa a prévia que originou o comando e mantém o arquivo temporário disponível enquanto a operação estiver em andamento.

#### Uso e compatibilidade

- **Fonte de dados.** A leitura incremental atende listagens de uma fonte, com texto, imagens, códigos de barras e formas simples. Campos, parâmetros, expressões aritméticas e chamadas escalares reconhecidas podem aparecer nas bandas. O paginador usa a leitura completa para filtros, ordenação, grupos, relações, subdetalhes, Tablix, gráficos, consultas entre fontes, agregados, expressões que exigem histórico e relatórios que dependem da última página. Expressões não reconhecidas seguem o mesmo caminho de compatibilidade. Cada provedor conserva sua própria política de leitura. [Seleção do caminho de paginação](../src/Reporting.Layout/ReportPaginator.Sequential.cs)
- **Saída JSON.** `IPageReportExporter` recebe a seleção por índice. O JSON grava uma página antes de solicitar a seguinte. A contagem descreve a seleção e cada página preserva número, conteúdo e estilo. O cancelamento interrompe a leitura e pode deixar um prefixo de JSON no destino. O fluxo continua sob responsabilidade do chamador. O arquivo temporário de uma prévia fechada durante a exportação é liberado ao término da última leitura ativa. [Contrato opcional](../src/Output/Reporting.Output/IPageReportExporter.cs) · [Testes de saída](../tests/Output/Reporting.Output.Tests/PreparedPageExportTests.cs)
- **Impressão.** ESC/POS e o spooler do Windows aceitam acesso por índice e mantêm cópias e agrupamento. A impressão em PDF pelo navegador carrega as páginas selecionadas e aplica as opções de papel. Serviços de terceiros podem continuar recebendo `RenderedReport`. [Drivers por página](../src/Printing/Reporting.Printing/IPageReportPrinter.cs) · [Serviço do navegador](../src/Blazor/Reporting.Designer.Blazor/Features/Output/Printing/BrowserPrintService.cs)
- **Outros formatos.** No PDF, o subconjunto de fontes depende dos caracteres de todas as páginas selecionadas. Uma implementação por índice pode fazer duas leituras do arquivo preparado, a primeira para reunir os caracteres por fonte e a segunda para desenhar. CSV e XLSX usam uma grade compartilhada. Uma coluna que só aparece na última página pode alterar o alinhamento das anteriores. A evolução desses formatos exige definir as colunas da seleção antes da escrita. [Subconjunto de fontes](../src/Output/Reporting.Output.Pdf/PdfFontSubsetter.cs) · [Grade tabular](../src/Reporting.Document/Tabular/LayoutPrimitiveGrid.cs)

#### Medições da exportação JSON

Medições locais de 28/11/2026 em Windows, com a solução em Release e .NET 10. Cada relatório tinha 20 linhas e 40 primitivas de texto por página. A preparação do arquivo em disco e o aquecimento de uma página ocorreram antes da medição. O cronômetro começou antes de carregar a seleção e terminou após a última escrita. O destino calculou SHA-256 durante a gravação, sem acumular os bytes do arquivo. A tabela apresenta a mediana de três execuções em processos separados por combinação.

| Páginas | Acesso | Páginas mantidas pelo exportador e sua entrada | Primeira escrita | Tempo total | Pico gerenciado amostrado |
|---:|---|---:|---:|---:|---:|
| 100 | Documento materializado | 100 | 170,98 ms | 197,19 ms | 10,04 MiB |
| 100 | Por página | 1 | 2,67 ms | 204,10 ms | 10,03 MiB |
| 1.000 | Documento materializado | 1.000 | 1.680,49 ms | 1.825,95 ms | 28,35 MiB |
| 1.000 | Por página | 1 | 2,95 ms | 1.822,27 ms | 13,48 MiB |

A contagem de páginas se refere às referências que o caminho de exportação precisa manter simultaneamente. O relatório materializado possui toda a coleção. O JSON por página serializa a página corrente e entrega seus bytes antes de consultar o próximo índice. O teste que cancela na primeira escrita registra somente o índice zero. O pico é a maior amostra de `GC.GetTotalMemory(false)`, coletada a cada 2 ms e ao final da execução. Essa medida inclui objetos à espera da coleta. O download pelo navegador usa um vetor de bytes adicional para o arquivo pronto. [Teste de ordem de leitura e cancelamento](../tests/Output/Reporting.Output.Tests/PreparedPageExportTests.cs) · [Programa de medição](../benchmarks/Reporting.Benchmarks/PreparedJsonMeasurement.cs)

Os arquivos dos dois caminhos tiveram os mesmos tamanhos e resumos SHA-256.

| Páginas | Bytes | SHA-256 |
|---:|---:|---|
| 100 | 1.284.375 | `5503BEBB1C3D8C9F2513449F00EC55797AAB141DA1C4192996AAC6AAD28C2926` |
| 1.000 | 12.863.878 | `1C53E3981E6CF5296B4ACEAF4FA25226AFCA2A6BECA3CCAB1C7531F3E9E373C2` |

Para reproduzir, compile a solução em Release e execute na raiz do repositório.

```powershell
foreach ($pages in 100, 1000) {
    foreach ($mode in 'snapshot', 'incremental') {
        dotnet run -c Release --no-build --project benchmarks/Reporting.Benchmarks -- --prepared-json $mode $pages
    }
}
```

**Etapa concluída em 28/11/2026.** A solução compilou em Release com zero avisos e zero erros. Passaram os 2.212 testes de 25 projetos, incluindo os 30 testes de integração dos conectores SQL. Com SQLite, encerrar a enumeração na primeira página fechou a conexão antes de consumir as 1.000 linhas da consulta. No Chromium, o Designer baixou `Order schedule.json` com as quatro páginas na ordem esperada. O teste de ESC/POS comparou os bytes enviados ao transporte para uma seleção de páginas com duas cópias, nas duas opções de agrupamento. A validação de impressão foi realizada em software. [Teste com SQLite](../tests/DataSources/Reporting.DataSources.Sqlite.Tests/SequentialSqlitePaginationTests.cs) · [Teste de impressão](../tests/Printing/Reporting.Printing.EscPos.Tests/PreparedPrintTests.cs)

### 5 · Fonte JSON e reuso de modelos

**5A · Fonte JSON.** Conectar a configuração visual ao provedor já existente. O autor escolhe uma origem permitida pelo host, visualiza campos, resolve tipos, vincula a matriz e salva a definição. Testar a reabertura com dados alterados, falhas de leitura e compatibilidade com fontes SQL e amostras JSON existentes. **Aceite:** repetir o ciclo inteiro no navegador e exportar os valores atualizados sem intervenção em C#. [Editor de fontes](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor.cs) · [Provedor JSON](../src/DataSources/Reporting.DataSources.Json)

**5B · Cabeçalhos e rodapés compartilhados.** Validar com dois modelos reais se blocos reutilizáveis resolvem a necessidade de marca, paginação e rodapé. A proposta inicial é referenciar blocos com identidade e versão, respeitando a resolução de recursos do host. Avaliar herança integral de modelos se surgirem requisitos que os blocos não atendam. **Aceite:** pré-visualizar uma atualização comum em dois modelos, aplicá-la preservando suas personalizações e conseguir reproduzir um documento com a versão anterior.

## Execução do incremento 1A

O builder acrescenta medidas com `Measure(title, expression, aggregation, style, conditionalFormats)`. As células guardam a expressão e o título opcional, e os serializadores nativos preservam ambos. O paginador usa essas mesmas células para desenhar os valores por interseção e por total. A matriz de aceite ganhou cobertura automatizada na paginação após reabertura de REPX e REPJSON. A edição visual da coleção, a projeção RDL completa e a homologação PDF/XLSX seguem nas etapas 1C e 1D. [Testes de contrato e compatibilidade](../tests/Reporting.Serialization.Tests/TablixMeasureTests.cs)

## Execução do incremento 1B

O motor prepara um plano por ocorrência da matriz. Ele percorre os registros uma vez, agrupa pelos dois eixos, acumula cada medida e concilia os centavos das medidas monetárias. A medição da altura e o desenho das páginas consultam esse plano. Quando a banda de detalhe avança para outro registro pai, ela recebe um novo plano, para que os grupos e as medidas reflitam o contexto daquele registro. [Preparação da matriz](../src/Reporting.Layout/Internal/Tablix/TablixRenderer.MatrixPlan.cs)

```mermaid
flowchart LR
    A["Registros e contexto da banda"] --> B["Grupos e valores por interseção e medida"]
    B --> C["Plano de linhas, colunas e subtotais"]
    C --> D["Medição da altura"]
    C --> E["Recortes horizontais e verticais"]
    E --> F["Texto formatado e valor decimal de cada célula"]
```

Com `MinColumnWidth`, as medidas de cada período ficam juntas quando cabem na largura disponível. Se precisarem de mais de uma página, cada coluna conserva a posição da medida dentro do período. Quando a largura mínima solicitada impede que caibam os cabeçalhos de linha e um único valor, o motor ajusta essas colunas à área útil e apresenta uma medida por página horizontal.

A primeira faixa de linhas identifica os períodos e as medidas em cada página horizontal. `RepeatColumnHeaders` controla a repetição desses cabeçalhos nas faixas de linhas seguintes. Uma fonte vazia exibe `NoRowsMessage` quando configurado. [Testes de paginação e totais](../tests/Reporting.CodeFirst.Tests/TablixMeasurePaginationTests.cs)

## Execução dos incrementos 1C e 1D

O editor de medidas está na grade de propriedades da matriz. Cada medida tem título, expressão e formato. A expressão aceita, por exemplo, `Sum(Fields.Revenue)` ou `Count(Fields.Document)`. Mover ou renomear uma medida preserva a identidade da célula e suas regras condicionais. Adição, remoção e edição usam o histórico da aba do Designer. [Editor](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/MatrixMeasureEditor.razor) · [Teste de edição com desfazer, refazer e reabertura](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/PropertyEditing/Grid/MatrixMeasureEditorTests.cs)

Na exportação RDL, a hierarquia declara os grupos e as folhas de medida. Cada folha corresponde a uma posição no corpo, também nos totais dos dois eixos. Na importação, duas colunas com a mesma expressão mantêm seus próprios títulos e formatos. O importador registra avisos para estruturas como linhas de medidas empilhadas, células mescladas e totais com expressões personalizadas. Identificadores e regras condicionais do Omni viajam como propriedades de extensão para reabrir o relatório no Designer. [Escrita RDL](../src/Reporting.Serialization/Internal/RdlWriter.Matrix.cs) · [Leitura RDL](../src/Reporting.Serialization/RdlImporter.Matrix.cs)

### Conferência da matriz de vendas

No projeto de amostras Blazor Server, abra o Designer, escolha **20 · Sales matrix** e clique em **Preview**. Para reproduzir a paginação horizontal, selecione a matriz e altere **Largura mín. de coluna** para **50 mm**. A prévia foi conferida no navegador em uma página e em três páginas, com janeiro, fevereiro e total nessa ordem. A loja Central totalizou 9 unidades e R$ 78,01. A linha final totalizou 10 unidades e R$ 88,00. Os testes reabrem as duas exportações e verificam os valores de cada loja, período e medida pela posição do texto no PDF e pelo endereço e tipo numérico da célula no XLSX. [Exemplo](../samples/Reporting.Samples.CodeFirst/Reports/Sample20_SalesMatrix.cs) · [Teste PDF](../tests/Output/Reporting.Output.Pdf.Tests/SalesMatrixPdfTests.cs) · [Teste XLSX](../tests/Output/Reporting.Output.Excel.Tests/SalesMatrixExcelTests.cs)

O cenário de três medidas também foi exportado com receitas de meio centavo positivas e negativas, campo de contagem nulo e registros em ordem inversa. A leitura do PDF e do XLSX confirma o mesmo centavo residual na mesma loja, a contagem de valores presentes e a soma reconciliada no total. [Teste de conciliação entre os formatos](../tests/Output/Reporting.Output.Pdf.Tests/SalesMatrixCurrencyTests.cs)

### Desempenho da paginação

Medição local em Release, .NET 10.0.15, com BenchmarkDotNet, 1.000 registros, 25 lojas, quatro períodos e totais nos dois eixos. A comparação de uma medida usa a API histórica `.Cell("Fields.Units")` nas duas revisões. As medidas adicionais calculam receita e contagem. Foram usadas duas iterações de aquecimento e cinco de medição. Os valores representam a média por paginação e as alocações gerenciadas por operação. [Benchmark reproduzível](../benchmarks/Reporting.Benchmarks/MatrixMeasureBenchmarks.cs)

| Revisão | Medidas | Tempo médio | Memória alocada |
|---|---:|---:|---:|
| Base `f724c73` | 1 | 12,08 ms | 16,29 MiB |
| Incrementos 1A a 1D | 1 | 8,52 ms | 9,94 MiB |
| Incrementos 1A a 1D | 2 | 9,66 ms | 12,00 MiB |
| Incrementos 1A a 1D | 3 | 12,35 ms | 13,97 MiB |

Para repetir a medição da versão atual, execute `dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --filter "*MatrixMeasureBenchmarks*"`.
