# Desempenho da globalização — P3.6E.4

O [medidor](../benchmarks/Reporting.Benchmarks/GlobalizationMeasurement.cs) compara listagens com uma
caixa de texto por linha de 6 mm. Os três modos devem produzir exatamente o mesmo texto, do primeiro
ao último identificador. A medição inclui paginação incremental e conferência da saída em memória.
Ficam fora criação do modelo, consulta a bancos de dados, exportação e exibição no navegador.

- **Direto** usa `Item {Fields.Id}` sem catálogo e sem idioma solicitado.
- **Incorporado** executa `Tr('line', Fields.Id)` em cada linha, com a tradução de `Line {0}` para `Item {0}` no modelo.
- **Externo** usa a mesma função e tradução por meio de `ReportLanguage.Lookup` em memória. O custo de uma chamada HTTP ou SQL depende do aplicativo.

## Referência local

Intel Core i7-12700H, Windows, SDK 10.0.405, runtime .NET 10.0.16, Release, seis processadores lógicos
visíveis ao .NET. Três processos independentes por combinação de modo e volume, alternando a ordem.
Cada processo aquece o mesmo caminho com 2.000 linhas, inicia uma execução nova e mede desde o início
da enumeração de páginas. A primeira página é a primeira recebida pelo consumidor, antes da validação de seus textos.

Tempo e alocações são medianas. O pico é o maior conjunto de trabalho residente do processo nas três
execuções, incluindo inicialização e aquecimento. A coluna de alocações mede bytes gerenciados acumulados
durante a execução, inclusive objetos já coletados. Os valores de memória estão em MiB.

| Linhas | Modo | Páginas | Primeira (ms) | Total (s) | Pico (MiB) | Alocações (MiB) | Consultas externas por execução |
|---:|---|---:|---:|---:|---:|---:|---:|
| 10.000 | Direto | 228 | 8,03 | 0,292 | 59,2 | 35,4 | 0 |
| 10.000 | Incorporado | 228 | 6,65 | 0,271 | 59,3 | 46,2 | 0 |
| 10.000 | Externo | 228 | 9,42 | 0,302 | 59,5 | 46,2 | 1 |
| 100.000 | Direto | 2.273 | 7,70 | 1,557 | 65,2 | 351,6 | 0 |
| 100.000 | Incorporado | 2.273 | 6,73 | 1,659 | 65,5 | 459,6 | 0 |
| 100.000 | Externo | 2.273 | 6,73 | 1,803 | 65,8 | 459,8 | 1 |
| 1.000.000 | Direto | 22.728 | 8,71 | 3,493 | 66,3 | 3.469,9 | 0 |
| 1.000.000 | Incorporado | 22.728 | 7,02 | 4,126 | 66,8 | 4.602,2 | 0 |
| 1.000.000 | Externo | 22.728 | 8,27 | 4,069 | 66,4 | 4.603,0 | 1 |

[Dados brutos das 27 execuções](benchmarks/globalization.json). O medidor valida a ordem, o número
de linhas, a tradução, a leitura parcial até a primeira página e o número de acertos do provedor.
Cada consulta é registrada em `calls`, cada retorno de tradução em `hits`.

## Interpretação

A primeira página chegou após a leitura de 45 a 47 registros nas três cargas. A versão inicial
esgotou as 2.000 linhas de aquecimento com `Tr()` antes de emitir a primeira página. O paginador
agora reconhece `Tr()`, `ReportLanguage()` e `ReportCulture()` como funções sem dependência do
histórico das linhas. Continuam valendo as demais regras de paginação, inclusive as das funções
usadas nos argumentos, dos totais e das ordenações.

Em 1 milhão de linhas, o tempo mediano aumentou 18,1% com catálogo incorporado e 16,5% com
provedor em relação ao texto direto. A diferença inclui avaliar uma função em cada linha.
O pico ficou abaixo de 67 MiB, mas as alocações acumuladas cresceram cerca de 33%.
A pequena diferença entre os dois catálogos não estabelece vantagem de velocidade.
A compilação em tempo de execução e a carga do computador afetam sobretudo os ensaios curtos.
Use estes valores como referência local, sem impor limites absolutos ao CI.

Após habilitar a paginação incremental, uma execução exploratória com 100 mil linhas e catálogo
incorporado alocou 551.563.424 bytes. Com a reutilização dos marcadores, a mediana foi de
481.910.528 bytes, redução aproximada de 12,6%. O resultado anterior usa uma única amostra.
Para cargas com muitos textos repetidos, a próxima investigação deve medir as alocações na
avaliação de argumentos e na montagem da linha.

## Isolamento e limites

O [teste de concorrência](../tests/Reporting.CodeFirst.Tests/GlobalizationStreamingTests.cs)
mantém quatro leituras abertas na primeira página e verifica 2.000 linhas em cada uma. As execuções
compartilham modelo e dados, usam a mesma chave e variam empresa, usuário, idioma e formatação.
O provedor de cada execução deve retornar apenas os valores daquele contexto.
O aplicativo continua responsável por autorizar o acesso ao catálogo de cada empresa.

A estrutura dos marcadores é reutilizada para as mensagens declaradas. Os argumentos são
formatados a cada chamada. O cache de consultas é por execução e inclui ausências. Conserva
até 20 mil pares de chave e cultura, com chave de até 1.024 caracteres e valor de até 16.384.
Consultas fora desses limites continuam funcionando sem nova retenção. Prefira chaves fixas
com argumentos variáveis. Use `ForExecution()` apenas no escopo de uma geração.

## Reprodução em PowerShell

Na raiz do repositório, execute as três rodadas em sequência. Os identificadores dos modos
na saída são `baseline`, `embedded` e `external`, respectivamente.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '6'
dotnet build benchmarks/Reporting.Benchmarks -c Release
if ($LASTEXITCODE) { throw "Falha na compilação." }
$dll = 'benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll'
$modes = 'baseline', 'embedded', 'external'
$results = foreach ($round in 0..2) {
    foreach ($count in 10000, 100000, 1000000) {
        foreach ($index in 0..2) {
            $mode = $modes[($index + $round) % 3]
            $row = dotnet $dll --globalization $mode $count
            if ($LASTEXITCODE) { throw "Falha em $mode com $count registros." }
            $row | ConvertFrom-Json
        }
    }
}
$results | ConvertTo-Json | Set-Content -Encoding utf8 globalization.json
```
