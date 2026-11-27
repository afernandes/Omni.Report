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

**Situação na base `f724c73`.** O builder guardava a última expressão de `Cell`, o renderizador selecionava o primeiro corpo e acumulava em `double`. O importador escolhia o primeiro textbox com valor e o escritor projetava uma só célula de corpo. O Designer editava a posição `(1,1)`. O percurso de implementação precisa passar por todos esses pontos. [Builder](../src/Reporting.CodeFirst/TablixBuilder.cs) · [Renderizador](../src/Reporting.Layout/Internal/TablixRenderer.cs) · [Diagnósticos](../src/Reporting.Layout/ReportPaginator.Diagnostics.cs) · [Importador](../src/Reporting.Serialization/RdlImporter.Tablix.cs) · [Escritor](../src/Reporting.Serialization/Internal/RdlWriter.Tablix.cs) · [Designer](../src/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs)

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

### 3 · Viewer sob demanda e navegação por seção

Extrair o cache de rasterização para uma dependência compartilhável entre Viewer e Designer. Manter a entrada existente de relatório renderizado e acrescentar o uso de um relatório preparado, com propriedade e descarte definidos. Reaproveitar os marcadores e rótulos já emitidos pelo layout para montar o índice de seções sem criar PNGs. **Aceite:** abrir um relatório de 100 páginas, saltar da página 1 à 90 gerando somente as páginas solicitadas, manter até três imagens, navegar por seção e validar troca de relatório, zoom e descarte. [Viewer](../src/Reporting.Viewer.Blazor/ReportViewer.razor.cs) · [Cache do Designer](../src/Reporting.Designer.Blazor/Services/PreviewPageCache.cs)

### 4 · Exportação por página e leitura incremental das fontes

Começar pelo JSON, cujo escritor já percorre páginas individualmente. Adicionar uma capacidade opcional ao contrato de exportação e usá-la a partir de `PreparedReport` no Designer. Preservar a exportação por faixa e o suporte a exportadores existentes. Para o PDF, avaliar uma primeira passagem pelos glifos e uma segunda pela emissão, mantendo o subconjunto de fontes. Para formatos que constroem uma grade global, como CSV e XLSX, caracterizar primeiro as necessidades de alinhamento. Depois, habilitar leitura incremental das fontes para listagens sequenciais elegíveis. Ordenação, pivôs e totais globais exigem tratamento próprio.

**Aceite:** comparar a exportação atual e a incremental com as mesmas 100 e 1.000 páginas. Registrar pico de memória, páginas simultaneamente retidas, tempo até a primeira escrita e tempo total. Verificar que a primeira escrita ocorre antes da leitura de toda a faixa, que o cancelamento libera recursos e que o conteúdo exportado permanece equivalente. A impressão do Designer usa o mesmo ponto de materialização e deve ser tratada conforme a capacidade de cada driver. [Exportação por faixa](../src/Reporting.Output/ReportExporterExtensions.cs) · [Exportador JSON](../src/Reporting.Output.Json/JsonExporter.cs) · [Paginação progressiva](../src/Reporting.Layout/ReportPaginator.Streaming.cs)

### 5 · Fonte JSON e reuso de modelos

**5A · Fonte JSON.** Conectar a configuração visual ao provedor já existente. O autor escolhe uma origem permitida pelo host, visualiza campos, resolve tipos, vincula a matriz e salva a definição. Testar a reabertura com dados alterados, falhas de leitura e compatibilidade com fontes SQL e amostras JSON existentes. **Aceite:** repetir o ciclo inteiro no navegador e exportar os valores atualizados sem intervenção em C#. [Editor de fontes](../src/Reporting.Designer.Blazor/Components/DataSourceEditorDialog.razor.cs) · [Provedor JSON](../src/Reporting.DataSources.Json)

**5B · Cabeçalhos e rodapés compartilhados.** Validar com dois modelos reais se blocos reutilizáveis resolvem a necessidade de marca, paginação e rodapé. A proposta inicial é referenciar blocos com identidade e versão, respeitando a resolução de recursos do host. Avaliar herança integral de modelos se surgirem requisitos que os blocos não atendam. **Aceite:** pré-visualizar uma atualização comum em dois modelos, aplicá-la preservando suas personalizações e conseguir reproduzir um documento com a versão anterior.

## Execução do incremento 1A

O builder acrescenta medidas com `Measure(title, expression, aggregation, style, conditionalFormats)`. As células guardam a expressão e o título opcional, e os serializadores nativos preservam ambos. O paginador usa essas mesmas células para desenhar os valores por interseção e por total. A matriz de aceite ganhou cobertura automatizada na paginação após reabertura de REPX e REPJSON. A edição visual da coleção, a projeção RDL completa e a homologação PDF/XLSX seguem nas etapas 1C e 1D. [Testes de contrato e compatibilidade](../tests/Reporting.Serialization.Tests/TablixMeasureTests.cs)

## Execução do incremento 1B

O motor prepara um plano por ocorrência da matriz. Ele percorre os registros uma vez, agrupa pelos dois eixos, acumula cada medida e concilia os centavos das medidas monetárias. A medição da altura e o desenho das páginas consultam esse plano. Quando a banda de detalhe avança para outro registro pai, ela recebe um novo plano, para que os grupos e as medidas reflitam o contexto daquele registro. [Preparação da matriz](../src/Reporting.Layout/Internal/TablixRenderer.MatrixPlan.cs)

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

O editor de medidas está na grade de propriedades da matriz. Cada medida tem título, expressão e formato. A expressão aceita, por exemplo, `Sum(Fields.Revenue)` ou `Count(Fields.Document)`. Mover ou renomear uma medida preserva a identidade da célula e suas regras condicionais. Adição, remoção e edição usam o histórico da aba do Designer. [Editor](../src/Reporting.Designer.Blazor/Components/MatrixMeasureEditor.razor) · [Teste de edição com desfazer, refazer e reabertura](../tests/Reporting.Designer.Blazor.Tests/MatrixMeasureEditorTests.cs)

Na exportação RDL, a hierarquia declara os grupos e as folhas de medida. Cada folha corresponde a uma posição no corpo, também nos totais dos dois eixos. Na importação, duas colunas com a mesma expressão mantêm seus próprios títulos e formatos. O importador registra avisos para estruturas como linhas de medidas empilhadas, células mescladas e totais com expressões personalizadas. Identificadores e regras condicionais do Omni viajam como propriedades de extensão para reabrir o relatório no Designer. [Escrita RDL](../src/Reporting.Serialization/Internal/RdlWriter.Matrix.cs) · [Leitura RDL](../src/Reporting.Serialization/RdlImporter.Matrix.cs)

### Conferência da matriz de vendas

No projeto de amostras Blazor Server, abra o Designer, escolha **20 · Sales matrix** e clique em **Preview**. Para reproduzir a paginação horizontal, selecione a matriz e altere **Largura mín. de coluna** para **50 mm**. A prévia foi conferida no navegador em uma página e em três páginas, com janeiro, fevereiro e total nessa ordem. A loja Central totalizou 9 unidades e R$ 78,01. A linha final totalizou 10 unidades e R$ 88,00. Os testes reabrem as duas exportações e verificam os valores de cada loja, período e medida pela posição do texto no PDF e pelo endereço e tipo numérico da célula no XLSX. [Exemplo](../samples/Reporting.Samples.CodeFirst/Reports/Sample20_SalesMatrix.cs) · [Teste PDF](../tests/Reporting.Output.Pdf.Tests/SalesMatrixPdfTests.cs) · [Teste XLSX](../tests/Reporting.Output.Excel.Tests/SalesMatrixExcelTests.cs)

O cenário de três medidas também foi exportado com receitas de meio centavo positivas e negativas, campo de contagem nulo e registros em ordem inversa. A leitura do PDF e do XLSX confirma o mesmo centavo residual na mesma loja, a contagem de valores presentes e a soma reconciliada no total. [Teste de conciliação entre os formatos](../tests/Reporting.Output.Pdf.Tests/SalesMatrixCurrencyTests.cs)

### Desempenho da paginação

Medição local em Release, .NET 10.0.15, com BenchmarkDotNet, 1.000 registros, 25 lojas, quatro períodos e totais nos dois eixos. A comparação de uma medida usa a API histórica `.Cell("Fields.Units")` nas duas revisões. As medidas adicionais calculam receita e contagem. Foram usadas duas iterações de aquecimento e cinco de medição. Os valores representam a média por paginação e as alocações gerenciadas por operação. [Benchmark reproduzível](../benchmarks/Reporting.Benchmarks/MatrixMeasureBenchmarks.cs)

| Revisão | Medidas | Tempo médio | Memória alocada |
|---|---:|---:|---:|
| Base `f724c73` | 1 | 12,08 ms | 16,29 MiB |
| Incrementos 1A a 1D | 1 | 8,52 ms | 9,94 MiB |
| Incrementos 1A a 1D | 2 | 9,66 ms | 12,00 MiB |
| Incrementos 1A a 1D | 3 | 12,35 ms | 13,97 MiB |

Para repetir a medição da versão atual, execute `dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --filter "*MatrixMeasureBenchmarks*"`.
