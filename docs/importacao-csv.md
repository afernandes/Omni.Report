# Importar CSV no Designer e no Code First

O módulo opcional `AndersonN.Omni.Report.DataSources.Csv` lê registros de um fluxo. A aplicação controla o acesso ao recurso. O pacote de exportação `Reporting.Output.Csv` permanece independente.

## Experimente no Designer

1. Execute `dotnet run --project samples/Reporting.Samples.BlazorServer` e abra `/designer`.
2. Escolha **Arquivo → Novo → Tabular → Adicionar fonte de dados** ou **Dados → Adicionar fonte de dados**.
3. Escolha **Products** na categoria CSV. O [exemplo](../samples/Reporting.Samples.BlazorServer/SampleSources.cs) já configura ponto e vírgula, aspas duplas, UTF-8, cabeçalho e cultura `pt-BR`.
4. Clique em **Ler campos**. Confira o código `001` como texto, `19,95` como decimal e o desconto ausente na primeira linha. O ponto e vírgula de `Coffee; premium` faz parte do nome. As aspas duplicadas em `Tea ""Classic""` representam uma aspa literal de cada lado da palavra.
5. Marque os campos desejados, ajuste nome, título e tipo e clique em **Aplicar**. No assistente tabular, avance, confira a prévia e crie o relatório.
6. Salve e reabra com o mesmo recurso cadastrado. O relatório guarda a referência, as opções de leitura e a projeção. Cada execução solicita um novo fluxo ao host.

### Usar um arquivo local

A opção **Arquivo ou texto delimitado** cria um esquema a partir do arquivo ou texto colado. A execução posterior depende de uma fonte que o host forneça pelo nome, com os campos confirmados. Se o objetivo for consultar um recurso cadastrado após salvar, selecione esse recurso e marque **Usar uma amostra local em vez de consultar o recurso**. As linhas da amostra ficam fora do relatório.

```csv
Code;Product;Price;Discount
001;"Coffee; premium";19,95;
002;"Tea ""Classic""";12,50;1,25
003;Café;7,50;
```

| Opção | Comportamento |
| --- | --- |
| Delimitador | Vírgula, ponto e vírgula, tabulação ou barra vertical na interface. |
| Qualificador de texto | Aspas duplas, simples ou nenhum. Dobre o qualificador para escapá-lo. Campos delimitados por aspas podem ocupar várias linhas. |
| Codificação | UTF-8 com ou sem BOM, UTF-16 LE, Windows-1252 ou ISO-8859-1. A configuração se aplica ao arquivo. O texto colado já chega como Unicode. |
| Cabeçalho | Quando desmarcado, a primeira linha entra nos dados e os nomes são `Column1`, `Column2` e assim por diante. |
| Cultura | Aplica-se à interpretação de decimais e datas. Use `pt-BR` para `12,50` e `en-US` para `12.50`. Evite separadores de milhares. |
| Campos vazios | Sem aspas, o campo vazio vale nulo. Entre aspas, preserva o texto vazio. Uma linha física totalmente vazia fora de um campo entre aspas é ignorada. |

## Registro pelo host

O código a seguir usa dados fictícios. Em produção, substitua a autorização irrestrita por uma verificação do usuário, empresa e operação. A função de abertura deve gerar um fluxo novo por leitura e respeitar o cancelamento. Mantenha o caminho físico e as credenciais no servidor.

```csharp
using System.Text;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Csv;

var products = CsvResource.Create(
    "demo.products",
    "Products",
    _ => true,
    token =>
    {
        token.ThrowIfCancellationRequested();
        var csv = "Code;Product;Price\n001;Coffee;19,95\n002;Tea;12,50";
        return ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(csv)));
    },
    new DelimitedTextOptions(Delimiter: ';'),
    culture: "pt-BR");

var catalog = new SourceCatalog([products]) { DelimitedReader = new CsvResource() };

var report = ReportBuilder.Create("Products")
    .UseSourceCatalog(catalog)
    .DataSource("Items", products.Bind(),
        new DataField("Code", typeof(string)),
        new DataField("Product", typeof(string)),
        new DataField("Price", typeof(decimal)))
    .DetailDataSet("Items")
    .Detail(d => d.Height(10).Text(t => t.Expression("Fields.Product")).At(0, 0).Size(90, 10))
    .Build();

var pages = await report.PaginateAsync();
```

No Blazor, crie o catálogo por escopo e registre-o com `AddScoped` ou `UseSourceCatalog` como no [tutorial de fontes](fontes-catalogo.md). `DelimitedReader` habilita amostras locais. Os recursos CSV já cadastrados conseguem ler dados mesmo quando essa opção fica desativada.

## Diagnóstico e limites

O leitor processa blocos de 4 KiB, decodifica sequências divididas entre blocos e libera o fluxo da aplicação ao terminar, cancelar ou interromper a enumeração. A prévia usa os limites do catálogo. O leitor admite até 512 colunas e 1.048.576 caracteres por registro. A paginação, a classificação e os agrupamentos do relatório podem precisar manter registros em memória.

Cabeçalhos ausentes ou duplicados, aspas malformadas e quantidade inconsistente de colunas interrompem a importação. Para registros com quebras internas, a linha indicada é a primeira linha física do registro. Revise o delimitador, o qualificador, a codificação e o cabeçalho antes de atualizar o esquema. Uma amostra válida não garante a validade das linhas posteriores.
