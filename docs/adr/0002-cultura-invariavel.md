# ADR 0002 · Cultura invariável no relatório

**Estado** — aceito no lote C2.

## Contexto

O nome de uma cultura invariável no .NET é uma string vazia. O Code First encaminhava esse nome para `Language(string)`, que exige um nome preenchido. Além disso, o paginador interpretava o nome vazio como ausência de cultura. O teste do editor de expressões fazia sua própria conversão.

## Decisão

Usar a presença da chave de metadados `Language` para diferenciar o padrão do motor da escolha explícita. Centralizar a leitura em `ReportDefinition.ResolveCulture()`, usada na paginação, nos filtros de conjuntos de dados e no teste do Designer.

| Autoria | Representação nativa | Resultado |
|---|---|---|
| Omitir a configuração | Chave ausente | O contexto mantém seu padrão, atualmente pt-BR |
| `Culture(CultureInfo.InvariantCulture)` | Chave presente com valor vazio | Cultura invariável |
| `Language("en-US")` ou `Culture(CultureInfo.GetCultureInfo("en-US"))` | Chave presente com nome | Cultura indicada |

`Language("")` continua inválido. Nomes indisponíveis lidos de um documento preservam o comportamento de recorrer ao padrão do motor. A cultura do relatório controla a formatação dos dados independentemente da tradução da interface.

```csharp
using System.Globalization;
using Reporting.CodeFirst;

var report = ReportBuilder.Create("Orders")
    .Culture(CultureInfo.InvariantCulture)
    .DataSource("Orders", new[] { new { Price = 1234.56m } })
    .DetailDataSet("Orders")
    .Detail(band => band.Height(10).Text("{Fields.Price:N2}").Bounds(0, 0, 50, 6))
    .Build();
```

O valor exibido é `1,234.56`. REPX e REPJSON preservam a chave vazia ao reabrir no Designer. Em arquivos antigos que já continham explicitamente essa chave vazia, a paginação passa a usar a cultura invariável. Para solicitar o padrão, remova a chave.

## Interoperabilidade

A escrita RDL omite a linguagem invariável e registra um aviso de perda. A exportação estrita rejeita essa conversão antes de gravar. Substituir por en-US mudaria regras de datas e números. Para preservar a intenção, use os formatos nativos.

Os [testes de cultura](../../tests/Blazor/Reporting.Designer.Blazor.Tests/ReportCultureTests.cs) cobrem as três opções, números, datas, edição, formatos nativos e o diagnóstico RDL.
