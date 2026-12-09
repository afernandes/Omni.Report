# Migração do Hosting e dos exportadores

A próxima versão altera o registro padrão de `AddReporting()`. O paginador, a renderização Skia, os serializadores e o registro de fontes continuam disponíveis. Aplicações que descobrem exportadores por `IReportExporter` passam a escolher os formatos que oferecem.

## Escolher os pacotes

Além de `AndersonN.Omni.Report.Hosting.AspNetCore`, referencie os pacotes dos formatos desejados na mesma versão do Hosting.

| Saída | Pacote NuGet | Registro fluente | Opções disponíveis na DI |
|---|---|---|---|
| PDF | `AndersonN.Omni.Report.Output.Pdf` | `UsePdfOutput()` | `PdfExportOptions` |
| Excel (.xlsx) | `AndersonN.Omni.Report.Output.Excel` | `UseExcelOutput()` | `ExcelExportOptions` |
| Word (.docx) | `AndersonN.Omni.Report.Output.Docx` | `UseDocxOutput()` | `DocxExportOptions` |

Para recuperar o registro implícito de PDF e Excel da versão anterior, adicione os dois pacotes e configure o host. As extensões estão no namespace `Reporting.Hosting`. Cada uma aceita as opções do formato e devolve o mesmo builder.

```csharp
using Reporting.Hosting;
using Reporting.Output.Pdf;

builder.Services.AddReporting(reporting => reporting
    .UsePdfOutput(new PdfExportOptions { Author = "Acme" })
    .UseExcelOutput());
```

Para acrescentar Word, encadeie `.UseDocxOutput()`. Aplicações que já chamavam esses métodos podem manter o código-fonte com as referências apropriadas. **Recompile também as bibliotecas que chamam os métodos**. As implementações anteriores eram métodos de instância em `ReportingBuilder`; agora pertencem aos pacotes de saída. A validação binária usa a versão publicada 0.1.1 como linha de base.

## Registrar uma instância

O host pode registrar qualquer implementação de `IReportExporter`. O registro genérico expõe a instância pelo tipo concreto e pela interface. Para resolver também opções tipadas pela DI, use o atalho do formato ou registre suas opções explicitamente.

```csharp
using Reporting.Hosting;
using Reporting.Output.Pdf;

var options = new PdfExportOptions { Title = "Sales" };
builder.Services.AddReporting(reporting =>
    reporting.UseOutput(new SkiaPdfExporter(options)));
```

## Oferecer o catálogo completo

Com `AndersonN.Omni.Report.Output.All`, a aplicação pode restaurar e registrar os nove formatos. O catálogo preserva escolhas explícitas feitas pelo builder em qualquer ordem. Ao selecionar o mesmo formato várias vezes pelo builder, vale a última seleção. A comparação do identificador de formato ignora maiúsculas e minúsculas.

```csharp
using Reporting.Hosting;
using Reporting.Output;

builder.Services.AddReporting();
builder.Services.AddOmniReportExporters();
```

O Designer descobre os exportadores registrados. O Viewer habilita a exportação XLSX quando encontra esse formato. A visualização e a impressão dos próprios componentes continuam seguindo a configuração deles. O grafo de dependências de uma aplicação pode incluir formatos que ela referencia por outros componentes, além do Hosting.
