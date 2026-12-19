# Paginação incremental de relatórios agrupados

Quando uma consulta já devolve os dados em ordem de grupo, a aplicação pode entregar a primeira página enquanto a fonte ainda está aberta. A P2.1C atende listagens de detalhe com uma única fonte. A mesma configuração vale para definições criadas no Designer ou por Code First.

## Como habilitar

1. Agrupe o relatório por `Fields.Store` e depois por `Fields.Product`. Vincule o detalhe à fonte `Sales`.
2. Garanta na origem a ordem crescente por loja e, dentro de cada loja, por produto. Prefira chaves numéricas estáveis. Para texto, a ordenação precisa coincidir com `String.CompareOrdinal`, inclusive para acentos e maiúsculas. Valores nulos vêm primeiro.
3. Informe os nomes simples dos campos em `PaginationRequest.OrderedGroupFields`, do grupo externo ao interno. Essa declaração da aplicação não reordena os dados nem é gravada no modelo do relatório.
4. Consuma as páginas à medida que chegam. O exemplo recebe a definição pronta, o registro de fontes e uma função que processa cada página.

```csharp
using Reporting;
using Reporting.DataSources;
using Reporting.Layout;

static async Task RenderAsync(
    ReportDefinition definition,
    DataSourceRegistry sources,
    Func<RenderedPage, CancellationToken, Task> consume,
    CancellationToken cancellationToken)
{
    var request = new PaginationRequest
    {
        Definition = definition,
        DataSources = sources,
        OrderedGroupFields = ["Store", "Product"]
    };

    await foreach (var page in new ReportPaginator().StreamPagesAsync(request, cancellationToken))
    {
        await consume(page, cancellationToken);
    }
}
```

Para um único grupo por loja, use `["Store"]`. Para uma fonte SQL, uma ordenação por `Store, Product, Id` também permite desempatar os itens dentro de cada produto. O mecanismo verifica as chaves de grupo durante a leitura. A primeira chave diferente precisa crescer. Quando a loja muda, o produto pode voltar ao primeiro valor.

Se a ordem for violada, a execução lança `InvalidOperationException` com o nível do grupo. A fonte não é reaberta. Páginas já entregues podem estar incompletas em relação ao relatório inteiro. Para publicar um arquivo apenas se a operação terminar com sucesso, escreva em um destino temporário e confirme a saída ao final.

## Subtotais e limites

O rodapé lê o último registro do grupo encerrado. Cada grupo aberto mantém seus próprios acumuladores, inclusive ao repetir cabeçalhos na página seguinte. O cabeçalho vê os registros já processados naquele ponto. Use o rodapé para o subtotal completo.

| Expressão | Resultado |
|---|---|
| `Subtotal {Fields.Store} = {Sum(Fields.Amount, 'Group'):C}` | Soma com formatação monetária |
| `{Avg(Fields.Amount, 'Group'):N2}` | Média com duas casas. Também aceita `Average` |
| `{Count(Fields.Amount, 'Group')}` | Quantidade de valores preenchidos |
| `{CountRows('Group')}` | Todas as linhas do grupo |

O caminho incremental reconhece agregações diretas de campos simples no escopo `'Group'`. Preserva os critérios de soma, média e contagem do avaliador convencional. O estado dos totais depende da profundidade e da quantidade de campos agregados.

O motor escolhe a execução convencional antes de abrir a fonte se a declaração faltar, se a sequência não corresponder à definição ou se o plano exigir histórico. Entre os casos estão `Page.Total`, totais globais, escopos nomeados, agregações de expressões compostas, `KeepTogether` do grupo, filtros ou ordenações do relatório, variáveis de grupo, campos calculados da fonte, subdetalhes e matrizes. O exemplo 01 original pede total geral e total de páginas e continua nesse caminho. A projeção analítica do Excel mantém suas regras próprias.

`StreamPagesAsync` usa um produtor em segundo plano com uma página de espera. O número de linhas lidas até a primeira página pode variar com o agendamento. Use um host com suporte a threads, como um servidor .NET. O provedor também precisa entregar linhas sob demanda e respeitar o cancelamento. Interromper a enumeração libera o leitor. Materializar a consulta com `ToList`, chamar `PaginateAsync` para reter o relatório completo ou guardar todas as páginas no consumidor aumenta a memória usada.

## Medições locais

Windows, .NET 10, SDK 10.0.405, configuração Release. Cada execução inicia um processo novo, gera registros sob demanda com `EnumerableDataSource` e descarta as páginas após conferir os identificadores em ordem e cada subtotal. A medição inclui a primeira compilação em tempo de execução a partir da chamada de paginação. Não inclui inicialização do processo, consulta remota, navegador, impressão ou gravação de PDF.

Medianas de três execuções por cenário com grupos de 100 linhas. As colunas de tempo total incluem a conferência das páginas. Os dois modos produziram a mesma quantidade de páginas em cada volume.

| Linhas | Páginas | Modo | Linhas lidas na primeira página | Primeira página | Pico residente | Tempo total |
|---:|---:|---|---:|---:|---:|---:|
| 1.000 | 25 | Incremental | 42 | 358,4 ms | 54,8 MiB | 0,42 s |
| 1.000 | 25 | Convencional | 1.000 | 255,0 ms | 52,1 MiB | 0,30 s |
| 10.000 | 249 | Incremental | 42 | 360,4 ms | 62,0 MiB | 0,79 s |
| 10.000 | 249 | Convencional | 10.000 | 283,0 ms | 79,4 MiB | 0,50 s |
| 100.000 | 2.488 | Incremental | 43 | 374,4 ms | 69,7 MiB | 2,98 s |
| 100.000 | 2.488 | Convencional | 100.000 | 791,8 ms | 221,3 MiB | 2,42 s |
| 1.000.000 | 24.872 | Incremental | 66 | 346,0 ms | 69,9 MiB | 7,90 s |
| 1.000.000 | 24.872 | Convencional | 1.000.000 | 4.650,2 ms | 1.559,5 MiB | 10,51 s |

Com um milhão de linhas, o pico residente caiu 95,5%. A primeira página incremental chegou após 44 a 71 linhas nas três execuções. A alocação gerenciada acumulada foi de 5.612,9 MiB no modo incremental e 7.280,3 MiB no convencional. Esse contador inclui memória já recuperada pelo coletor. O pico residente mede a memória física do processo inteiro.

Nos dois volumes menores, o modo convencional entregou a primeira página mais cedo. Em 100 mil registros, o incremental antecipou a primeira página e consumiu menos memória, mas levou mais tempo para terminar. Os resultados dependem da carga da máquina e do provedor.

**Grupo único de um milhão de linhas.** O modo incremental produziu 24.391 páginas, com primeira página em 336,6 ms, pico de 69,2 MiB e tempo total de 6,36 s. O subtotal final foi conferido sem acumular as linhas do grupo.

**Cancelamento após a primeira página.** Com um milhão de linhas disponíveis e grupos de 100, a mediana até o encerramento do produtor foi de 4,97 ms, com 43 linhas lidas ao final. Os testes também verificam o fechamento do leitor quando a fonte está aguardando a próxima linha.

## Como reproduzir

Execute no PowerShell na raiz da solução. Cada comando mostra o tempo até a primeira página, as linhas lidas, o tempo total, o pico de memória residente do processo e a alocação acumulada, ou o tempo de encerramento para `cancel`.

```powershell
dotnet build benchmarks/Reporting.Benchmarks -c Release
$dll = "benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll"
foreach ($run in 1..3) {
    foreach ($mode in "stream", "snapshot") {
        foreach ($count in 1000, 10000, 100000, 1000000) {
            dotnet $dll --grouped-pages $mode $count 100
        }
    }
    dotnet $dll --grouped-pages stream 1000000 1000000
    dotnet $dll --grouped-pages cancel 1000000 100
}
```

Consulte o [benchmark](../benchmarks/Reporting.Benchmarks/GroupedPageMeasurement.cs) e os [testes de paridade, ordem e cancelamento](../tests/Reporting.Layout.Tests/SequentialGroupPaginationTests.cs).
