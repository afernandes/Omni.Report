# R6B a R6D · Refatoração da paginação

A referência é o [motor da R5](https://github.com/afernandes/Omni.Report/tree/110f59d98739c9614c844b04d34b8ecda688142f/src/Reporting.Layout). A [R6A](refatoracao-r6a.md) congelou o comportamento de paginação e os critérios de desempenho. As assinaturas de `IReportPaginator` e `ReportPaginator` foram mantidas.

## Responsabilidades e duração do estado

| Responsável | Duração | Decisões |
| --- | --- | --- |
| [ReportPaginator](../src/Reporting.Layout/ReportPaginator.cs) | Aplicação ou chamada | Compartilha o compilador e o registro de funções do host. Cria uma sessão a cada operação |
| [PaginationSession](../src/Reporting.Layout/Pagination/PaginationSession.cs) | Execução | Isola o avaliador, o resolvedor de código, o cancelamento, o orçamento, as fontes e a entrega das páginas |
| [Passagem](../src/Reporting.Layout/Pagination/PaginationSession.Pass.cs) | Contagem ou saída final | Prepara o contexto, vincula os registros e coordena grupos, detalhes e subdetalhes |
| [PageFlow](../src/Reporting.Layout/Pagination/PageFlow.cs) | Passagem | Reserva espaço para o rodapé, avança colunas, quebra páginas, repete cabeçalhos e calcula o espaçamento de etiquetas |
| [GroupStack](../src/Reporting.Layout/Pagination/GroupStack.cs) | Passagem | Fecha do grupo interno para o externo, mantém o último registro para o rodapé e abre os acumuladores antes do primeiro registro |
| [BandEmitter](../src/Reporting.Layout/Pagination/BandEmitter.cs) | Passagem | Emite bandas inteiras ou divididas, fatias de Tablix, mensagens sem dados, etiquetas e recortes |
| [IterationRow](../src/Reporting.Layout/Pagination/IterationRow.cs) | Registro | Publica os campos qualificados por fonte, inclusive no mestre/detalhe |

O sub-relatório usa uma sessão filha com o orçamento da execução principal. A simulação de `KeepTogether` reutiliza as fontes preparadas e trabalha com um contexto de planejamento. A passagem de contagem descarta as páginas e não observa o resultado solicitado pelo editor de expressões. Cada passagem cria sua própria lista de cabeçalhos a repetir.

O arquivo principal do paginador passou de 1.481 para 78 linhas. O método que coordena uma passagem passou de 346 para cerca de 164 linhas. A sessão continua distribuída em arquivos parciais por responsabilidade. Alterações futuras em quebras devem começar por `PageFlow`, enquanto a divisão de uma banda e o posicionamento das suas primitivas pertencem a `BandEmitter`.

## Equivalência verificada

- Os [testes de sessão](../tests/Reporting.Layout.Tests/PaginationSessionContractTests.cs) comparam a paginação integral, a leitura em ordem inversa no documento preparado e o fluxo sequencial. Também verificam reutilização após erro, cancelamento e teste de expressão.
- O [teste de etiquetas](../tests/Reporting.Layout.Tests/LabelPageFlowTests.cs) verifica encaixe exato de duas etiquetas por coluna, reinício do espaçamento e retângulos de recorte nas mudanças de coluna e de página.
- Na comparação local das duas bibliotecas foram geradas 18 páginas por versão a partir dos exemplos 01, 13, 17, 18, 19, 20, 21, 23, 26, 27 e 28, com cultura pt-BR e os mesmos dados. A comparação inclui grupos, gradientes, matrizes altas e largas, matriz por mestre, marca-d’água, etiquetas e os scripts autorizados do exemplo 28.
- SVG e JSON coincidiram byte a byte por exemplo. No PDF foram comparados página, ordem, texto e coordenadas X/Y de 8.775 caracteres extraídos com PdfPig, com quatro casas decimais. No XLSX coincidiram os XML das planilhas, incluindo células e mesclagens, os estilos e as cadeias compartilhadas. Essa verificação não mede diferenças de rasterização pixel a pixel.

### Suítes em Release

Foram aprovados 2.155 testes, sem falhas, em nove projetos. Layout (240), saída geral (130), PDF (36), Excel (24), Code First (220), Lua (10), serialização (662), Viewer (79) e Designer (754). O teste `OpenEditorAsync_TwoBlocks_ResolvesSymbolsAndUpdatesDiagnostics` foi ignorado porque `OMNIREPORT_TEST_LUALS` não estava configurado. O exemplo 28 exercitou a execução Lua nas quatro saídas. A validação do Viewer e do Designer foi feita pelas suítes de componentes, sem sessão interativa de navegador.

## Desempenho

Use as mesmas dependências, arquitetura, máquina e configuração Release nas duas versões. Execute o mesmo programa de medição com a biblioteca original e com a revisão, alternando a ordem entre processos. Compare o mesmo modo de paginação nos dois lados. O parâmetro opcional `--steady` aumenta o aquecimento de 5 para 30 lotes e a medição de 15 para 25 lotes. Cada lote executa dez paginações.

```powershell
dotnet build benchmarks/Reporting.Benchmarks -c Release
$bench = "benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll"
dotnet $bench --pagination-baseline single --steady
dotnet $bench --pagination-baseline double --steady
```

### Resultado local

Medições em Release no Windows, com o .NET 10 padrão e `--steady`. Para cada cenário, a tabela mostra a mediana de três processos de cada versão, alternando a ordem. Cada relatório processou 1.000 registros.

| Cenário | Páginas em ambas | Tempo R5 → R6 | Bytes alocados R5 → R6 | Pico residente em bytes R5 → R6 |
| --- | ---: | ---: | ---: | ---: |
| Uma passagem | 23 | 3,532 → 2,942 ms | 3.305.432 → 3.265.136 | 69.947.392 → 69.701.632 |
| Duas passagens | 24 | 7,747 → 8,480 ms | 9.816.075 → 9.655.907 | 77.684.736 → 76.025.856 |

O aquecimento curto apresentou variação inclusive na referência de uma passagem, de 4,97 a 10,27 ms. Por isso a comparação final usa o aquecimento estendido nas duas versões. Durante a extração, a alocação em uma passagem aumentou cerca de 1,2% em sete pares de processos. A consulta que procura matrizes com divisão horizontal passou a percorrer os elementos por índice em cada registro, evitando conversões para interfaces de enumeração.

Na medição final, as alocações caíram 1,2% e 1,6%. O tempo caiu 16,7% em uma passagem e aumentou 9,5% em duas. Os três indicadores ficaram dentro dos limites locais de investigação da R6A. A variação entre processos impede generalizar esses tempos para outros relatórios.
