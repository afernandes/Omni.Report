# Fontes de dados · validação integrada da P1.5F

## F.1 · Responsabilidades

| Ponto de extensão | Responsabilidade |
| --- | --- |
| `CatalogSource` | Descreve o recurso, os argumentos, as operações permitidas e as capacidades de autoria. O identificador do provedor é livre. |
| `SourceCatalog` | Resolve a referência no escopo do host, verifica permissões e prepara os valores tipados. `Inspect` pode retornar somente o esquema. |
| `SourceWizard` | Mantém o rascunho, a seleção, os valores temporários e a amostra. Usa `SampleFormat` e `UsesHttpGet` para escolher as ações disponíveis. |
| `DataSourceRegistry` e `BoundSource` | Resolvem a fonte declarada em cada execução e projetam os campos, tipos e nomes escolhidos. |
| `SourceBuffer` | Limita a leitura de documentos que precisam ser carregados por inteiro. Lê no máximo um byte adicional para identificar excesso. O CSV e o XML de execução local mantêm leitura sequencial. |

A prévia amostrada usa o menor limite entre o catálogo e o assistente para fontes vinculadas. Com o catálogo configurado para 50 registros e o assistente para 100, a fonte vinculada entrega até 50. Ao atingir esse valor, o indicador alerta sobre possíveis totais parciais. O leitor não consome um registro adicional para descobrir se há mais dados. A execução integral exige autorização própria.

## F.2 · Registrar um provedor externo

O [InventoryProvider](../samples/Reporting.Samples.BlazorServer/Data/InventoryProvider.cs) pertence ao aplicativo de exemplo. A implementação não depende do projeto do Designer. A função `Inspect` informa as colunas sem buscar registros. A função `ReadAsync` simula a latência de um estoque remoto durante a amostragem e respeita o token de cancelamento.

1. Execute `dotnet run --project samples/Reporting.Samples.BlazorServer --launch-profile http` e abra `/designer`.
2. Em **Arquivo → Novo → Tabular**, adicione a fonte `Items` e escolha **Warehouse → Inventory**.
3. Clique em **Ler campos** para obter o esquema. Clique em **Carregar amostra**, use **Parar** durante a consulta e repita a leitura. A grade deve mostrar Notebook e Pencil.
4. Aplique os campos, avance até a prévia, execute e crie o relatório. Salve com Ctrl+S.
5. Reinicie o servidor e reabra o arquivo. Execute a prévia e exporte o PDF. Confira os códigos `001` e `002` e os custos 14,95 e 1,25.

Para adaptar o exemplo, copie o provedor para o host e inclua `InventoryProvider.Register()` na lista de recursos do [catálogo por escopo](../samples/Reporting.Samples.BlazorServer/SampleSources.cs). Em produção substitua a autorização irrestrita pela política do usuário e da empresa. Substitua os dados sintéticos e a espera simulada pela consulta do serviço. Aplique os limites na origem sempre que possível.

No mesmo projeto, estes são os passos equivalentes para o Code First.

```csharp
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.Samples.BlazorServer;

var inventory = InventoryProvider.Register();
var catalog = new SourceCatalog([inventory]);
var report = ReportBuilder.Create("Inventory")
    .UseSourceCatalog(catalog)
    .DataSource("Items", inventory.Bind(),
        new DataField("Sku", typeof(string)),
        new DataField("Product", typeof(string)),
        new DataField("Quantity", typeof(long)),
        new DataField("Cost", typeof(decimal)))
    .DetailDataSet("Items")
    .Detail(d =>
    {
        d.Height(10);
        d.Text(t => t.Expression("Fields.Sku")).At(0, 0).Size(25, 10);
        d.Text(t => t.Expression("Fields.Product")).At(30, 0).Size(70, 10);
        d.Text(t => t.Expression("Fields.Quantity")).At(105, 0).Size(25, 10);
        d.Text(t => t.Expression("Fields.Cost")).At(135, 0).Size(35, 10);
    })
    .Build();

var pages = await report.PaginateAsync();
```

Os [testes do editor](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Data/Sources/SourceWizardTests.cs) comparam a definição do Designer e a do Code First e reabrem o pacote e o JSON nativo com valores novos, incluindo nomes alternativos, data, valor decimal e nulo.

## Medir a leitura

A etapa F.3 usa o [medidor de fontes](../benchmarks/Reporting.Benchmarks/Sources/SourceMeasurement.cs). Execute na raiz do repositório.

```powershell
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --sources
```

O ensaio aquece cada caminho com 100 registros e depois gera 100 mil registros de dois campos, `Id` e `Amount`. Cada valor é 12,50. O programa verifica a ordem e a soma, a liberação dos fluxos e o cancelamento depois da primeira linha. A amostra de 50 linhas soma 625,00 e a execução completa soma 1.250.000,00. O servidor HTTP é local e envia o corpo sem compressão.

Resultado de uma execução local em Release. Os tempos incluem abertura, leitura e projeção. A preparação dos dados sintéticos fica fora da medição. A coluna de alocação mostra o total acumulado de bytes gerenciados do processo durante a execução completa, incluindo o servidor local no caso HTTP. Não representa pico de memória ou memória retida. Os números são referências locais, sujeitos à carga da máquina.

| Fonte | Amostra de 50 (ms) | Primeira linha na execução completa (ms) | Leitura completa (ms) | Alocação (MiB) | Bytes até a primeira linha da execução completa |
| --- | ---: | ---: | ---: | ---: | ---: |
| Aplicação | 0,72 | 0,03 | 781,90 | 46,56 | Sem fluxo de bytes |
| CSV | 0,64 | 0,07 | 509,61 | 70,20 | 4.096 |
| JSON | 448,52 | 55,72 | 356,16 | 121,38 | 2.788.896 |
| XML | 426,86 | 0,09 | 776,04 | 186,29 | 32.768 |
| HTTP JSON | 84,87 | 92,18 | 395,98 | 136,38 | 2.788.896 |
| HTTP XML | 286,90 | 56,68 | 835,04 | 202,32 | 4.288.902 |

CSV e XML local permitem interromper a execução antes de consumir o restante do arquivo. Na amostragem, o XML examina o documento completo para descobrir coleções. JSON e as duas respostas HTTP consomem o documento dentro do limite configurado antes da primeira linha. Para HTTP, os bytes representam o tamanho conhecido do corpo de teste, sem cabeçalhos. Reduzir o número de linhas da grade não reduz automaticamente os bytes transferidos. A paginação remota permanece na P2.5.

## F.4 · Verificar privacidade e permissões

- O [teste de isolamento](../tests/DataSources/Reporting.DataSources.Providers.Tests/CatalogBoundaryTests.cs) usa duas políticas para o mesmo recurso. A revogação entre amostra e execução bloqueia a leitura. Uma fonte de mesmo nome não substitui a fonte negada.
- Os [testes HTTP](../tests/Reporting.CodeFirst.Tests/Http/HttpResourceTests.cs) usam um servidor local e credenciais sintéticas. Eles verificam os argumentos enviados, o tratamento de erros, os limites, os redirecionamentos e a persistência. O teste do editor verifica que a amostra manual não abre o recurso remoto.
- No navegador, a fonte JSON foi aplicada, desfeita e refeita. A inspeção do pacote descompactado encontrou a referência ao catálogo sem as cidades da amostra. A validação é específica dos dados de teste. A aplicação continua responsável pela proteção dos registros de acesso do seu servidor e pelos valores padrão de parâmetros que cadastrar.

## F.5 · Interação e acessibilidade

O roteiro com Edge inclui as larguras de 390, 768 e 1366 px, os temas claro e escuro e os idiomas inglês e pt-BR. Use Enter sobre o botão do recurso. O foco vai para **Alterar fonte** e volta para a pesquisa ao retornar ao catálogo com busca. Teste também uma busca sem resultado, uma coleção vazia, JSON inválido, correção do conteúdo, interrupção e nova consulta.

Em telas estreitas, o seletor do tipo usa uma linha inteira. A região de amostra tem nome acessível e os cabeçalhos identificam as colunas. A validação de foco e semântica no navegador não inclui uma sessão com leitor de tela nativo.
