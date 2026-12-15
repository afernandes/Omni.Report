# R10D · Imprimir e exportar documentos prontos

Um PDV pode desenhar pelo Canvas, chamar `ToRenderedReport()` e enviar o resultado diretamente ao destino. Para emitir uma segunda via em outra execução, use [RenderedReportFile](plano-documento-canvas.md). O arquivo intermediário é opcional.

## Dependências

Instale apenas os pacotes dos destinos que a aplicação oferece. Os nomes na tabela recebem o prefixo `AndersonN.Omni.Report.`. Todos os adaptadores abaixo recebem o documento físico sem instalar Core, Layout, expressões ou fontes de dados.

| Destino | Pacote | Observação |
|---|---|---|
| PDF | `Output.Pdf` | Skia e HarfBuzz |
| Fila do Windows | `Printing.WindowsSpooler` | GDI, projeto `net10.0-windows` |
| Térmica ESC/POS | `Printing.EscPos` | Skia e transporte escolhido pela aplicação |
| Android | `Printing.Android` | Usa o PDF no Android Print Framework. Requer o pacote compilado com o workload Android |
| CSV, JSON, XML ou Markdown | `Output.Csv`, `Output.Json`, `Output.Xml` ou `Output.Markdown` | Cada pacote referencia apenas Output diretamente |
| Planilha, texto formatado, imagem e Web | `Output.Excel`, `Output.Docx`, `Output.Image`, `Output.Html` ou `Output.Svg` | Cada destino mantém suas bibliotecas específicas |

Para implementar um destino próprio, escolha `Output` ou `Printing`. Os dois dependem somente de `Document`, que traz Canvas e Drawing. O pacote `Output.All` continua agregando vários exportadores.

## PDF

Com `Output.Pdf`, a aplicação pode gerar uma segunda via sem consultar o banco de dados ou executar o código de desenho.

```csharp
using Reporting.Layout;
using Reporting.Output;
using Reporting.Output.Pdf;

var receipt = RenderedReportFile.Load("receipt.repdoc");
new SkiaPdfExporter().ExportToFile(receipt, "receipt-copy.pdf");
```

## Impressão no Windows

Com `Printing.WindowsSpooler`, escolha uma fila instalada. O exemplo usa a impressora virtual do Windows e fornece um caminho absoluto para evitar o diálogo de destino. Para uma impressora física, informe o nome da fila e omita `OutputFile`.

```csharp
using System.IO;
using Reporting.Layout;
using Reporting.Printing;
using Reporting.Printing.WindowsSpooler;

var receipt = RenderedReportFile.Load("receipt.repdoc");
var options = new PrintOptions("Microsoft Print to PDF")
{
    OutputFile = Path.GetFullPath("receipt-print.pdf")
};
var result = await new WindowsSpoolerPrinter().PrintAsync(receipt, options);
if (!result.Succeeded)
{
    throw new IOException(result.ErrorMessage, result.Exception);
}
```

## ESC/POS sem enviar a uma impressora

Com `Printing.EscPos`, o exemplo grava os bytes em memória. Escolha a largura em pontos de acordo com o equipamento.

```csharp
using System.IO;
using Reporting.Layout;
using Reporting.Printing;
using Reporting.Printing.EscPos;

var receipt = RenderedReportFile.Load("receipt.repdoc");
using var buffer = new MemoryStream();
await using var transport = new StreamEscPosTransport(buffer, leaveOpen: true);
var device = new EscPosPrinterOptions { ForcedDotWidth = 576 };
var result = await new EscPosPrinter(transport, device).PrintAsync(receipt, new PrintOptions("esc-pos"));
if (!result.Succeeded)
{
    throw new IOException(result.ErrorMessage, result.Exception);
}
File.WriteAllBytes("receipt.bin", buffer.ToArray());
```

## Migração

- Atualize os pacotes em conjunto e recompile. O namespace `Reporting.Layout` dos tipos compartilhados permanece disponível em `Reporting.Document`. Se a aplicação também constrói definições ou usa `ReportPaginator`, referencie os projetos correspondentes explicitamente.
- `ExportAsync` para documentos preparados e `PrintPreparedAsync` recebem `IPreparedPageSource`. As chamadas existentes que passam `PreparedReport` continuam válidas ao recompilar. O cache temporário permanece em Layout. A consulta de `PageCount` pela interface rejeita uma origem descartada.
- Para armazenamento próprio, implemente [IPreparedPageSource](../src/Reporting.Document/Pages/IPreparedPageSource.cs). O método `OpenPages` recebe índices a partir de zero e devolve um [IRenderedPageReader](../src/Reporting.Document/Pages/IRenderedPageReader.cs). Preserve a ordem pedida e mantenha os recursos disponíveis até o descarte do leitor. O intervalo `PageRange` de exportação começa em 1. Adaptadores incrementais leem a seleção por demanda. Os demais recebem a seleção materializada com seus diagnósticos.
- A grade tabular e a validação de links foram movidas para Document. Os namespaces `Reporting.Layout.Tabular` e `Reporting.Elements` foram preservados. Para usar `ReportLinkPolicy` diretamente, instale Document.
- A versão 0.1.1 do pacote Android incluía uma implementação portátil sem suporte a impressão. A comparação de compatibilidade registra uma exceção PKV006 específica para a retirada de `net10.0`. O CI verifica o pacote real separadamente e rejeita a DLL portátil.

## Verificação

A [R10F](refatoracao-r10f.md) testa os pacotes gerados em consumidores isolados e verifica a distribuição antes da publicação.

O [verificador arquitetural](../tools/quality/architecture.py) confere as referências transitivas e os manifestos NuGet. Para reproduzir a validação após gerar os pacotes, execute `python -B tools/quality/architecture.py --packages artifacts/packages --android-packages artifacts/android-packages`. A segunda pasta deve conter o pacote criado com `-p:OMNIREPORT_BUILD_ANDROID=true`.
