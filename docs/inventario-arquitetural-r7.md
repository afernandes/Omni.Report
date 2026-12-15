# R7F · Inventário arquitetural e verificação integrada

[Roadmap](../ROADMAP.md) · [Decisões e exemplos da R7](refatoracao-r7.md) · [Referência da R6](https://github.com/afernandes/Omni.Report/commit/3219de8cd8eda4d8fa60cbaaba7a98147cad18ca)

## Fronteiras

O inventário considera os caminhos de projeto em [OmniReport.slnx](../OmniReport.slnx) e as referências explícitas `ProjectReference` em cada arquivo de projeto. Os números incluem referências condicionais declaradas. A análise percorreu todas as referências alcançáveis por projeto, sem contar destinos repetidos. Não inclui pacotes NuGet nem dependências carregadas por reflexão.

| Medida | R6 | R7 |
| --- | ---: | ---: |
| Projetos na solução | 83 | 83 |
| Projetos em src | 44 | 44 |
| Projetos de teste | 26 | 26 |
| Referências diretas | 291 | 291 |
| Referências entre projetos em src | 138 | 137 |
| Arquivos diretamente em Core/Elements | 42 | 2 |
| Arquivos diretamente em Layout/Internal | 37 | 0 |
| Linhas físicas de BandRenderer.cs | 1.013 | 733 |
| Linhas físicas de DesignerDataConnect.cs | 512 | 302 |

A R7 distribui 43 arquivos de elementos em doze famílias e dois contratos na raiz, e 41 arquivos internos do Layout em dezesseis pastas. O Designer removeu a referência direta a PDF. A suíte de integração dos bancos passou a referenciar o módulo DataConnect para exercitar cada driver. Não há ciclos, referências a projetos ausentes nem caminhos de produção para testes.

| Projeto | Diretas | Alcançáveis |
| --- | ---: | ---: |
| Reporting.Core | 0 | 0 |
| Reporting.Layout | 5 | 5 |
| Reporting.Rendering | 1 | 1 |
| Reporting.Viewer.Blazor | 9 | 12 |
| Reporting.Designer.Blazor | 7 | 14 |
| Reporting.Designer.Blazor.DataConnect | 8 | 20 |
| Reporting.Hosting.AspNetCore | 9 | 10 |
| Reporting.Output.All | 10 | 18 |

O Viewer mantém SVG e PDF por padrão. O Designer chega aos dois pelo Viewer. A substituição via DI muda a execução, sem remover esses pacotes do conjunto restaurado. O Designer base não alcança os drivers de banco, Excel ou DOCX. O Hosting não alcança exportadores concretos. O pacote opcional Output.All continua reunindo os dez formatos. Core permanece sem referências a projetos. Layout depende de Barcode, Core, DataSources, Expressions e Rendering.

## Evidências

A compilação Release da solução e a do alvo Android real terminaram sem avisos e sem erros. O exemplo MAUI fixa `Microsoft.Extensions.Validation` em 10.0.16, versão corrigida do [aviso GHSA-rqwp-67g9-2w53](https://github.com/advisories/GHSA-rqwp-67g9-2w53). O caminho anterior vinha de WebView.Maui, WebView, Components.Web e Forms.

A execução integral no Windows produziu 26 resultados TRX concluídos, com 2.964 testes aprovados, nenhuma falha e nenhum teste ignorado. A contagem inclui os testes de integração em Docker e o servidor LuaLS 3.19.4.

| Projeto de teste | Aprovados |
| --- | ---: |
| Reporting.Barcode.Tests | 19 |
| Reporting.CodeFirst.Tests | 221 |
| Reporting.Core.Tests | 106 |
| Reporting.DataSources.AdoNet.Tests | 9 |
| Reporting.DataSources.Integration.Tests | 36 |
| Reporting.DataSources.Providers.Tests | 37 |
| Reporting.DataSources.Sqlite.Tests | 5 |
| Reporting.DataSources.Tests | 21 |
| Reporting.Designer.Blazor.DataConnect.Tests | 29 |
| Reporting.Designer.Blazor.Tests | 754 |
| Reporting.Expressions.Lua.Tests | 11 |
| Reporting.Expressions.Roslyn.Tests | 9 |
| Reporting.Expressions.Tests | 259 |
| Reporting.Golden.Tests | 22 |
| Reporting.Hosting.AspNetCore.Tests | 18 |
| Reporting.Layout.Tests | 240 |
| Reporting.Output.Docx.Tests | 17 |
| Reporting.Output.Excel.Tests | 24 |
| Reporting.Output.Pdf.Tests | 36 |
| Reporting.Output.Tests | 130 |
| Reporting.Printing.EscPos.Tests | 47 |
| Reporting.Printing.WindowsSpooler.Tests | 25 |
| Reporting.Rendering.Gdi.Tests | 41 |
| Reporting.Rendering.Tests | 105 |
| Reporting.Serialization.Tests | 662 |
| Reporting.Viewer.Blazor.Tests | 81 |

### Casos relevantes

- [Mapas](../tests/Hosting/Reporting.Hosting.AspNetCore.Tests/MapCatalogTests.cs) em dois hosts concorrentes com a mesma chave, escopo explícito vazio, precedência de conteúdo embutido e captura do registro. [Code First](../tests/Reporting.CodeFirst.Tests/MapCodeFirstTests.cs) com catálogo privado.
- [Diálogo do Designer](../tests/Blazor/Reporting.Designer.Blazor.DataConnect.Tests/ProviderDialogTests.cs) com seleção de provedor externo e teste de conexão. [Ciclo de vida](../tests/Blazor/Reporting.Designer.Blazor.DataConnect.Tests/ProviderRegistrationTests.cs) com SQLite, limite de prévia, erro, cancelamento e duplicidade. [Interrupção de fluxo](../tests/DataSources/Reporting.DataSources.Sqlite.Tests/SequentialSqlitePaginationTests.cs) após a primeira página.
- [Bancos reais em contêiner](../tests/DataSources/Reporting.DataSources.Integration.Tests/SqlConnectorContractTests.Designer.cs) com SQL Server, MySQL e PostgreSQL. Descoberta de esquema, chave primária, coluna anulável, leitura limitada e assinatura de procedimento.
- [Adaptadores externos](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.OutputAdapters.cs) para SVG, PNG e PDF. [Exportação de páginas](../tests/Output/Reporting.Output.Tests/PreparedPageExportTests.cs) com seleção, cancelamento da escrita e falha de destino.
- [Recortes aninhados](../tests/Rendering/Reporting.Rendering.Tests/ExternalClipTests.cs) em contextos com e sem suporte, incluindo exceção no callback. [Reprodução do Canvas](../tests/Rendering/Reporting.Rendering.Tests/RecordedCanvasRenderingTests.cs) com comparação de pixels no Skia.
- Verificação diferencial contra a R6 com os exemplos 01, 13, 17, 18, 19, 20, 21, 23, 26, 27 e 28 em pt-BR, totalizando 18 páginas por versão. SVG e JSON coincidiram byte a byte. PDF preservou ordem, página, texto e posição de 8.775 caracteres a quatro casas decimais. XLSX preservou o XML das planilhas, mesclagens, estilos e textos compartilhados.
- Os testes de componentes usaram bUnit. A impressão do Windows usou Microsoft Print to PDF. A verificação Android compilou o driver com o workload real. Não houve impressão física nem sessão interativa no navegador.

### Repetição

Use Windows com SDK .NET 10, workloads MAUI Windows e Android, Microsoft Print to PDF, Docker com contêineres Linux e a variável de ambiente `OMNIREPORT_TEST_LUALS` apontando para o executável do LuaLS. Confira as contagens de testes ignorados, pois o projeto detecta pré-requisitos opcionais.

```powershell
dotnet build OmniReport.slnx -c Release
dotnet test OmniReport.slnx -c Release --no-build --logger trx --results-directory artifacts/r7/results
dotnet build src/Printing/Reporting.Printing.Android -c Release -p:OMNIREPORT_BUILD_ANDROID=true --artifacts-path artifacts/r7/android
```
