# P2.4A · Medições de reuso de documentos

**Decisão após revisão do cenário de uso.** P2.4A concluída. Adiar B–F. Se cada revisão for usada uma única vez, o modelo prevê zero acertos. Não há economia de preparação e a retenção consome espaço. Para a listagem de 1 milhão, a soma das medianas de preparação e gravação chega a 17,43 s frente a 6,46 s para apenas preparar. A escrita adicional de 10,97 s só se justifica se o aplicativo precisar do arquivo ou demonstrar reuso suficiente. Não confundir essa estimativa com tempo de impressão ou exportação.

A opção B do [plano](plano-p2-4-cache-documentos.md) foi aprovada. Esta etapa mede alternativas no projeto de benchmarks. Ela não instala um serviço de cache na aplicação. Consulte os [resultados consolidados](benchmarks/document-reuse.json) e as [medições exploratórias anteriores](medicoes-p2-4.md). As cargas têm textos e caminhos de execução diferentes. Não comparar números entre as duas séries como regressão.

## A.1 · Reproduzir e estimar a frequência de reuso

Execute na raiz com .NET 10 e Python 3. Use uma pasta de saída nova. O [orquestrador](../tools/quality/document_reuse.py) compila em Release, separa os cenários em processos, mantém as observações em JSONL e calcula `summary.json`. A gravação sem cache de arquivos requer Windows. Nas outras plataformas a matriz não inclui essa série.

```powershell
$env:DOTNET_PROCESSOR_COUNT = "6"
python -B tools/quality/document_reuse.py ./artifacts/reuse-a
python -B -m unittest discover -s tools/quality -p test_document_reuse.py
```

Para repetir um cenário isolado após o build, use os comandos abaixo. Os argumentos finais são linhas e repetições. Separe os processos para que o pico residente de um não seja atribuído a outro. Use diretório temporário com alguns GiB livres em volume local privado.

```powershell
$dll = "benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll"
dotnet $dll --reuse simple 1000000 3
dotnet $dll --reuse grouped 100000 3
dotnet $dll --reuse labels 10000 20
dotnet $dll --reuse images 10000 20
dotnet $dll --reuse slow 10000 20
dotnet $dll --reuse-burst 1000 20
dotnet $dll --reuse-readers 1000000 20
dotnet $dll --reuse-io 1000000 20
dotnet $dll --reuse-burst 1000 60
```

Não há telemetria de uso real nesta coleta. O padrão modela cinco visitas à mesma revisão. Para usar dados da aplicação, conte no host quantas visitas pertencem à **mesma revisão autorizada** na janela de validade. Separe por cenário, descarte identificadores e envie somente a distribuição agregada. Uma alteração de permissão, idioma, dados ou parâmetros inicia outra contagem. Não envie nomes, filtros, chaves de relatório, identificadores de empresa ou usuário. A ferramenta aceita apenas contagens inteiras positivas.

```json
{"1": 70, "2": 20, "5": 10}
```

No exemplo, 100 revisões receberam 160 visitas, com até 60 acertos (37,5%) se houver espaço e validade suficientes. Para recalcular as projeções com esse histograma em `visits.json`, reaproveite as observações brutas. A operação substitui o resumo da pasta.

```powershell
python -B tools/quality/document_reuse.py ./artifacts/reuse-a --summarize-only --histogram visits.json
```

## A.2 e A.3 · Fluxo e preparação por cenário

Windows, SDK .NET 10.0.405, Release, seis processadores lógicos expostos ao .NET. Cada série sequencial teve um aquecimento de até 2 mil linhas. Foram 20 passagens por cenário de 10 mil, três por cenário de 100 mil e três na listagem de 1 milhão. A listagem usa uma linha de texto com chave sintética e identificador sequencial. O agrupado usa grupos ordenados de cem com subtotal. As etiquetas têm três colunas de altura fixa com espaçamento. As imagens usam o mesmo PNG de um pixel por registro, para medir a presença da primitiva, sem simular fotografias. A fonte lenta executa uma consulta recursiva real em SQLite em memória com um atraso artificial de 100 ms por leitura. A dependência do conector foi adicionada somente ao benchmark.

O [ensaio sequencial](../benchmarks/Reporting.Benchmarks/DocumentReuse/ReuseMeasurement.cs) compara duas execuções da fonte. A primeira entrega páginas incrementais e confere todas as linhas. A segunda prepara o documento inteiro em arquivo temporário e lê a primeira página. Ela é reutilizada para nova leitura e para gravar o REPDOC. O ensaio abre o arquivo, lê a primeira e a última, reabre com outro leitor e confere a sequência inteira. Valida ordem, contagem de páginas, subtotais, presença de imagens e ausência de leituras adicionais da fonte. Não mede navegador, rasterização ou tempo de impressão.

**Medianas em ms.** Fluxo inicial mede até o recebimento da primeira página. Preparar inclui a primeira leitura do temporário. Reter mede uma segunda leitura da primeira página, sem custo de localização, autorização ou montagem de uma política de cache. Reabrir inclui abrir o arquivo recém-gravado e ler a primeira página. A conferência integral usa um leitor já aberto.

| Cenário | Linhas | Páginas | Fluxo inicial | Fluxo total | Preparar | Reter | Gravar v4 | Reabrir | Conferir v4 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Simples | 10.000 | 228 | 5,38 | 34,13 | 74,89 | 0,25 | 110,78 | 1,38 | 64,81 |
| Agrupado | 10.000 | 232 | 6,71 | 59,45 | 95,07 | 0,22 | 115,43 | 1,28 | 65,36 |
| Etiquetas | 10.000 | 334 | 0,87 | 26,37 | 79,19 | 0,20 | 136,79 | 1,51 | 71,09 |
| Imagens | 10.000 | 228 | 5,24 | 31,08 | 91,39 | 0,35 | 161,74 | 1,48 | 90,97 |
| SQLite + atraso | 10.000 | 228 | 113,18 | 137,78 | 169,90 | 0,24 | 108,59 | 1,34 | 60,17 |
| Simples | 100.000 | 2.273 | 7,62 | 504,03 | 1.209,68 | 0,59 | 1.862,44 | 20,88 | 1.022,02 |
| Agrupado | 100.000 | 2.319 | 8,86 | 825,28 | 1.710,40 | 0,31 | 1.796,35 | 15,32 | 1.037,91 |
| Etiquetas | 100.000 | 3.334 | 5,82 | 299,27 | 877,33 | 0,22 | 1.360,86 | 11,70 | 722,25 |
| Imagens | 100.000 | 2.273 | 6,41 | 336,83 | 1.026,71 | 0,63 | 1.645,21 | 11,40 | 935,72 |
| SQLite + atraso | 100.000 | 2.273 | 115,02 | 413,82 | 762,60 | 0,26 | 1.138,08 | 15,39 | 672,14 |
| Simples | 1.000.000 | 22.728 | 6,68 | 2.722,29 | 6.461,48 | 0,22 | 10.966,22 | 78,73 | 6.231,42 |

**Ocupação e E/S em MiB.** Tamanhos lógicos do temporário, do ZIP e do conteúdo expandido. Leituras contabilizadas na interface Stream, incluindo diretório e metadados na primeira e apenas o percurso adicional na integral. O cache do SO e o dispositivo podem servir números diferentes de bytes. Pico é o maior conjunto de trabalho do processo, incluindo aquecimento. Alocações são acumuladas em toda a passagem, incluindo os dois percursos de geração, serializações e objetos já coletados.

| Cenário | Linhas | Temporário | ZIP | Expandido | Ler primeira | Ler todas | Pico | Alocações |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Simples | 10.000 | 7,65 | 0,22 | 5,63 | 0,04 | 0,19 | 88,31 | 166,53 |
| Agrupado | 10.000 | 7,81 | 0,24 | 5,75 | 0,04 | 0,20 | 97,76 | 208,09 |
| Etiquetas | 10.000 | 10,00 | 0,32 | 6,40 | 0,06 | 0,28 | 87,68 | 201,06 |
| Imagens | 10.000 | 12,99 | 0,32 | 9,43 | 0,04 | 0,28 | 88,83 | 241,46 |
| SQLite + atraso | 10.000 | 7,65 | 0,22 | 5,63 | 0,04 | 0,19 | 91,55 | 163,18 |
| Simples | 100.000 | 76,55 | 2,23 | 56,44 | 0,36 | 1,91 | 96,66 | 1.657,03 |
| Agrupado | 100.000 | 78,16 | 2,36 | 57,58 | 0,37 | 2,03 | 102,56 | 2.069,42 |
| Etiquetas | 100.000 | 100,12 | 3,24 | 64,14 | 0,53 | 2,77 | 100,27 | 2.007,82 |
| Imagens | 100.000 | 129,97 | 3,14 | 94,40 | 0,36 | 2,82 | 98,76 | 2.402,97 |
| SQLite + atraso | 100.000 | 76,55 | 2,23 | 56,44 | 0,36 | 1,91 | 101,33 | 1.623,59 |
| Simples | 1.000.000 | 766,46 | 22,27 | 565,37 | 3,55 | 19,07 | 146,70 | 16.573,73 |

O documento maior exige limites explícitos. O ensaio gerado localmente usa 30 mil páginas, 512 MiB de pacote, 32 MiB de metadados, 1.500 MiB expandidos e 1.500 MiB de temporário. A leitura permanece indexada. O produto mantém seus padrões. Na implementação, recusar a retenção acima das cotas e preservar o processamento autorizado sempre que possível. Para 1 milhão de linhas, a primeira página incremental foi entregue sem esperar a preparação das 22.728 páginas.

## A.4 · Concorrência e acesso em disco

O [ensaio de solicitações](../benchmarks/Reporting.Benchmarks/DocumentReuse/ReuseBurst.cs) inicia os interessados por uma barreira assíncrona. Cada solicitação pede a primeira página de mil registros SQLite com latência controlada. A definição é construída previamente em ambos os caminhos. Uma execução de aquecimento e 20 repetições por combinação. A ordem entre a referência independente e a geração coordenada é alternada. O ensaio usa uma coleção local de tarefas por chave, sem reaproveitar resultados de uma rodada na seguinte. Confere a chave no texto, produtores e contagem de registros. Cada acesso ao REPDOC usa um leitor independente.

Os percentis são de latências individuais desde a liberação da barreira, incluindo espera pelo agendador. p50 é a mediana e p95 usa o posto superior de 95%. Há 20, 80 ou 320 observações por célula conforme o número de solicitantes. As observações de uma mesma rodada estão correlacionadas. Séries com menos de 20 observações não recebem p95. Consultas representam enumerações da fonte por rodada, não chamadas internas de metadados do driver.

| Leitores | Chaves | Leituras independentes → coordenadas | Independente p50 / p95 (ms) | Ausência p50 / p95 (ms) | Diferença p95 | Retido p95 (ms) | Reaberto p95 (ms) |
|---:|---:|---|---:|---:|---:|---:|---:|
| 1 | 1 | 1 → 1 | 129,69 / 160,10 | 132,04 / 170,04 | 6,2% | 5,13 | 5,87 |
| 4 | 1 | 4 → 1 | 125,20 / 153,16 | 120,30 / 131,08 | -14,4% | 2,52 | 4,49 |
| 4 | 4 | 4 → 4 | 130,35 / 137,13 | 127,93 / 138,26 | 0,8% | 1,72 | 5,24 |
| 16 | 1 | 16 → 1 | 164,66 / 189,64 | 124,25 / 134,70 | -29,0% | 7,96 | 10,20 |
| 16 | 16 | 16 → 16 | 161,51 / 185,27 | 167,02 / 198,58 | 7,2% | 3,22 | 5,64 |

O p95 de ausência excedeu a tolerância de 5% nas combinações de leitores/chaves 1-1, 16-16. Repetir a medição e investigar antes da adoção.

### Confirmação do custo de coordenação

Como o primeiro ensaio ultrapassou o limite em duas combinações, repetimos todas em processo separado com 60 rodadas por combinação, sem mudar o código medido nem os limites. O orquestrador preserva as duas séries. Não combinar as amostras para ocultar variações entre processos.

| Leitores | Chaves | Independente p95 (ms) | Coordenado p95 (ms) | Diferença | Consultas evitadas por rodada |
|---:|---:|---:|---:|---:|---:|
| 1 | 1 | 151,98 | 153,57 | 1,0% | 0 |
| 4 | 1 | 151,03 | 139,15 | -7,9% | 3 |
| 4 | 4 | 145,90 | 143,21 | -1,8% | 0 |
| 16 | 1 | 200,05 | 139,53 | -30,3% | 15 |
| 16 | 16 | 198,81 | 194,28 | -2,3% | 0 |

Na confirmação, as cinco combinações passaram no limite de 5%. A meta de produção permanece em avaliação. A variação entre processos impede atribuir toda diferença à coordenação. Medir o caminho sem reuso, o custo de autorização e a construção da chave na P2.4B. Não ativar o cache automaticamente.

### Documentos grandes já disponíveis

O [ensaio de leitores](../benchmarks/Reporting.Benchmarks/DocumentReuse/ReuseReaders.cs) prepara 16 documentos com prefixos distintos para cada volume e mantém apenas o primeiro temporário. Geração e gravação ficam fora da janela medida. Uma rodada de aquecimento e outras 20 por combinação. Cada solicitação verifica o primeiro item da chave esperada. O temporário é compartilhado pelos leitores de uma mesma chave. Cada acesso ao ZIP abre o próprio arquivo. O p95 inclui a espera por execução. Os tempos de cada rodada completa e as alocações estão no JSON.

| Linhas | Leitores | Temporário compartilhado p50 / p95 (ms) | Mesmo ZIP p50 / p95 (ms) | ZIPs distintos p50 / p95 (ms) |
|---:|---:|---:|---:|---:|
| 10.000 | 1 | 0,46 / 0,76 | 2,53 / 4,00 | — |
| 10.000 | 4 | 0,85 / 2,08 | 1,81 / 4,35 | 1,59 / 3,67 |
| 10.000 | 16 | 2,29 / 4,63 | 3,50 / 5,91 | 3,00 / 5,52 |
| 100.000 | 1 | 0,31 / 0,42 | 6,71 / 13,96 | — |
| 100.000 | 4 | 0,75 / 1,57 | 12,55 / 28,05 | 12,04 / 26,29 |
| 100.000 | 16 | 2,95 / 7,84 | 47,93 / 79,82 | 47,36 / 81,62 |
| 1.000.000 | 1 | 0,45 / 0,79 | 109,77 / 141,86 | — |
| 1.000.000 | 4 | 1,13 / 2,33 | 249,05 / 298,01 | 246,75 / 307,16 |
| 1.000.000 | 16 | 3,82 / 11,53 | 782,86 / 972,48 | 805,43 / 996,92 |

Com 16 leitores e 1 milhão de linhas, as alocações gerenciadas medianas por rodada foram de 1,39 MiB no temporário (uma chave) e 496,96 MiB com aberturas independentes do mesmo REPDOC. O pico do processo inclui a preparação das 16 cópias e não mede só os leitores. A abertura do v4 percorre diretório e descritores a cada vez. Testar o reaproveitamento do índice validado por geração imutável e limitar aberturas concorrentes antes de considerar um novo formato. O ensaio não isola quanto da diferença se deve ao índice, à descompressão, ao agendamento ou ao coletor de lixo.

### Primeira abertura e reabertura

O [ensaio de disco](../benchmarks/Reporting.Benchmarks/DocumentReuse/ReuseDisk.cs) grava cada cópia nova por E/S alinhada com `FILE_FLAG_NO_BUFFERING` e `WriteThrough`, fecha o arquivo e abre duas vezes pelo leitor usual. A gravação e a exclusão não fazem parte do tempo. A primeira abertura aproxima uma leitura fria do cache de arquivos do Windows. Não houve limpeza do cache do sistema, controle da memória interna do SSD ou garantia de disco físico frio. São 20 pares medidos após um aquecimento.

| Linhas | Primeira abertura p50 / p95 (ms) | Reabertura p50 / p95 (ms) |
|---:|---:|---:|
| 10.000 | 2,76 / 3,27 | 2,06 / 2,68 |
| 100.000 | 7,48 / 12,33 | 6,59 / 14,48 |
| 1.000.000 | 100,14 / 143,54 | 97,78 / 119,27 |

## A.5 · Critérios e recomendação

Para `V` visitas a `R` revisões válidas, o custo de referência até a primeira página após preparação integral é `V × preparar`. Com retenção, é `R × preparar + (V − R) × reter`. Persistindo sempre, é `R × (preparar + gravar) + (V − R) × reabrir`. Aplicar as fórmulas em cada passagem e calcular a mediana das economias relativas. Não usar o fluxo incremental como denominador dessa conta.

| Cenário | Linhas | Economia projetada com retenção | Economia projetada com v4 |
|---|---:|---:|---:|
| Simples | 10.000 | 79,7% | 49,0% |
| Agrupado | 10.000 | 79,8% | 54,4% |
| Etiquetas | 10.000 | 79,8% | 43,7% |
| Imagens | 10.000 | 79,7% | 42,3% |
| SQLite + atraso | 10.000 | 79,9% | 66,4% |
| Simples | 100.000 | 80,0% | 55,0% |
| Agrupado | 100.000 | 80,0% | 54,2% |
| Etiquetas | 100.000 | 80,0% | 47,2% |
| Imagens | 100.000 | 80,0% | 48,2% |
| SQLite + atraso | 100.000 | 80,0% | 45,7% |
| Simples | 1.000.000 | 80,0% | 45,4% |

A projeção de cinco visitas cobre reaberturas sequenciais enquanto o documento permanece válido e acessível. Não representa ganhos observados em produção. Não inclui autenticação, revisão dos dados, política de descarte, espera por espaço, mudanças de autorização ou exportação completa. O ganho cai para zero na retenção de uma revisão usada uma única vez e fica negativo na persistência compulsória. Se o arquivo já seria gerado, o custo marginal muda.

**Sensibilidade à frequência.** Recalculando o cenário de 1 milhão de linhas com o histograma ilustrativo da A.1 (70 revisões usadas uma vez, 20 usadas duas vezes e 10 usadas cinco vezes), a economia projetada com retenção cai para 37,5%. A gravação obrigatória de todas as revisões aumenta o custo em 68,0%. Esse cálculo supõe que todas as revisões permaneçam disponíveis até o último uso. Cotas ou expiração podem reduzir o benefício.

- **P2.4B** · Em espera. Se houver demanda, avaliar retenção opcional por usuário e processo, cotas em bytes e coordenação por chave válida. O custo para armazenar todos os temporários simultaneamente é alto. Não ativar compartilhamento por padrão. Preservar o caminho sem cache e validar a política real novamente contra os limites de 20% de economia e 5% de regressão no p95.
- **P2.4C** · Decisão adiada até obter frequência de reabertura entre sessões. Medir o custo de converter o temporário para v4 frente a gravar durante a paginação. A API atual exige contagem final e a cópia percorre as páginas novamente. Não introduzir SQLite no produto de cache com base no teste da fonte.
- **P2.4D–F** · Validar cancelamento individual, revogação, isolamento, cota, falhas e fidelidade de todas as saídas antes da adoção em produção. Não usar uma simples chave numérica de benchmark como identidade do produto.
