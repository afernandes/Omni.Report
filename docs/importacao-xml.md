# Importar XML no Designer e no Code First

A referência é o [XML fictício de NF-e](../samples/Reporting.Samples.BlazorServer/Data/NFe.xml) do [catálogo de exemplo](../samples/Reporting.Samples.BlazorServer/SampleSources.cs). O arquivo simplificado serve para demonstrar a leitura dos itens. A importação não valida assinatura, esquema fiscal ou autorização da nota.

## Criar uma listagem no Designer

1. Execute `dotnet run --project samples/Reporting.Samples.BlazorServer` e abra `/designer`. Em **Arquivo → Novo → Tabular**, adicione uma fonte chamada `Items`.
2. Escolha **NF-e → Ler campos**. Cada ocorrência de `nfeProc › NFe › infNFe › det` gera um registro. Para consultar o emitente, mude **Elemento de registro** para `emit`. Volte a `det` para listar produtos.
3. Confira os dados na grade. Mantenha a cultura invariante para interpretar o ponto decimal do XML. A prévia em pt-BR exibe `19,95` para o valor `19.95`. O campo `prod/cProd` deve permanecer texto para preservar `001`.
4. Renomeie os campos conforme a tabela ou mantenha os nomes sugeridos. Clique em **Aplicar**, escolha as colunas, avance para **Prévia** e execute. A listagem deve conter Coffee, Tea e Cocoa. Só o segundo item tem desconto.
5. Crie e salve o relatório. Ao reabrir e executar, o host precisa oferecer o recurso `demo.nfe`. O relatório guarda a referência, o seletor e o esquema. Os registros continuam no recurso do host.

| Caminho relativo a `det` | Nome sugerido | Valor no primeiro item |
| --- | --- | --- |
| `@nItem` | `nItem` | 1 |
| `prod/cProd` | `prod_cProd` | 001 |
| `prod/xProd` | `prod_xProd` | Coffee |
| `prod/qCom` | `prod_qCom` | 2 |
| `prod/vUnCom` | `prod_vUnCom` | 19,95 |
| `prod/vProd` | `prod_vProd` | 39,90 |
| `prod/vDesc` | `prod_vDesc` | nulo |

### Arquivo local e texto colado

Em **Dados → Adicionar fonte de dados → XML**, selecione um arquivo ou cole o XML e clique em **Ler campos**. Essa opção cria somente o esquema. Forneça ao relatório uma fonte com o mesmo nome e os campos escolhidos na execução. Para manter um vínculo permanente, escolha o recurso cadastrado e marque **Usar uma amostra local em vez de consultar o recurso**. Use uma amostra com o mesmo caminho e namespaces da origem real.

Se o seletor salvo não encontrar registros, escolha outro elemento explicitamente. Para uma NF-e sem o envelope `nfeProc`, o caminho começa em `NFe`. Uma amostra sem campos opcionais pode ocultar esses campos da descoberta.

## Code First

Referencie `Reporting.DataSources.Xml` e `Reporting.CodeFirst`. Execute o exemplo a partir da raiz do repositório. A autorização irrestrita vale somente para estes dados fictícios. Na aplicação, verifique as permissões por usuário, empresa e operação e mantenha o caminho físico no servidor.

```csharp
using Reporting.CodeFirst;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Xml;

const string ns = "http://www.portalfiscal.inf.br/nfe";
var invoice = XmlResource.Create("demo.nfe", "NF-e", _ => true,
    token =>
    {
        token.ThrowIfCancellationRequested();
        return ValueTask.FromResult<Stream>(
            File.OpenRead("samples/Reporting.Samples.BlazorServer/Data/NFe.xml"));
    },
    XmlSourcePath.Create("nfeProc/NFe/infNFe/det", ns));

var catalog = new SourceCatalog([invoice]) { XmlReader = new XmlResource() };
var binding = invoice.Bind() with
{
    Paths = new(new Dictionary<string, string>
    {
        ["Item"] = "@nItem",
        ["Product"] = XmlSourcePath.Create("prod/xProd", ns),
        ["Amount"] = XmlSourcePath.Create("prod/vProd", ns)
    })
};

var report = ReportBuilder.Create("Invoice")
    .UseSourceCatalog(catalog)
    .DataSource("Items", binding, new DataField("Item", typeof(long)),
        new DataField("Product", typeof(string)), new DataField("Amount", typeof(decimal)))
    .DetailDataSet("Items")
    .Detail(d =>
    {
        d.Height(10);
        d.Text(t => t.Expression("Fields.Item")).At(0, 0).Size(20, 10);
        d.Text(t => t.Expression("Fields.Product")).At(25, 0).Size(90, 10);
        d.Text(t => t.Expression("Fields.Amount")).At(120, 0).Size(40, 10);
    })
    .Build();

var pages = await report.PaginateAsync();
```

Registre o catálogo por escopo conforme o [guia do host](fontes-catalogo.md). `XmlReader` habilita amostras locais quando o host permite fontes manuais. Para usar somente recursos cadastrados, omita essa propriedade. A função de abertura deve fornecer um fluxo novo a cada leitura. O provedor o descarta inclusive ao interromper a enumeração.

## Seleção e limites

- O seletor indica um caminho exato desde a raiz, sem barra inicial. O catálogo não executa XPath fornecido pelo relatório. A API independente `XmlDataSource` continua disponível para consultas XPath definidas em código.
- O vínculo identifica elementos pela URI do namespace e pelo nome local. Trocar apenas o prefixo do arquivo preserva a seleção. **Namespaces XML** mostra as URIs. Quando há mais de uma, os prefixos `ns1`, `ns2` distinguem os campos na tela. Para combinar URIs, monte cada segmento com `XmlSourcePath.Name` e una os segmentos com `/`. Atributos sem prefixo não herdam o namespace padrão.
- `@` identifica atributos e `#text` representa o texto de um elemento escalar selecionado. Filhos repetidos recebem sufixos como `[2]`. Para gerar uma linha por filho, selecione o próprio filho. Valores vazios ou ausentes chegam como nulos. O leitor extrai folhas e atributos, sem reconstruir conteúdo misto.
- A descoberta examina o documento completo dentro de `SampleBytes` (5 MiB por padrão) e infere tipos de até `SampleRows` registros (50 por padrão). Se exceder o limite, use uma amostra menor e representativa. A execução completa lê os registros sequencialmente com limite configurável de 67.108.864 caracteres por documento. O leitor limita a profundidade a 64 níveis, a descoberta a 1.024 caminhos e a projeção a 512 campos. DTDs são proibidas e a resolução externa está desativada.
