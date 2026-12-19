# Fontes da aplicação, JSON, CSV, XML e HTTP

Consulte também [Importar CSV no Designer e no Code First](importacao-csv.md), [Importar XML com o exemplo de NF-e](importacao-xml.md) e [Consultar serviços HTTP](servicos-http.md).

O [exemplo de provedor externo](validacao-fontes.md) permite registrar um recurso do domínio da aplicação e separar a leitura de esquema da consulta aos dados.

O mesmo editor atende **Dados → Adicionar fonte de dados** e a etapa **Dados e campos** de **Arquivo → Novo**. No primeiro fluxo, aplicar gera uma operação de histórico. No segundo, a fonte pertence ao rascunho até a criação do relatório.

| Quero | Opção | O que acontece após reabrir |
| --- | --- | --- |
| Usar os serviços do meu sistema | Fonte da aplicação | A aplicação fornece os dados atuais pelo identificador registrado. |
| Consultar uma API | HTTP · JSON ou HTTP · XML | A aplicação autoriza uma nova consulta com os parâmetros de execução. |
| Ler um arquivo mantido no servidor | Recurso JSON cadastrado | O servidor abre um novo fluxo autorizado a cada leitura. |
| Desenhar sem consultar dados reais | Usar amostra local em um recurso JSON | O relatório mantém a referência e o esquema. Na execução lê o recurso autorizado. |
| Obter só a lista de campos | Arquivo ou texto de exemplo | O host precisa fornecer uma fonte com o nome e os campos confirmados. |
| Definir campos manualmente ou usar os conectores SQL instalados | Avançados | Segue o fluxo de configuração do provedor escolhido. |

## Primeiro relatório

1. Execute `dotnet run --project samples/Reporting.Samples.BlazorServer` e abra `/designer`. Os dados de [SampleSources.cs](../samples/Reporting.Samples.BlazorServer/SampleSources.cs) são fictícios.
2. Escolha **Arquivo → Novo → Tabular → Adicionar fonte de dados**. Informe `Orders` e escolha o recurso JSON **Orders**.
3. Clique em **Ler campos**. Em **Coleção**, escolha `items`. A opção `stores` mostra outra lista do mesmo documento. A troca de coleção refaz a seleção.
4. Confira `Code` como texto, `Amount` como decimal, `Customer.City` com o nome `Customer_City` e `Discount` presente só no terceiro registro. A caixa de seleção controla a inclusão. O título serve para apresentação. Use o nome técnico em `{Fields.Customer_City}`.
5. Aplique e avance para a prévia. Se o relatório pedir parâmetros, informe os valores de teste. Confira `001`, `002` e `003`. Crie o relatório e salve em `.omnireport` ou `.omnireport.json`.
6. Reabra o arquivo com o catálogo registrado. A prévia e o PDF devem mostrar os dados obtidos nessa execução. Para comparar com uma fonte da aplicação, repita com **Sales**, clique em **Ler campos** e depois em **Carregar amostra**.

## Registrar uma fonte da aplicação

O exemplo abaixo usa apenas dados públicos fictícios. Em produção, a função de autorização deve consultar a identidade e a empresa do escopo atual. O serviço que abre a fonte também deve restringir linhas e colunas antes de entregá-las ao motor. Omitir uma coluna na projeção é uma escolha de layout.

```csharp
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;

var sales = CatalogSource.Application(
    "demo.sales",
    "Sales",
    _ => true,
    [new("Product", typeof(string)), new("Amount", typeof(decimal))],
    (_, token) =>
    {
        token.ThrowIfCancellationRequested();
        var rows = new[] { new Sale("Tea", 15.50m), new Sale("Coffee", 24m) };
        return ValueTask.FromResult<IReportDataSource>(new EnumerableDataSource<Sale>("Sales", rows));
    });

builder.Services.AddScoped(_ => new SourceCatalog([sales]));

public sealed record Sale(string Product, decimal Amount);
```

Em um projeto que já usa `Reporting.Hosting.AspNetCore`, também é possível registrar `builder.Services.AddReporting(reporting => reporting.UseSourceCatalog(_ => new SourceCatalog([sales])))` no lugar do registro direto. Essa opção associa o catálogo ao `DataSourceRegistry` do escopo e preserva as fontes diretas de inicialização. Não retenha o registro de um usuário em um singleton.

O contrato `CatalogSource` aceita um identificador de provedor próprio, um identificador de recurso, título, autorização, abertura e inspeção opcional. A combinação provedor/recurso deve ser única. Use `Arguments` para declarar entradas tipadas e mapeie cada entrada ao nome de um parâmetro do relatório. A função de abertura recebe `SourceRequest.Arguments`, a coleção, a operação e os limites. O provedor deve respeitar o cancelamento e aplicar os limites antes de alocar dados. `Inspect` devolve o esquema sem linhas. Se não houver inspeção independente, a descoberta exige também permissão de amostra.

## Recurso JSON e Code First

O exemplo utiliza o módulo `Reporting.DataSources.Json`. A função de abertura pode obter um fluxo de um armazenamento autorizado pelo servidor. A demonstração usa memória para que seja reproduzível sem arquivo externo.

```csharp
using System.Text;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Json;
using Reporting.Serialization;

var orders = JsonResource.Create("demo.orders", "Orders", _ => true, token =>
{
    token.ThrowIfCancellationRequested();
    var json = """{"items":[{"Code":"001","Customer":{"City":"London"}}]}""";
    return ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(json)));
});
var catalog = new SourceCatalog([orders]);
var binding = orders.Bind("items") with
{
    Paths = new(new Dictionary<string, string> { ["City"] = "Customer.City" })
};

var report = ReportBuilder.Create("Orders")
    .UseSourceCatalog(catalog)
    .DataSource("Orders", binding,
        new DataField("Code", typeof(string)),
        new DataField("City", typeof(string)))
    .DetailDataSet("Orders")
    .Detail(d => d.Height(10).Text(t => t.Expression("Fields.City")).At(0, 0).Size(90, 10))
    .Build();

var serializer = new OmniPackageSerializer();
var bytes = serializer.SaveToBytes(report.Definition);
var reopened = new Report(serializer.LoadFromBytes(bytes), new DataSourceRegistry { Catalog = catalog });
var pages = await reopened.PaginateAsync();
```

Para abrir esse relatório no Designer, disponibilize o mesmo catálogo no escopo do host. O identificador lógico deve permanecer estável. A autorização é verificada novamente na leitura. Se o recurso estiver ausente ou o acesso tiver sido revogado, uma fonte com o mesmo nome não substitui o vínculo. Restaurar o catálogo correto permite voltar a usar a definição salva.

## Atualizar o esquema e controlar custos

- Na guia **Dados**, edite a fonte e use **Atualizar esquema**. Confira as alterações e as possíveis referências em expressões. Se uma chave de relação for removida, restaure-a ou remapeie o novo campo para o nome técnico anterior. O editor não reescreve scripts. A busca por referências é indicativa e pode localizar campos homônimos em regiões distintas.
- O seletor oferece caminhos de coleções, incluindo listas filhas como `orders.lines`. As listas são independentes. Para mestre e detalhe, cadastre duas fontes e relacione chaves presentes nos próprios registros. Não há cópia automática da chave do pai. As linhas devem ser objetos JSON. Chaves com pontos ou ambiguidades de capitalização exigem normalização.
- Ajuste a cultura para converter números e datas que vêm como texto no recurso. Valores numéricos JSON usam a sintaxe do formato. Códigos com zeros à esquerda precisam vir entre aspas. Use `decimal` para valores monetários.
- `SampleRows`, `SampleBytes` e `Timeout` começam com 50 registros, 5 MiB e 15 segundos. Para fontes vinculadas, a prévia amostrada usa o menor limite entre catálogo e assistente. Com os padrões de 50 e 100, respectivamente, a prévia lê até 50 registros por fonte vinculada. Para o recurso JSON, a leitura completa usa o teto configurado em `JsonResource.Create` (64 MiB por padrão). O leitor materializa o documento dentro do limite. O tamanho em bytes não representa o máximo de memória do processo.
- Um arquivo selecionado no navegador serve de amostra temporária. O catálogo identifica recursos permanentes. Nunca grave caminhos privados, credenciais ou dados de clientes nos identificadores, títulos ou nomes de campo. `AllowManualSources = false` restringe as opções na seleção de novas fontes. As permissões de segurança devem ser verificadas no servidor mesmo quando uma ação está oculta.
