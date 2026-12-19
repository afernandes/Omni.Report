# Serviços HTTP no Designer e no Code First

O módulo `Reporting.DataSources.WebService` oferece recursos GET cadastrados pela aplicação. Cada recurso define uma rota, um formato de resposta e os argumentos públicos permitidos. O mesmo catálogo atende o Designer e o Code First.

## Experimente no Designer

Execute o projeto a partir da raiz do repositório.

```powershell
dotnet run --project samples/Reporting.Samples.BlazorServer --launch-profile http
```

Abra `/designer` no endereço exibido. Em desenvolvimento, o [servidor de exemplo](../samples/Reporting.Samples.BlazorServer/SampleApi.cs) oferece três serviços locais quando escuta em um endereço de loopback.

| Recurso | Como testar |
| --- | --- |
| **Products API** | Abra **Arquivo → Novo → Tabular**. Adicione a fonte, clique em **Enviar requisição GET** e confira Coffee e Tea. Aplique, escolha os campos e execute a prévia. |
| **NF-e API** | Em **Dados → Adicionar fonte de dados**, escolha a API e envie a requisição. Selecione `det` para obter os três itens do [XML fictício](importacao-xml.md). |
| **Sales API** | Crie parâmetros de texto `Branch` e `Region` e um de data `StartDate`. Mapeie `Store` para `Branch`, `From` para `StartDate` e `X-Report-Region` para `Region`. Experimente `São Paulo`, `2026-05-01` e `South` nos campos de teste. |

Selecionar ou reabrir uma fonte não envia requisição. Para trabalhar sem consultar o servidor, marque **Usar uma amostra local em vez de consultar o recurso** e cole, por exemplo, `{"items":[{"code":"001","product":"Coffee","price":19.95}]}`. O host precisa permitir amostras manuais e habilitar `XmlReader` para XML local.

**Valor de teste** vale apenas durante a descoberta no editor. Deixá-lo vazio usa o valor padrão do parâmetro mapeado. Um valor de teste permite conferir uma resposta antes de concluir os vínculos. Para aplicar, mapeie todos os argumentos para parâmetros de valor único. Atualizar o esquema ou trocar a coleção no modo conectado pode repetir o GET. A prévia do relatório e a execução consultam o recurso com os parâmetros do relatório.

## Code First com a API local

Mantenha o projeto de exemplo em execução no perfil HTTP. O exemplo abaixo usa a porta 5217 definida no perfil. Use a porta exibida pelo servidor caso tenha alterado a configuração.

```csharp
using System.Net;
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.WebService;

using var endpoint = new HttpReportEndpoint(
    new Uri("http://localhost:5217"), IPAddress.Loopback,
    allowLoopbackHttp: true, maxBytes: 2 * 1024 * 1024,
    timeout: TimeSpan.FromSeconds(10));

var sales = HttpResource.Create("api.sales", "Sales API", _ => true,
    endpoint, "sample-data/sales/{Store}", WebServiceResponseFormat.Json, "items",
    new("Store", typeof(string), HttpArgumentLocation.Route),
    new("From", typeof(DateTime), HttpArgumentLocation.Query),
    new("X-Report-Region", typeof(string), HttpArgumentLocation.Header));

var catalog = new SourceCatalog([sales]);
var binding = sales.Bind() with
{
    Arguments = new(new Dictionary<string, string>
    {
        ["Store"] = "Branch",
        ["From"] = "StartDate",
        ["X-Report-Region"] = "Region"
    })
};

var report = ReportBuilder.Create("Sales")
    .UseSourceCatalog(catalog)
    .Parameters(p => p.Add<string>("Branch")
        .Add<DateTime>("StartDate")
        .Add<string>("Region"))
    .DataSource("Sales", binding, new DataField("store", typeof(string)),
        new DataField("from", typeof(DateTime)), new DataField("region", typeof(string)))
    .DetailDataSet("Sales")
    .Detail(d => d.Height(10).Text(t => t.Expression("Fields.store")).At(0, 0).Size(90, 10))
    .Build();

var values = new Dictionary<string, object?>
{
    ["Branch"] = "São Paulo",
    ["StartDate"] = new DateTime(2026, 5, 1),
    ["Region"] = "South"
};
var pages = await report.PaginateAsync(values);
```

O [cadastro dos exemplos](../samples/Reporting.Samples.BlazorServer/SampleSources.cs) também mostra o uso de `WebServiceResponseFormat.Xml` com `XmlSourcePath.Create`. Para testar o esquema por código, use `catalog.DiscoverAsync(binding, values, testArguments: new Dictionary<string, string> { ["Store"] = "London" })`. As chaves de teste são os nomes públicos do serviço.

## Integração no servidor

- Registre o [catálogo](fontes-catalogo.md) por escopo. Substitua `_ => true` pela autorização do usuário e da empresa para cada operação. O servidor de destino também deve verificar o acesso aos dados solicitados. Um identificador de loja recebido como argumento não comprova permissão.
- Use uma origem HTTPS sem caminho, credenciais, consulta ou fragmento. O host fornece o endereço IP autorizado para a conexão, preservando o nome da origem para TLS. Atualize o cadastro se o IP do serviço mudar. HTTP sem TLS exige a opção explícita de desenvolvimento e ambos os endereços locais.
- Reutilize `HttpReportEndpoint` e descarte-o ao fim de sua vida útil. Se a autenticação depender do usuário, use um escopo apropriado. O argumento `authentication` recebe uma função `Func<CancellationToken, ValueTask<AuthenticationHeaderValue?>>` para obter a autorização no momento do GET. Não coloque tokens em parâmetros, cabeçalhos públicos ou valores de teste.
- A rota aceita segmentos fixos e marcadores completos como `stores/{Store}/orders`. Valores de rota e consulta recebem codificação de URI. Cabeçalhos públicos devem ser declarados pelo host e usar `Accept-Language` ou o prefixo `X-Report-`. Use valores ASCII sem caracteres de controle.
- A resposta deve usar status 200 e tipo de conteúdo correspondente ao formato cadastrado. Redirecionamentos, cookies automáticos e proxy do sistema ficam desativados. O limite padrão é 16 MiB após descompressão e 30 segundos para a requisição. Na descoberta valem também os limites menores do catálogo. A resposta é carregada em memória dentro desse orçamento. Cada GET lê uma resposta, sem seguir links de paginação.
- O vínculo persiste o provedor, o identificador do recurso, o seletor, os campos e os nomes dos parâmetros. O endereço, os registros de amostra, as credenciais do serviço e os valores de teste ficam fora do vínculo. Os parâmetros normais do relatório continuam sujeitos às regras de persistência de seus valores padrão.
