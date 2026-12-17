# Benchmarks

Harness BenchmarkDotNet em `benchmarks/Reporting.Benchmarks`. Serve a dois propósitos: **barreira contra
regressão** de performance e **base factual** para decisões de arquitetura que antes eram tomadas por
intuição.

## Como rodar

```bash
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --filter "*Pagination*"
```

Sem `--filter` abre o seletor interativo; `--list flat` lista tudo. Resultados vão para
`BenchmarkDotNet.Artifacts/results` (markdown + CSV), que é git-ignored. O projeto **nunca é empacotado** —
`Directory.Build.props` força `IsPackable=false` para `*.Benchmarks`, verificado com `dotnet pack`.

Os jobs usam `warmupCount: 1, iterationCount: 3` — sinal suficiente para comparar, execução em minutos e não
em horas. Para um estudo sério (investigar uma regressão específica), suba as iterações.

> **Ler "Allocated" corretamente:** é o total alocado por operação (*churn*), **não** o pico de memória
> retida. Um número alto significa pressão de GC, não necessariamente working set alto.

## Linha de base

Máquina de desenvolvimento (Windows, .NET 10). Números **relativos** são o que importa; os absolutos variam
com o hardware.

### Paginação — como escala com o número de linhas

| Linhas | Tempo | Alocado | Alocado/linha |
|---:|---:|---:|---:|
| 1.000 | 7,3 ms | 9,6 MB | ~9,6 KB |
| 10.000 | 158 ms | 96,7 MB | ~9,7 KB |
| 100.000 | 1,00 s | 963 MB | ~9,6 KB |

**A alocação é perfeitamente linear** — ~9,6 KB por linha, constante nas três escalas. Não há complexidade
escondida O(n²) no caminho de paginação, o que é a boa notícia. A má é o coeficiente: um relatório de 100 mil
linhas movimenta perto de 1 GB, com coletas Gen2 (LOH sob pressão).

**O que isso diz sobre o streaming (ROADMAP item 15):** a materialização da entrada é só uma parte do total.
O grosso é a **saída** — cada linha vira primitivos de layout que o `RenderedReport` guarda até o export. Ou
seja, transformar a leitura em streaming reduz o pico, mas **não** derruba os ~9,6 KB/linha, porque as páginas
renderizadas continuam em memória. Um ganho real de memória exigiria também streamar o *lado da saída*
(emitir páginas conforme são fechadas, em vez de acumular `RenderedReport`) — escopo bem maior do que o item
15 descrevia. Medir antes evitou refatorar o motor pela metade e concluir que não adiantou.

### Segundo passe (`Page.Total`)

| Cenário | Tempo | Alocado |
|---|---:|---:|
| Passe único | 55,5 ms | 42,8 MB |
| Com `Page.Total` | 115,0 ms | 82,2 MB |
| **Custo** | **2,08×** | **1,92×** |

"Página N de M" **dobra** o custo do layout: o total de páginas só é conhecido depois do primeiro passe, então
o relatório inteiro é paginado duas vezes. É um preço justo pela conveniência, mas agora é um número — quem
tem relatório gigante e não precisa do "de M" sabe exatamente o que economiza.

### Expressões

| Caminho | Tempo | Alocado |
|---|---:|---:|
| Cache quente (mesma expressão) | 891 ns | 1,95 KB |
| Cache frio (expressão nova) | 4.527 ns | 2,46 KB |

O cache de parse do `ExpressionCompiler` vale **~5,1×**. É por isso que o `ReportPaginator` compartilha um
único compilador entre execuções mesmo tendo virado por-execução no resto (`ReportPaginator.cs:63`): o cache é
`ConcurrentDictionary`, então continua seguro e continua pagando.

### Export (5.000 linhas, já paginado)

| Exporter | Tempo | Alocado |
|---|---:|---:|
| PDF (Skia) | 100 ms | 11,7 MB |
| Excel (ClosedXML) | 348 ms | 48,0 MB |

O Excel é **3,5× mais lento e aloca 4,1×** mais que o PDF — apesar de produzir *menos* conteúdo (só texto; ver
a [matriz de fidelidade](rdl-coverage.md#matriz-de-fidelidade--o-que-cada-exporter-preserva)). O custo está em
construir o modelo de objetos do OpenXML via ClosedXML, não no nosso lado.

### Fonte de dados em memória

`DataSourceBenchmarks` mede o `EnumerableDataSource<T>`, que projeta cada POCO num `IReportRecord` por
reflexão, uma vez por linha. Esse custo multiplica pela contagem de linhas **antes** de qualquer trabalho de
layout, então é o piso de quão rápido um relatório pode renderizar.

Existe porque o orçamento vivia como asserção de `Stopwatch` num teste unitário que rodava **só fora do CI** —
media JIT e warmup tanto quanto o código, e deixava a suíte vermelha na máquina do dev e verde no runner. Sem
linha de base publicada ainda; rode com
`dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --filter "*DataSource*"`.

## O que ainda não é medido

- **Import/export RDL** — o `RdlImporter`/`RdlWriter` são os arquivos mais tocados do repo e não têm medição.
- **Pico de memória retida** (working set), que é o que realmente limita um host — `[MemoryDiagnoser]` mede
  churn. Precisaria de um diagnosticador de heap ou medição fora do processo.
- **Concorrência** — throughput com N paginações simultâneas, agora que o paginador é thread-safe.


## Texto formatado

Em 16/12/2026, os exemplos sintéticos simples e mistos produziram o mesmo texto e a mesma quantidade de páginas nas três escalas. Com 100 mil registros, a mediana da paginação passou de 1,84 s para 8,12 s (4,4 vezes). No XLSX, as alocações gerenciadas acumuladas cresceram de 693 para 5.793 MiB (8,4 vezes). As [otimizações G.1 e G.2](#otimizações-g1-e-g2) reduziram esses custos. Use uma expressão simples se precisar de um valor numérico isolado no Excel.

### Reprodução

Execute na raiz com .NET 10 e Arial disponível. Cada chamada inicia um processo. O comando específico usa cronômetro e contadores do .NET, independentemente do BenchmarkDotNet.

```powershell
$project = "benchmarks/Reporting.Benchmarks"
dotnet build $project -c Release
foreach ($iteration in 1..3) {
    foreach ($rows in 1000, 10000, 100000) {
        foreach ($mode in "plain", "rich") {
            dotnet "$project/bin/Release/net10.0/Reporting.Benchmarks.dll" --rich-text $mode $rows
            if ($LASTEXITCODE -ne 0) { throw "Measurement failed" }
        }
    }
}
```

A base simples usa o caminho de texto da etapa A na mesma compilação. A caixa mista usa quatro trechos, com identificador em negrito e valor em azul. Cada registro imprime `Order 1 | 1,25` ou o equivalente para seu identificador. Ambos usam cultura pt-BR, A4, margens de 15 mm, Arial 10 pt, detalhe de 6 mm e medição Skia. Após aquecer todas as saídas com 200 linhas, o processo força uma coleta, monta os dados e cronometra a paginação. Confere o texto de cada linha e a quantidade de registros fora do cronômetro. Grava cada saída em arquivo temporário a partir do mesmo documento paginado.

### Resultados anteriores à G.1 e G.2

Medianas de três processos por combinação, Windows, Intel Core i7-12700H, SDK 10.0.405, Release. Os [18 resultados brutos](benchmarks/rich-text.json) estão na ordem das rodadas, agrupados por modo dentro de cada rodada. A máquina tinha outras atividades. Use estes resultados como referência local e repita em ambiente dedicado antes de definir metas de desempenho.

| Registros | Texto | Páginas | Paginação (ms) | REPDOC (ms) | PDF (ms) | XLSX (ms) | Pico do processo (MiB) |
|---:|---|---:|---:|---:|---:|---:|---:|
| 1000 | Simples | 23 | 46,3 | 15,4 | 82,8 | 133,5 | 120,3 |
| 1000 | Misto | 23 | 188,3 | 73,5 | 220,1 | 867,1 | 135,7 |
| 10000 | Simples | 228 | 383,6 | 199,6 | 577,4 | 993,8 | 154,4 |
| 10000 | Misto | 228 | 1534,4 | 646,0 | 978,9 | 2284,7 | 229,8 |
| 100000 | Simples | 2273 | 1838,4 | 862,9 | 3139,3 | 3000,4 | 436,4 |
| 100000 | Misto | 2273 | 8120,5 | 2067,7 | 9504,7 | 14041,7 | 1067,1 |

O pico é a memória residente máxima do processo, incluindo o aquecimento e todas as saídas. As quatro primeiras medidas de memória abaixo são os bytes gerenciados alocados cumulativamente em cada fase, inclusive objetos já coletados. As três últimas são tamanhos em disco.

| Registros | Texto | Paginação (MiB) | REPDOC (MiB) | PDF (MiB) | XLSX (MiB) | REPDOC (KiB) | PDF (KiB) | XLSX (KiB) |
|---:|---|---:|---:|---:|---:|---:|---:|---:|
| 1000 | Simples | 5,8 | 2,7 | 1,3 | 6,9 | 585,3 | 39,5 | 18,6 |
| 1000 | Misto | 13,4 | 11,5 | 6,0 | 60,7 | 2143,9 | 70,9 | 21,8 |
| 10000 | Simples | 56,0 | 21,9 | 12,5 | 69,0 | 5871,1 | 245,4 | 124,8 |
| 10000 | Misto | 130,4 | 98,8 | 59,2 | 585,4 | 21465,8 | 441,6 | 155,0 |
| 100000 | Simples | 556,9 | 189,0 | 125,6 | 693,0 | 58905,8 | 2312,4 | 1176,8 |
| 100000 | Misto | 1254,2 | 859,7 | 591,3 | 5792,8 | 214861,8 | 4117,6 | 1468,1 |

**Histórico.** Esses tamanhos de `.repdoc` foram medidos no formato JSON anterior. Para o v3 consulte as [medições do pacote indexado](#repdoc-v3).


### Otimizações G.1 e G.2

A G.1 reutiliza a fonte pronta ao inserir cada trecho no ClosedXML. Alterar várias propriedades depois da inserção fazia a biblioteca reconstruir a cadeia de texto a cada alteração. A exportação mantém até 256 combinações de fonte e cor por planilha, evita materializar outra lista para uma linha única e dispensa a resolução de links em caixas sem navegação.

A G.2 compartilha até 256 estilos imutáveis por renderizador de texto, sempre depois de avaliar as expressões do registro. O Skia mantém até 64 combinações de fonte e DPI por contexto e libera os recursos ao descartá-lo. Quando há um resolvedor de fontes configurado, cada medição consulta sua política. Nenhum texto de registro entra no cache de métricas do Skia. A medição de uma linha sem quebra dispensa a divisão em linhas.

Os [18 resultados após as otimizações](benchmarks/rich-text-optimized.json) seguem o mesmo protocolo da base. Cada par mostra a mediana anterior e a nova. A quantidade de páginas permaneceu em 23, 228 e 2.273, respectivamente.

| Registros | Texto | Paginação (ms) | Alocação na paginação (MiB) | XLSX (ms) | Alocação no XLSX (MiB) | Pico do processo (MiB) |
|---:|---|---:|---:|---:|---:|---:|
| 1000 | Simples | 46,3 → 55,6 | 5,8 → 5,8 | 133,5 → 102,1 | 6,9 → 6,9 | 120,3 → 118,8 |
| 1000 | Misto | 188,3 → 107,3 | 13,4 → 8,9 | 867,1 → 305,6 | 60,7 → 15,1 | 135,7 → 132,7 |
| 10000 | Simples | 383,6 → 408,8 | 56,0 → 56,0 | 993,8 → 1156,0 | 69,0 → 68,7 | 154,4 → 162,8 |
| 10000 | Misto | 1534,4 → 831,5 | 130,4 → 86,2 | 2284,7 → 1482,3 | 585,4 → 156,9 | 229,8 → 221,3 |
| 100000 | Simples | 1838,4 → 1815,6 | 556,9 → 556,6 | 3000,4 → 3195,9 | 693,0 → 690,8 | 436,4 → 432,3 |
| 100000 | Misto | 8120,5 → 3018,2 | 1254,2 → 844,9 | 14041,7 → 5544,7 | 5792,8 → 1475,0 | 1067,1 → 1025,6 |

Com 100 mil registros mistos, a paginação levou 62,8% menos tempo e a exportação Excel levou 60,5% menos tempo. As alocações acumuladas caíram 32,6% e 74,5%, respectivamente. O pico do processo caiu apenas 3,9%. As medições não isolam o pico de cada fase.

Também houve aumentos. No lote misto de 100 mil, o PDF passou de 9,50 s para 10,35 s e a gravação do REPDOC de 2,07 s para 2,20 s. No lote simples de 10 mil, o XLSX passou de 0,99 s para 1,16 s. Com três rodadas em máquina compartilhada, não é possível atribuir essas variações a uma causa específica. Os tamanhos dos PDFs e REPDOCs se mantiveram. O limite de leitura continua em 32 MiB.

Na comparação dos exemplos 32 a 34 e do recibo Canvas, os PDFs rasterizados a 144 dpi produziram pixels idênticos. As planilhas coincidiram após resolver os índices das strings compartilhadas. Os documentos gravados diferiram apenas nos identificadores gerados para os elementos de origem.

## REPDOC v3

Na raiz do repositório, execute em Release um processo por cenário.

```powershell
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --repdoc plain 100000
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --repdoc rich 100000
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --repdoc mixed 1000
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --repdoc receipt 1000
```

Homologação G.3D em 17/12/2026, Windows e SDK .NET 10.0.405. Os dois primeiros casos usam registros e o mesmo gerador do teste de texto formatado. Os demais usam quantidade de páginas. `mixed` alterna A4 e A5 paisagem com um pequeno PNG repetido e texto. `receipt` usa bobina de 80 mm. Um aquecimento e 20 aberturas no mesmo arquivo temporário, com cache do sistema operacional. O tempo inclui abrir, conferir metadados e ler a última página. O medidor compara toda a última página física com a original, sem propriedades de fluxo, e valida o documento inteiro separadamente.

| Cenário | Páginas | Pacote em bytes | Expandido em bytes | Mediana / p95 em ms | Alocações medianas / p95 em bytes |
|---|---:|---:|---:|---:|---:|
| Simples | 2.273 | 2.665.898 | 60.592.437 | 11,33 / 18,40 | 3.528.440 / 3.528.680 |
| Formatado | 2.273 | 4.619.180 | 220.291.429 | 18,26 / 25,39 | 3.875.448 / 3.875.688 |
| PNG e papéis variados | 1.000 | 785.881 | 1.415.045 | 4,43 / 9,92 | 1.511.968 / 1.513.552 |
| Bobina | 1.000 | 550.296 | 890.045 | 4,06 / 8,41 | 1.505.744 / 1.507.328 |

Comparação de compressão em bytes. O ensaio concatena os mesmos JSONs em entradas ZIP com Deflate, excluindo manifesto, mapa, índice e descritores de fluxo do gravador real. Os agrupamentos servem apenas para medir tamanho.

| Cenário | Entrada única | Por página | Blocos de 8 | Blocos de 32 |
|---|---:|---:|---:|---:|
| Simples | 906.136 | 2.543.429 | 1.149.080 | 969.738 |
| Formatado | 3.480.403 | 4.496.706 | 3.325.331 | 3.296.654 |
| PNG e papéis variados | 13.221 | 731.382 | 112.673 | 39.910 |
| Bobina | 12.051 | 496.410 | 73.662 | 26.699 |

A entrada por página permite ler a última folha independentemente das anteriores. A repetição de logotipos e de páginas curtas aumenta o custo desse isolamento. A deduplicação de recursos fica para estudo com imagens reais. A medição exclui rede, navegador, reprodução gráfica e impressão. Alocações gerenciadas acumuladas durante a operação diferem do pico de memória. O cenário grande cabe nos limites de leitura indexada e excede o limite padrão de materialização integral.


O [fluxo de CI](../.github/workflows/ci.yml) verifica o caso `rich 100000`. Antes da medição, o gerador confere o texto e a presença de fragmentos nos 100 mil pedidos. O documento expandido precisa superar 32 MiB. O pacote deve ficar abaixo de 10 MiB e o p95 de alocações ao abrir e ler a última página abaixo de 16 MiB. O tempo é informativo porque varia com a máquina e o cache. A validação dos limites foi executada localmente. Consulte a [homologação](plano-p1-3g3-repdoc.md#homologação-local-da-g3d) para o escopo da distribuição.
