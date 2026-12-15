# R4K · Inventário arquitetural do Omni.Report

[Roadmap](../ROADMAP.md) · [Revisão do Designer](refatoracao-r4k.md) · [Inventário original](inventario-arquitetural-r0.md)

O recorte atual inclui as alterações locais da R4I à R4K sobre a [main após a R4H](https://github.com/afernandes/Omni.Report/tree/6367e5301ec86f9253515f69a0cfd2bd14e2da55). As diferenças abrangem todos os incrementos desde a R0. A medição repetida sobre [2228283](https://github.com/afernandes/Omni.Report/tree/222828320b2fd91a8fd79db42c539cddc84f9abf) reproduziu os totais da auditoria original.

## Solução

| Medida | R0 | R4K | Variação |
|---|---:|---:|---:|
| Projetos da solução | 82 | 82 | 0 |
| Referências diretas | 289 | 289 | 0 |
| Referências entre projetos de produção | 138 | 138 | 0 |
| Projetos em ciclos | 0 | 0 | 0 |
| Arquivos de produção | 874 | 936 | +62 |
| Linhas físicas de produção | 77995 | 78651 | +656 |
| Arquivos acima de 500 linhas | 30 | 27 | -3 |
| Arquivos a partir de 1.000 linhas | 8 | 4 | -4 |
| Métodos e construtores C# de produção | 2867 | 2958 | +91 |
| Membros acima de 80 linhas | 52 | 46 | -6 |
| Membros com pelo menos 20 decisões | 36 | 34 | -2 |
| Membros distintos para revisão | 59 | 54 | -5 |
| Arquivos C# analisados em todas as pastas | 1163 | 1217 | +54 |

## Designer Blazor

| Medida | R0 | R4K | Variação |
|---|---:|---:|---:|
| Arquivos | 375 | 436 | +61 |
| Linhas físicas | 34453 | 35087 | +634 |
| Arquivos acima de 500 linhas | 11 | 8 | -3 |
| Arquivos a partir de 1.000 linhas | 4 | 0 | -4 |
| Membros distintos para revisão | 15 | 10 | -5 |
| Linhas de ReportDesigner.razor.cs | 1020 | 155 | -865 |
| Linhas de todos os arquivos ReportDesigner.*.cs | 3369 | 2613 | -756 |

O total dos arquivos parciais ajuda a distinguir uma redistribuição física de uma redução efetiva. O projeto cresceu em linhas desde a R0. Os oito arquivos extensos do Designer estão identificados na [revisão final](refatoracao-r4k.md).

## Método e limites

Foi usado o [método da R0](auditoria-arquitetural-r0.md) com o SDK 10.0.405 e Roslyn em Preview, símbolos RELEASE, NET10_0 e NET10_0_OR_GREATER. Foram considerados os arquivos existentes de git ls-files -co --exclude-standard, incluindo novos arquivos locais. Contam-se linhas físicas de C#, Razor, CSS e JavaScript, exceto wwwroot/lib/. Em produção são 766 arquivos C#, 91 Razor, 56 CSS e 23 JavaScript. A análise sintática não detectou erros nesse recorte e não equivale à compilação de todos os alvos.

O grafo usa os caminhos de Project da solução e destinos distintos de ProjectReference, unindo condições. Alcance inclui dependências transitivas. Usos e testes contam referências diretas recebidas de produção e de testes. A lista de pacotes considera apenas PackageReference explícitas. O tamanho de cada projeto considera arquivos sob sua própria pasta.

Nenhum projeto de produção depende de exemplos ou testes. Os testes referenciam diretamente 38 dos 44 projetos de produção e alcançam 43 pelo grafo. Referências não medem cobertura.

## Produção

| Projeto | Arq. | Linhas | Maior arquivo | Diretas | Alcance | Usos | Testes | Pacotes |
|---|---:|---:|---|---|---:|---:|---:|---|
| [Designer.Blazor.DataConnect](../src/Blazor/Reporting.Designer.Blazor.DataConnect/Reporting.Designer.Blazor.DataConnect.csproj) | 5 | 757 | [DesignerDataConnect.cs](../src/Blazor/Reporting.Designer.Blazor.DataConnect/DesignerDataConnect.cs) (512) | Core, DataSources, DataSources.AdoNet, DataSources.MySql, DataSources.PostgreSql, DataSources.SqlServer, DataSources.Sqlite, Designer.Blazor | 20 | 0 | 1 | Microsoft.Extensions.DependencyInjection.Abstractions |
| [Designer.Blazor](../src/Blazor/Reporting.Designer.Blazor/Reporting.Designer.Blazor.csproj) | 436 | 35087 | [ElementViewModel.cs](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs) (945) | Core, Layout, Localization, Output, Output.Pdf, Printing, Serialization, Viewer.Blazor | 14 | 1 | 2 | — |
| [Viewer.Blazor](../src/Blazor/Reporting.Viewer.Blazor/Reporting.Viewer.Blazor.csproj) | 29 | 2156 | [ReportViewer.razor.cs](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs) (560) | Core, Layout, Localization, Output, Output.Pdf, Output.Svg, Printing, Rendering, Rendering.Skia | 12 | 1 | 1 | — |
| [DataSources.AdoNet](../src/DataSources/Reporting.DataSources.AdoNet/Reporting.DataSources.AdoNet.csproj) | 4 | 256 | [AdoNetDataSource.cs](../src/DataSources/Reporting.DataSources.AdoNet/AdoNetDataSource.cs) (183) | Core, DataSources | 2 | 5 | 1 | — |
| [DataSources.FileSystem](../src/DataSources/Reporting.DataSources.FileSystem/Reporting.DataSources.FileSystem.csproj) | 2 | 274 | [FileSystemDataSource.cs](../src/DataSources/Reporting.DataSources.FileSystem/FileSystemDataSource.cs) (241) | DataSources | 2 | 0 | 1 | — |
| [DataSources.Json](../src/DataSources/Reporting.DataSources.Json/Reporting.DataSources.Json.csproj) | 4 | 389 | [JsonDataSource.cs](../src/DataSources/Reporting.DataSources.Json/JsonDataSource.cs) (322) | DataSources | 2 | 1 | 1 | — |
| [DataSources.MySql](../src/DataSources/Reporting.DataSources.MySql/Reporting.DataSources.MySql.csproj) | 1 | 35 | [MySqlDataSource.cs](../src/DataSources/Reporting.DataSources.MySql/MySqlDataSource.cs) (35) | DataSources, DataSources.AdoNet | 3 | 1 | 1 | MySqlConnector |
| [DataSources.PostgreSql](../src/DataSources/Reporting.DataSources.PostgreSql/Reporting.DataSources.PostgreSql.csproj) | 1 | 58 | [PostgreSqlDataSource.cs](../src/DataSources/Reporting.DataSources.PostgreSql/PostgreSqlDataSource.cs) (58) | DataSources, DataSources.AdoNet | 3 | 1 | 1 | Npgsql |
| [DataSources.SqlServer](../src/DataSources/Reporting.DataSources.SqlServer/Reporting.DataSources.SqlServer.csproj) | 1 | 38 | [SqlServerDataSource.cs](../src/DataSources/Reporting.DataSources.SqlServer/SqlServerDataSource.cs) (38) | DataSources, DataSources.AdoNet | 3 | 1 | 1 | Microsoft.Data.SqlClient |
| [DataSources.Sqlite](../src/DataSources/Reporting.DataSources.Sqlite/Reporting.DataSources.Sqlite.csproj) | 1 | 58 | [SqliteDataSource.cs](../src/DataSources/Reporting.DataSources.Sqlite/SqliteDataSource.cs) (58) | DataSources, DataSources.AdoNet | 3 | 1 | 2 | Microsoft.Data.Sqlite |
| [DataSources.WebService](../src/DataSources/Reporting.DataSources.WebService/Reporting.DataSources.WebService.csproj) | 4 | 237 | [WebServiceDataSource.cs](../src/DataSources/Reporting.DataSources.WebService/WebServiceDataSource.cs) (151) | DataSources, DataSources.Json, DataSources.Xml | 4 | 0 | 1 | — |
| [DataSources.Xml](../src/DataSources/Reporting.DataSources.Xml/Reporting.DataSources.Xml.csproj) | 5 | 339 | [XmlDataSource.cs](../src/DataSources/Reporting.DataSources.Xml/XmlDataSource.cs) (247) | DataSources | 2 | 1 | 1 | — |
| [DataSources](../src/DataSources/Reporting.DataSources/Reporting.DataSources.csproj) | 17 | 732 | [TypeInference.cs](../src/DataSources/Reporting.DataSources/TypeInference.cs) (99) | Core | 1 | 13 | 4 | — |
| [Expressions.Lua.Worker](../src/Expressions/Reporting.Expressions.Lua.Worker/Reporting.Expressions.Lua.Worker.csproj) | 1 | 66 | [Program.cs](../src/Expressions/Reporting.Expressions.Lua.Worker/Program.cs) (66) | — | 0 | 0 | 1 | MoonSharp |
| [Expressions.Lua](../src/Expressions/Reporting.Expressions.Lua/Reporting.Expressions.Lua.csproj) | 5 | 573 | [LuaEditorSession.cs](../src/Expressions/Reporting.Expressions.Lua/LuaEditorSession.cs) (223) | Expressions | 2 | 0 | 2 | MoonSharp, Loretta.CodeAnalysis.Lua, StreamJsonRpc |
| [Expressions.Roslyn](../src/Expressions/Reporting.Expressions.Roslyn/Reporting.Expressions.Roslyn.csproj) | 4 | 244 | [RoslynCodeEvaluator.cs](../src/Expressions/Reporting.Expressions.Roslyn/RoslynCodeEvaluator.cs) (182) | Core, Expressions | 2 | 0 | 1 | Microsoft.CodeAnalysis.CSharp |
| [Expressions](../src/Expressions/Reporting.Expressions/Reporting.Expressions.csproj) | 42 | 3541 | [ExpressionEvaluator.cs](../src/Expressions/Reporting.Expressions/ExpressionEvaluator.cs) (847) | Core | 1 | 5 | 2 | NCalcSync |
| [Hosting.AspNetCore](../src/Hosting/Reporting.Hosting.AspNetCore/Reporting.Hosting.AspNetCore.csproj) | 3 | 190 | [ReportingBuilder.cs](../src/Hosting/Reporting.Hosting.AspNetCore/ReportingBuilder.cs) (148) | Core, DataSources, Expressions, Layout, Output, Printing, Rendering, Rendering.Skia, Serialization | 10 | 0 | 1 | — |
| [Output.All](../src/Output/Reporting.Output.All/Reporting.Output.All.csproj) | 1 | 42 | [OutputServiceCollectionExtensions.cs](../src/Output/Reporting.Output.All/OutputServiceCollectionExtensions.cs) (42) | Output, Output.Csv, Output.Docx, Output.Excel, Output.Html, Output.Json, Output.Markdown, Output.Pdf, Output.Svg, Output.Xml | 18 | 0 | 2 | Microsoft.Extensions.DependencyInjection.Abstractions |
| [Output.Csv](../src/Output/Reporting.Output.Csv/Reporting.Output.Csv.csproj) | 2 | 203 | [CsvExporter.cs](../src/Output/Reporting.Output.Csv/CsvExporter.cs) (171) | Core, Layout, Output | 7 | 1 | 1 | — |
| [Output.Docx](../src/Output/Reporting.Output.Docx/Reporting.Output.Docx.csproj) | 4 | 432 | [DocxExporter.cs](../src/Output/Reporting.Output.Docx/DocxExporter.cs) (272) | Core, Layout, Output, Output.Image | 9 | 1 | 1 | DocumentFormat.OpenXml |
| [Output.Excel](../src/Output/Reporting.Output.Excel/Reporting.Output.Excel.csproj) | 3 | 261 | [ExcelExporter.cs](../src/Output/Reporting.Output.Excel/ExcelExporter.cs) (210) | Core, Layout, Output | 7 | 1 | 2 | ClosedXML |
| [Output.Html](../src/Output/Reporting.Output.Html/Reporting.Output.Html.csproj) | 2 | 261 | [SvgHtmlExporter.cs](../src/Output/Reporting.Output.Html/SvgHtmlExporter.cs) (229) | Core, Layout, Output, Output.Svg | 9 | 1 | 1 | — |
| [Output.Image](../src/Output/Reporting.Output.Image/Reporting.Output.Image.csproj) | 5 | 475 | [PngImageExporter.cs](../src/Output/Reporting.Output.Image/PngImageExporter.cs) (153) | Core, Layout, Output, Rendering, Rendering.Skia | 8 | 1 | 2 | SkiaSharp |
| [Output.Json](../src/Output/Reporting.Output.Json/Reporting.Output.Json.csproj) | 3 | 337 | [JsonExporter.cs](../src/Output/Reporting.Output.Json/JsonExporter.cs) (300) | Core, Layout, Output | 7 | 1 | 1 | — |
| [Output.Markdown](../src/Output/Reporting.Output.Markdown/Reporting.Output.Markdown.csproj) | 2 | 423 | [MarkdownExporter.cs](../src/Output/Reporting.Output.Markdown/MarkdownExporter.cs) (397) | Core, Layout, Output | 7 | 1 | 1 | — |
| [Output.Pdf](../src/Output/Reporting.Output.Pdf/Reporting.Output.Pdf.csproj) | 5 | 618 | [PdfFontSubsetter.cs](../src/Output/Reporting.Output.Pdf/PdfFontSubsetter.cs) (223) | Core, Layout, Output, Rendering, Rendering.Skia | 8 | 4 | 2 | SkiaSharp, HarfBuzzSharp, HarfBuzzSharp.NativeAssets.Linux |
| [Output.Svg](../src/Output/Reporting.Output.Svg/Reporting.Output.Svg.csproj) | 4 | 408 | [SvgExporter.cs](../src/Output/Reporting.Output.Svg/SvgExporter.cs) (256) | Core, Layout, Output, Rendering, Rendering.Skia | 8 | 3 | 2 | SkiaSharp |
| [Output.Xml](../src/Output/Reporting.Output.Xml/Reporting.Output.Xml.csproj) | 3 | 275 | [XmlExporter.cs](../src/Output/Reporting.Output.Xml/XmlExporter.cs) (243) | Core, Layout, Output | 7 | 1 | 2 | — |
| [Output](../src/Output/Reporting.Output/Reporting.Output.csproj) | 8 | 363 | [ReportExporterExtensions.cs](../src/Output/Reporting.Output/ReportExporterExtensions.cs) (102) | Core, Layout | 6 | 15 | 0 | — |
| [Printing.Android](../src/Printing/Reporting.Printing.Android/Reporting.Printing.Android.csproj) | 2 | 178 | [AndroidPrintFrameworkPrinter.cs](../src/Printing/Reporting.Printing.Android/AndroidPrintFrameworkPrinter.cs) (106) | Core, Layout, Output, Output.Pdf, Printing | 10 | 0 | 0 | — |
| [Printing.EscPos](../src/Printing/Reporting.Printing.EscPos/Reporting.Printing.EscPos.csproj) | 8 | 430 | [EscPosPrinter.cs](../src/Printing/Reporting.Printing.EscPos/EscPosPrinter.cs) (227) | Core, Layout, Printing, Rendering, Rendering.Skia | 8 | 0 | 1 | SkiaSharp, System.IO.Ports |
| [Printing.WindowsSpooler](../src/Printing/Reporting.Printing.WindowsSpooler/Reporting.Printing.WindowsSpooler.csproj) | 1 | 227 | [WindowsSpoolerPrinter.cs](../src/Printing/Reporting.Printing.WindowsSpooler/WindowsSpoolerPrinter.cs) (227) | Core, Layout, Printing, Rendering, Rendering.Gdi | 8 | 0 | 1 | System.Drawing.Common |
| [Printing](../src/Printing/Reporting.Printing/Reporting.Printing.csproj) | 9 | 176 | [PrintPageSelection.cs](../src/Printing/Reporting.Printing/PrintPageSelection.cs) (32) | Core, Layout | 6 | 6 | 0 | — |
| [Rendering.Gdi](../src/Rendering/Reporting.Rendering.Gdi/Reporting.Rendering.Gdi.csproj) | 6 | 806 | [GdiRenderingContext.cs](../src/Rendering/Reporting.Rendering.Gdi/GdiRenderingContext.cs) (526) | Core, Rendering | 2 | 1 | 1 | System.Drawing.Common |
| [Rendering.Skia](../src/Rendering/Reporting.Rendering.Skia/Reporting.Rendering.Skia.csproj) | 14 | 1577 | [SkiaPrimitiveRenderer.cs](../src/Rendering/Reporting.Rendering.Skia/SkiaPrimitiveRenderer.cs) (576) | Core, Rendering | 2 | 6 | 2 | SkiaSharp, SkiaSharp.NativeAssets.Linux |
| [Rendering](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Rendering/Reporting.Rendering/Reporting.Rendering.csproj) | 21 | 786 | [CanvasPage.cs](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Rendering/Reporting.Rendering/Fluent/CanvasPage.cs) (107) | Core | 1 | 10 | 0 | — |
| [Barcode](../src/Reporting.Barcode/Reporting.Barcode.csproj) | 8 | 1022 | [QrEncoder.cs](../src/Reporting.Barcode/QrEncoder.cs) (556) | — | 0 | 1 | 1 | — |
| [CodeFirst](../src/Reporting.CodeFirst/Reporting.CodeFirst.csproj) | 11 | 1979 | [BandContent.cs](../src/Reporting.CodeFirst/BandContent.cs) (714) | Core, DataSources, Expressions, Layout | 6 | 0 | 12 | — |
| [Core](../src/Reporting.Core/Reporting.Core.csproj) | 126 | 3981 | [Color.cs](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Reporting.Core/Styling/Color.cs) (182) | — | 0 | 30 | 1 | — |
| [Layout](../src/Reporting.Layout/Reporting.Layout.csproj) | 90 | 9576 | [ReportPaginator.cs](../src/Reporting.Layout/ReportPaginator.cs) (1481) | Barcode, Core, DataSources, Expressions, Rendering | 5 | 19 | 5 | — |
| [Localization](../src/Reporting.Localization/Reporting.Localization.csproj) | 2 | 37 | [ReportLocalizationExtensions.cs](../src/Reporting.Localization/ReportLocalizationExtensions.cs) (33) | — | 0 | 2 | 0 | AndersonN.Omni.Localization |
| [Maps](../src/Reporting.Maps/Reporting.Maps.csproj) | 2 | 44 | [MapShapes.cs](../src/Reporting.Maps/MapShapes.cs) (23) | Core | 1 | 0 | 0 | — |
| [Serialization](../src/Reporting.Serialization/Reporting.Serialization.csproj) | 29 | 8704 | [RdlImporter.cs](../src/Reporting.Serialization/RdlImporter.cs) (1417) | Core | 1 | 2 | 2 | — |

## Testes

| Projeto | Arq. | Linhas | Maior arquivo | Diretas | Alcance | Usos | Testes | Pacotes |
|---|---:|---:|---|---|---:|---:|---:|---|
| [Designer.Blazor.DataConnect.Tests](../tests/Blazor/Reporting.Designer.Blazor.DataConnect.Tests/Reporting.Designer.Blazor.DataConnect.Tests.csproj) | 4 | 666 | [DesignerDataConnectTests.cs](../tests/Blazor/Reporting.Designer.Blazor.DataConnect.Tests/DesignerDataConnectTests.cs) (251) | Designer.Blazor, Designer.Blazor.DataConnect | 21 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, Microsoft.Data.Sqlite |
| [Designer.Blazor.Tests](../tests/Blazor/Reporting.Designer.Blazor.Tests/Reporting.Designer.Blazor.Tests.csproj) | 118 | 12863 | [AdvancedElementRoundTripTests.cs](../tests/Blazor/Reporting.Designer.Blazor.Tests/AdvancedElementRoundTripTests.cs) (472) | CodeFirst, Designer.Blazor, Expressions.Lua, Output.Xml, Samples.ExpiryBadge, Samples.PropertyEditors, Serialization | 20 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, PdfPig, bunit |
| [Viewer.Blazor.Tests](../tests/Blazor/Reporting.Viewer.Blazor.Tests/Reporting.Viewer.Blazor.Tests.csproj) | 14 | 1786 | [ReportViewerTests.cs](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.cs) (285) | CodeFirst, Output.Excel, Samples.CodeFirst, Viewer.Blazor | 32 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, bunit, PdfPig |
| [DataSources.AdoNet.Tests](../tests/DataSources/Reporting.DataSources.AdoNet.Tests/Reporting.DataSources.AdoNet.Tests.csproj) | 3 | 281 | [AdoNetDataSourceTests.cs](../tests/DataSources/Reporting.DataSources.AdoNet.Tests/AdoNetDataSourceTests.cs) (237) | DataSources, DataSources.AdoNet, DataSources.Sqlite | 4 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, Microsoft.Data.Sqlite |
| [DataSources.Integration.Tests](../tests/DataSources/Reporting.DataSources.Integration.Tests/Reporting.DataSources.Integration.Tests.csproj) | 3 | 490 | [DbEngineFixture.cs](../tests/DataSources/Reporting.DataSources.Integration.Tests/DbEngineFixture.cs) (202) | DataSources.MySql, DataSources.PostgreSql, DataSources.SqlServer | 6 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, Testcontainers.MsSql, Testcontainers.PostgreSql, Testcontainers.MySql, SSH.NET |
| [DataSources.Providers.Tests](../tests/DataSources/Reporting.DataSources.Providers.Tests/Reporting.DataSources.Providers.Tests.csproj) | 5 | 709 | [JsonDataSourceTests.cs](../tests/DataSources/Reporting.DataSources.Providers.Tests/JsonDataSourceTests.cs) (198) | DataSources, DataSources.FileSystem, DataSources.Json, DataSources.WebService, DataSources.Xml | 6 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [DataSources.Sqlite.Tests](../tests/DataSources/Reporting.DataSources.Sqlite.Tests/Reporting.DataSources.Sqlite.Tests.csproj) | 2 | 210 | [SqliteDataSourceE2ETests.cs](../tests/DataSources/Reporting.DataSources.Sqlite.Tests/SqliteDataSourceE2ETests.cs) (163) | CodeFirst, DataSources, DataSources.Sqlite | 9 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, Microsoft.Data.Sqlite |
| [DataSources.Tests](../tests/DataSources/Reporting.DataSources.Tests/Reporting.DataSources.Tests.csproj) | 4 | 344 | [ParameterValueResolverTests.cs](../tests/DataSources/Reporting.DataSources.Tests/ParameterValueResolverTests.cs) (142) | DataSources | 2 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Expressions.Lua.Tests](../tests/Expressions/Reporting.Expressions.Lua.Tests/Reporting.Expressions.Lua.Tests.csproj) | 3 | 208 | [LuaReportScriptExecutionTests.cs](../tests/Expressions/Reporting.Expressions.Lua.Tests/LuaReportScriptExecutionTests.cs) (104) | Expressions.Lua, Expressions.Lua.Worker | 4 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Expressions.Roslyn.Tests](../tests/Expressions/Reporting.Expressions.Roslyn.Tests/Reporting.Expressions.Roslyn.Tests.csproj) | 4 | 188 | [RoslynCodeTests.cs](../tests/Expressions/Reporting.Expressions.Roslyn.Tests/RoslynCodeTests.cs) (83) | CodeFirst, Expressions, Expressions.Roslyn, Layout | 8 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Expressions.Tests](../tests/Expressions/Reporting.Expressions.Tests/Reporting.Expressions.Tests.csproj) | 18 | 2009 | [SsrsFunctionTests.cs](../tests/Expressions/Reporting.Expressions.Tests/SsrsFunctionTests.cs) (253) | Expressions | 2 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Hosting.AspNetCore.Tests](../tests/Hosting/Reporting.Hosting.AspNetCore.Tests/Reporting.Hosting.AspNetCore.Tests.csproj) | 3 | 288 | [ReportingBuilderTests.cs](../tests/Hosting/Reporting.Hosting.AspNetCore.Tests/ReportingBuilderTests.cs) (212) | Hosting.AspNetCore, Output.All | 22 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Output.Docx.Tests](../tests/Output/Reporting.Output.Docx.Tests/Reporting.Output.Docx.Tests.csproj) | 2 | 387 | [DocxExporterTests.cs](../tests/Output/Reporting.Output.Docx.Tests/DocxExporterTests.cs) (306) | CodeFirst, Output.Docx, Samples.CodeFirst | 32 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, DocumentFormat.OpenXml |
| [Output.Excel.Tests](../tests/Output/Reporting.Output.Excel.Tests/Reporting.Output.Excel.Tests.csproj) | 7 | 523 | [ExcelExporterTests.cs](../tests/Output/Reporting.Output.Excel.Tests/ExcelExporterTests.cs) (181) | CodeFirst, Output.Excel, Samples.CodeFirst | 30 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, ClosedXML |
| [Output.Pdf.Tests](../tests/Output/Reporting.Output.Pdf.Tests/Reporting.Output.Pdf.Tests.csproj) | 10 | 887 | [FontEmbeddingTests.cs](../tests/Output/Reporting.Output.Pdf.Tests/FontEmbeddingTests.cs) (309) | CodeFirst, Output.Pdf, Samples.CodeFirst | 30 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, PdfPig |
| [Output.Tests](../tests/Output/Reporting.Output.Tests/Reporting.Output.Tests.csproj) | 17 | 1767 | [ImageRasterBudgetTests.cs](../tests/Output/Reporting.Output.Tests/ImageRasterBudgetTests.cs) (234) | CodeFirst, Output.All, Output.Csv, Output.Html, Output.Image, Output.Json, Output.Markdown, Output.Pdf, Output.Svg, Output.Xml | 20 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, System.Drawing.Common |
| [Printing.EscPos.Tests](../tests/Printing/Reporting.Printing.EscPos.Tests/Reporting.Printing.EscPos.Tests.csproj) | 6 | 535 | [EscPosPrinterTests.cs](../tests/Printing/Reporting.Printing.EscPos.Tests/EscPosPrinterTests.cs) (162) | CodeFirst, Output.Image, Printing.EscPos, Samples.CodeFirst | 31 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Printing.WindowsSpooler.Tests](../tests/Printing/Reporting.Printing.WindowsSpooler.Tests/Reporting.Printing.WindowsSpooler.Tests.csproj) | 3 | 404 | [PrintingReplayTests.cs](../tests/Printing/Reporting.Printing.WindowsSpooler.Tests/PrintingReplayTests.cs) (193) | CodeFirst, Printing.WindowsSpooler, Samples.CodeFirst | 32 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, PdfPig |
| [Golden.Tests](../tests/Regression/Reporting.Golden.Tests/Reporting.Golden.Tests.csproj) | 10 | 792 | [DisplayList.cs](../tests/Regression/Reporting.Golden.Tests/DisplayList.cs) (223) | CodeFirst, Layout, Output.Svg | 10 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, Verify.Xunit |
| [Rendering.Gdi.Tests](../tests/Rendering/Reporting.Rendering.Gdi.Tests/Reporting.Rendering.Gdi.Tests.csproj) | 5 | 387 | [GdiRenderingContextTests.cs](../tests/Rendering/Reporting.Rendering.Gdi.Tests/GdiRenderingContextTests.cs) (218) | Layout, Rendering.Gdi | 7 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector, System.Drawing.Common |
| [Rendering.Tests](../tests/Rendering/Reporting.Rendering.Tests/Reporting.Rendering.Tests.csproj) | 12 | 1508 | [SkiaRenderPrimitivesTests.cs](../tests/Rendering/Reporting.Rendering.Tests/SkiaRenderPrimitivesTests.cs) (347) | Layout, Rendering.Skia | 7 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Barcode.Tests](../tests/Reporting.Barcode.Tests/Reporting.Barcode.Tests.csproj) | 2 | 199 | [QrEncoderTests.cs](../tests/Reporting.Barcode.Tests/QrEncoderTests.cs) (104) | Barcode | 1 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [CodeFirst.Tests](../tests/Reporting.CodeFirst.Tests/Reporting.CodeFirst.Tests.csproj) | 32 | 3872 | [TablixMatrixTests.cs](../tests/Reporting.CodeFirst.Tests/TablixMatrixTests.cs) (414) | CodeFirst, Rendering.Skia, Samples.CodeFirst | 30 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Core.Tests](../tests/Reporting.Core.Tests/Reporting.Core.Tests.csproj) | 8 | 988 | [StylingAndCommonTests.cs](../tests/Reporting.Core.Tests/StylingAndCommonTests.cs) (263) | Core | 1 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Layout.Tests](../tests/Reporting.Layout.Tests/Reporting.Layout.Tests.csproj) | 35 | 5009 | [PaginationEdgeCaseTests.cs](../tests/Reporting.Layout.Tests/PaginationEdgeCaseTests.cs) (670) | Layout | 6 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |
| [Serialization.Tests](../tests/Reporting.Serialization.Tests/Reporting.Serialization.Tests.csproj) | 33 | 6644 | [RdlImporterTests.cs](../tests/Reporting.Serialization.Tests/RdlImporterTests.cs) (1398) | Samples.CodeFirst, Serialization | 30 | 0 | 0 | Microsoft.NET.Test.Sdk, xunit, xunit.runner.visualstudio, FluentAssertions, coverlet.collector |

## Exemplos

| Projeto | Arq. | Linhas | Maior arquivo | Diretas | Alcance | Usos | Testes | Pacotes |
|---|---:|---:|---|---|---:|---:|---:|---|
| [Samples.BlazorServer](../samples/Reporting.Samples.BlazorServer/Reporting.Samples.BlazorServer.csproj) | 21 | 1404 | [DemoSqliteReport.cs](../samples/Reporting.Samples.BlazorServer/DemoSqliteReport.cs) (293) | CodeFirst, DataSources.FileSystem, DataSources.Json, DataSources.WebService, DataSources.Xml, Designer.Blazor, Designer.Blazor.DataConnect, Expressions.Lua, Expressions.Lua.Worker, Output.All, Samples.CodeFirst, Samples.ExpiryBadge, Samples.PropertyEditors, Viewer.Blazor | 43 | 0 | 0 | Microsoft.Data.Sqlite |
| [Samples.CanvasViewer](../samples/Reporting.Samples.CanvasViewer/Reporting.Samples.CanvasViewer.csproj) | 6 | 107 | [PackingSlipReport.cs](../samples/Reporting.Samples.CanvasViewer/PackingSlipReport.cs) (54) | Viewer.Blazor | 13 | 0 | 0 | — |
| [Samples.CodeFirst](../samples/Reporting.Samples.CodeFirst/Reporting.Samples.CodeFirst.csproj) | 36 | 2590 | [Program.cs](../samples/Reporting.Samples.CodeFirst/Program.cs) (305) | CodeFirst, DataSources.AdoNet, DataSources.FileSystem, DataSources.Json, DataSources.Sqlite, DataSources.WebService, DataSources.Xml, Expressions.Lua, Expressions.Lua.Worker, Expressions.Roslyn, Maps, Output.Csv, Output.Excel, Output.Html, Output.Json, Output.Markdown, Output.Pdf, Output.Svg, Printing.EscPos, Rendering.Skia, Serialization | 29 | 0 | 8 | Microsoft.Data.Sqlite |
| [Samples.DatabaseReport](../samples/Reporting.Samples.DatabaseReport/Reporting.Samples.DatabaseReport.csproj) | 1 | 162 | [Program.cs](../samples/Reporting.Samples.DatabaseReport/Program.cs) (162) | CodeFirst, DataSources.Sqlite, Output.Csv, Output.Excel, Output.Html, Output.Pdf, Output.Svg, Rendering.Skia | 16 | 0 | 0 | Microsoft.Data.Sqlite |
| [Samples.ExpiryBadge](../samples/Reporting.Samples.ExpiryBadge/Reporting.Samples.ExpiryBadge.csproj) | 4 | 80 | [ExpiryBadgeElement.cs](../samples/Reporting.Samples.ExpiryBadge/ExpiryBadgeElement.cs) (45) | CodeFirst | 7 | 0 | 1 | — |
| [Samples.MauiHybrid](../samples/Reporting.Samples.MauiHybrid/Reporting.Samples.MauiHybrid.csproj) | 14 | 501 | [app.css](../samples/Reporting.Samples.MauiHybrid/wwwroot/app.css) (196) | CodeFirst, Designer.Blazor, Designer.Blazor.DataConnect, Printing.Android, Printing.WindowsSpooler, Samples.CodeFirst, Viewer.Blazor | 40 | 0 | 0 | Microsoft.Maui.Controls, Microsoft.AspNetCore.Components.WebView.Maui, Microsoft.Extensions.Logging.Debug |
| [Samples.Minimal](../samples/Reporting.Samples.Minimal/Reporting.Samples.Minimal.csproj) | 4 | 179 | [Program.cs](../samples/Reporting.Samples.Minimal/Program.cs) (54) | Rendering.Gdi, Rendering.Skia | 4 | 0 | 0 | — |
| [Samples.PropertyEditors](../samples/Reporting.Samples.PropertyEditors/Reporting.Samples.PropertyEditors.csproj) | 12 | 165 | [ExpiryBadgeAction.cs](../samples/Reporting.Samples.PropertyEditors/ExpiryBadgeAction.cs) (33) | Designer.Blazor, Samples.ExpiryBadge | 17 | 0 | 1 | AndersonN.Omni.Blazor |
| [Samples.RdlImport](../samples/Reporting.Samples.RdlImport/Reporting.Samples.RdlImport.csproj) | 1 | 119 | [Program.cs](../samples/Reporting.Samples.RdlImport/Program.cs) (119) | DataSources, Layout, Output.Html, Output.Image, Output.Pdf, Rendering.Skia, Serialization | 13 | 0 | 0 | — |
| [Samples.WindowsPrinting](../samples/Reporting.Samples.WindowsPrinting/Reporting.Samples.WindowsPrinting.csproj) | 1 | 63 | [Program.cs](../samples/Reporting.Samples.WindowsPrinting/Program.cs) (63) | CodeFirst, Printing.WindowsSpooler, Samples.CodeFirst | 32 | 0 | 0 | — |

## Benchmarks

| Projeto | Arq. | Linhas | Maior arquivo | Diretas | Alcance | Usos | Testes | Pacotes |
|---|---:|---:|---|---|---:|---:|---:|---|
| [Benchmarks](../benchmarks/Reporting.Benchmarks/Reporting.Benchmarks.csproj) | 8 | 464 | [PaginationBenchmarks.cs](../benchmarks/Reporting.Benchmarks/PaginationBenchmarks.cs) (100) | CodeFirst, DataSources, Expressions, Layout, Output.Excel, Output.Json, Output.Pdf | 12 | 0 | 0 | BenchmarkDotNet |

## Templates

| Projeto | Arq. | Linhas | Maior arquivo | Diretas | Alcance | Usos | Testes | Pacotes |
|---|---:|---:|---|---|---:|---:|---:|---|
| [Omni.Report.Templates](../templates/Omni.Report.Templates.csproj) | 2 | 33 | [SampleBadgeElement.cs](../templates/component-library/SampleBadgeElement.cs) (24) | — | 0 | 0 | 0 | — |

## Arquivos de produção acima de 500 linhas

| Arquivo | Linhas | Maior membro C# | Linhas do membro |
|---|---:|---|---:|
| [Reporting.Layout/ReportPaginator.cs](../src/Reporting.Layout/ReportPaginator.cs) | 1481 | [ExecutePassAsync](../src/Reporting.Layout/ReportPaginator.cs#L620) | 346 |
| [Reporting.Serialization/RdlImporter.cs](../src/Reporting.Serialization/RdlImporter.cs) | 1417 | [ReadDocument](../src/Reporting.Serialization/RdlImporter.cs#L63) | 115 |
| [Reporting.Serialization/Internal/RdlWriter.cs](../src/Reporting.Serialization/Internal/RdlWriter.cs) | 1206 | [Write](../src/Reporting.Serialization/Internal/RdlWriter.cs#L67) | 128 |
| [Reporting.Layout/Internal/BandRenderer.cs](../src/Reporting.Layout/Internal/BandRenderer.cs) | 1013 | [RenderElement](../src/Reporting.Layout/Internal/BandRenderer.cs#L327) | 290 |
| [Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs) | 945 | [Clone](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs#L834) | 49 |
| [Reporting.Serialization/Internal/RepJsonWriter.cs](../src/Reporting.Serialization/Internal/RepJsonWriter.cs) | 918 | [WriteElement](../src/Reporting.Serialization/Internal/RepJsonWriter.cs#L377) | 362 |
| [Reporting.Serialization/Internal/RepxWriter.cs](../src/Reporting.Serialization/Internal/RepxWriter.cs) | 891 | [WriteElement](../src/Reporting.Serialization/Internal/RepxWriter.cs#L388) | 108 |
| [Expressions/Reporting.Expressions/ExpressionEvaluator.cs](../src/Expressions/Reporting.Expressions/ExpressionEvaluator.cs) | 847 | [TryEvaluateScalarFunction](../src/Expressions/Reporting.Expressions/ExpressionEvaluator.cs#L440) | 243 |
| [Blazor/Reporting.Designer.Blazor/wwwroot/css/layout.css](../src/Blazor/Reporting.Designer.Blazor/wwwroot/css/layout.css) | 808 | — | — |
| [Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.css](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.css) | 735 | — | — |
| [Reporting.CodeFirst/BandContent.cs](../src/Reporting.CodeFirst/BandContent.cs) | 714 | [Bind](../src/Reporting.CodeFirst/BandContent.cs#L664) | 21 |
| [Reporting.Serialization/Internal/RepxReader.cs](../src/Reporting.Serialization/Internal/RepxReader.cs) | 699 | [ReadElement](../src/Reporting.Serialization/Internal/RepxReader.cs#L307) | 71 |
| [Reporting.Serialization/Internal/RepJsonReader.cs](../src/Reporting.Serialization/Internal/RepJsonReader.cs) | 690 | [ReadElement](../src/Reporting.Serialization/Internal/RepJsonReader.cs#L301) | 106 |
| [Reporting.Layout/Internal/ChartRenderer.cs](../src/Reporting.Layout/Internal/ChartRenderer.cs) | 686 | [RenderCartesian](../src/Reporting.Layout/Internal/ChartRenderer.cs#L208) | 180 |
| [Reporting.Layout/Internal/TablixRenderer.cs](../src/Reporting.Layout/Internal/TablixRenderer.cs) | 685 | [RenderMatrixTile](../src/Reporting.Layout/Internal/TablixRenderer.cs#L249) | 185 |
| [Blazor/Reporting.Designer.Blazor/wwwroot/js/monaco-host.js](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/monaco-host.js) | 645 | — | — |
| [Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor.cs) | 584 | [OnParametersSet](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor.cs#L77) | 49 |
| [Rendering/Reporting.Rendering.Skia/SkiaPrimitiveRenderer.cs](../src/Rendering/Reporting.Rendering.Skia/SkiaPrimitiveRenderer.cs) | 576 | [DrawText](../src/Rendering/Reporting.Rendering.Skia/SkiaPrimitiveRenderer.cs#L74) | 83 |
| [Expressions/Reporting.Expressions/ReportExpressionContext.cs](../src/Expressions/Reporting.Expressions/ReportExpressionContext.cs) | 575 | [EvaluateLookup](../src/Expressions/Reporting.Expressions/ReportExpressionContext.cs#L505) | 38 |
| [Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs) | 560 | [RunExportAsync](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L452) | 51 |
| [Reporting.Barcode/QrEncoder.cs](../src/Reporting.Barcode/QrEncoder.cs) | 556 | [Penalty](../src/Reporting.Barcode/QrEncoder.cs#L382) | 46 |
| [Blazor/Reporting.Designer.Blazor/wwwroot/css/overlays.css](../src/Blazor/Reporting.Designer.Blazor/wwwroot/css/overlays.css) | 540 | — | — |
| [Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor.cs) | 539 | [ElementInner](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor.cs#L422) | 90 |
| [Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor) | 534 | — | — |
| [Rendering/Reporting.Rendering.Gdi/GdiRenderingContext.cs](../src/Rendering/Reporting.Rendering.Gdi/GdiRenderingContext.cs) | 526 | [EndPage](../src/Rendering/Reporting.Rendering.Gdi/GdiRenderingContext.cs#L132) | 49 |
| [Reporting.Layout/Internal/KpiRenderer.cs](../src/Reporting.Layout/Internal/KpiRenderer.cs) | 520 | [RenderSparkline](../src/Reporting.Layout/Internal/KpiRenderer.cs#L212) | 86 |
| [Blazor/Reporting.Designer.Blazor.DataConnect/DesignerDataConnect.cs](../src/Blazor/Reporting.Designer.Blazor.DataConnect/DesignerDataConnect.cs) | 512 | [PreviewAsync](../src/Blazor/Reporting.Designer.Blazor.DataConnect/DesignerDataConnect.cs#L119) | 60 |

## Métodos e construtores para revisão

A triagem une membros acima de 80 linhas e membros com pelo menos 20 decisões sintáticas. Inclui atributos e funções locais no corpo do membro. Conta if, braços de expressões switch, casos simples e de padrão, ternários, ForEachStatementSyntax, for, while e catch. A contagem é um indicador de revisão, sem equivalência com complexidade ciclomática.

| Membro | Arquivo | Linhas | Decisões |
|---|---|---:|---:|
| [WriteElement](../src/Reporting.Serialization/Internal/RepJsonWriter.cs#L377) | RepJsonWriter.cs:377 | 362 | 76 |
| [ExecutePassAsync](../src/Reporting.Layout/ReportPaginator.cs#L620) | ReportPaginator.cs:620 | 346 | 52 |
| [RenderElement](../src/Reporting.Layout/Internal/BandRenderer.cs#L327) | BandRenderer.cs:327 | 290 | 52 |
| [TryEvaluateScalarFunction](../src/Expressions/Reporting.Expressions/ExpressionEvaluator.cs#L440) | ExpressionEvaluator.cs:440 | 243 | 125 |
| [RenderMatrixTile](../src/Reporting.Layout/Internal/TablixRenderer.cs#L249) | TablixRenderer.cs:249 | 185 | 31 |
| [RenderCartesian](../src/Reporting.Layout/Internal/ChartRenderer.cs#L208) | ChartRenderer.cs:208 | 180 | 26 |
| [WriteTables](../src/Output/Reporting.Output.Markdown/MarkdownExporter.cs#L89) | MarkdownExporter.cs:89 | 154 | 24 |
| [Analyze](../src/Reporting.Layout/Analysis/ReportAnalyzer.cs#L12) | ReportAnalyzer.cs:12 | 150 | 41 |
| [Bind](../src/Expressions/Reporting.Expressions/ExpressionEvaluator.cs#L113) | ExpressionEvaluator.cs:113 | 148 | 40 |
| [RenderFlatCore](../src/Reporting.Layout/Internal/TablixRenderer.cs#L104) | TablixRenderer.cs:104 | 143 | 20 |
| [TryFlatTablixBands](../src/Reporting.Serialization/RdlImporter.Tablix.cs#L207) | RdlImporter.Tablix.cs:207 | 138 | 23 |
| [Find](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Parameters/ParameterUsage.cs#L9) | ParameterUsage.cs:9 | 137 | 34 |
| [ReadMatrixMeasures](../src/Reporting.Serialization/RdlImporter.Matrix.cs#L13) | RdlImporter.Matrix.cs:13 | 137 | 29 |
| [EmitBandSplit](../src/Reporting.Layout/ReportPaginator.cs#L1095) | ReportPaginator.cs:1095 | 131 | 18 |
| [TryCoerce](../src/Reporting.Layout/Internal/PropertyPathBinder.cs#L110) | PropertyPathBinder.cs:110 | 130 | 28 |
| [TestEditedExpressionAsync](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Editor/ReportDesigner.Expressions.cs#L164) | ReportDesigner.Expressions.cs:164 | 129 | 22 |
| [Render](../src/Reporting.Layout/Internal/MapRenderer.cs#L38) | MapRenderer.cs:38 | 128 | 19 |
| [Write](../src/Reporting.Serialization/Internal/RdlWriter.cs#L67) | RdlWriter.cs:67 | 128 | 15 |
| [WriteDataSet](../src/Reporting.Serialization/Internal/RdlWriter.cs#L412) | RdlWriter.cs:412 | 121 | 23 |
| [PrintPagesAsync](../src/Printing/Reporting.Printing.WindowsSpooler/WindowsSpoolerPrinter.cs#L82) | WindowsSpoolerPrinter.cs:82 | 117 | 14 |
| [EmitSubDetails](../src/Reporting.Layout/ReportPaginator.cs#L374) | ReportPaginator.cs:374 | 115 | 17 |
| [ReadDocument](../src/Reporting.Serialization/RdlImporter.cs#L63) | RdlImporter.cs:63 | 115 | 14 |
| [Plan](../src/Blazor/Reporting.Designer.Blazor/Features/Formatting/Colors/ColorReplacement.cs#L21) | ColorReplacement.cs:21 | 109 | 23 |
| [Build](../src/Reporting.Core/Authoring/ReportBlueprint.cs#L25) | ReportBlueprint.cs:25 | 109 | 25 |
| [WriteElement](../src/Reporting.Serialization/Internal/RepxWriter.cs#L388) | RepxWriter.cs:388 | 108 | 30 |
| [ReadElement](../src/Reporting.Serialization/Internal/RepJsonReader.cs#L301) | RepJsonReader.cs:301 | 106 | 20 |
| [Dependencies](../src/Expressions/Reporting.Expressions/Validation/LayoutExpressionValidator.cs#L235) | LayoutExpressionValidator.cs:235 | 104 | 29 |
| [GetPath](../src/Blazor/Reporting.Designer.Blazor/Icons/IconCatalog.cs#L13) | IconCatalog.cs:13 | 102 | 97 |
| [BuildIterationRows](../src/Reporting.Layout/ReportPaginator.cs#L234) | ReportPaginator.cs:234 | 101 | 9 |
| [Build](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/DesignerCommandCatalog.cs#L28) | DesignerCommandCatalog.cs:28 | 99 | 5 |
| [Apply](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Parameters/ParameterEditorDialog.razor.cs#L133) | ParameterEditorDialog.razor.cs:133 | 92 | 20 |
| [StyleElement](../src/Reporting.Serialization/Internal/RdlWriter.cs#L1029) | RdlWriter.cs:1029 | 92 | 23 |
| [ElementInner](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor.cs#L422) | BandCanvas.razor.cs:422 | 90 | 22 |
| [WritePrimitive](../src/Output/Reporting.Output.Json/JsonExporter.cs#L136) | JsonExporter.cs:136 | 89 | 15 |
| [RenderCategory](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Editor/ExpressionEditorDialog.razor.cs#L204) | ExpressionEditorDialog.razor.cs:204 | 88 | 9 |
| [Validate](../src/Expressions/Reporting.Expressions/Validation/LayoutExpressionValidator.cs#L43) | LayoutExpressionValidator.cs:43 | 88 | 30 |
| [RenderSparkline](../src/Reporting.Layout/Internal/KpiRenderer.cs#L212) | KpiRenderer.cs:212 | 86 | 8 |
| [RenderTemplateSlice](../src/Reporting.Layout/Internal/TablixRenderer.FlatTemplate.cs#L13) | TablixRenderer.FlatTemplate.cs:13 | 86 | 11 |
| [WriteFlatTablix](../src/Reporting.Serialization/Internal/RdlWriter.Tablix.cs#L228) | RdlWriter.Tablix.cs:228 | 86 | 13 |
| [WritePrimitive](../src/Output/Reporting.Output.Xml/XmlExporter.cs#L109) | XmlExporter.cs:109 | 84 | 16 |
| [MeasureWholeGroup](../src/Reporting.Layout/ReportPaginator.KeepTogether.cs#L23) | ReportPaginator.KeepTogether.cs:23 | 84 | 9 |
| [FlatTableTablix](../src/Reporting.Serialization/RdlImporter.Tablix.cs#L115) | RdlImporter.Tablix.cs:115 | 84 | 15 |
| [DrawText](../src/Rendering/Reporting.Rendering.Skia/SkiaPrimitiveRenderer.cs#L74) | SkiaPrimitiveRenderer.cs:74 | 83 | 15 |
| [Build](../src/Reporting.CodeFirst/TablixBuilder.cs#L195) | TablixBuilder.cs:195 | 81 | 7 |
| [Render](../src/Reporting.Layout/Internal/ChartRenderer.cs#L45) | ChartRenderer.cs:45 | 81 | 14 |
| [ApplyFilterAndSort](../src/Reporting.Layout/ReportPaginator.cs#L499) | ReportPaginator.cs:499 | 81 | 18 |
| [AnalyzeAsync](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.Diagnostics.cs#L25) | ReportDesigner.Diagnostics.cs:25 | 79 | 21 |
| [Read](../src/Reporting.Serialization/Internal/RdlDataSetFilters.cs#L12) | RdlDataSetFilters.cs:12 | 69 | 20 |
| [OnKeyDown](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/ReportDesigner.Keyboard.cs#L8) | ReportDesigner.Keyboard.cs:8 | 65 | 28 |
| [Enumerate](../src/Expressions/Reporting.Expressions/Validation/LayoutExpressionTarget.cs#L19) | LayoutExpressionTarget.cs:19 | 62 | 22 |
| [WriteTablixContent](../src/Reporting.Serialization/Internal/RepxWriter.cs#L747) | RepxWriter.cs:747 | 56 | 20 |
| [Penalty](../src/Reporting.Barcode/QrEncoder.cs#L382) | QrEncoder.cs:382 | 46 | 22 |
| [EncodeCodabar](../src/Reporting.Barcode/Barcode1DEncoder.cs#L133) | Barcode1DEncoder.cs:133 | 35 | 27 |
| [Collect](../src/Reporting.Layout/Internal/MapRenderer.cs#L316) | MapRenderer.cs:316 | 33 | 20 |
