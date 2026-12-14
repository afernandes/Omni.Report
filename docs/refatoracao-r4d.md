# R4D · Documentos e abas do Designer

A [pasta de documentos](../src/Blazor/Reporting.Designer.Blazor/Features/Documents) reúne a interface de abas e o estado de cada documento com o gerenciador da [R2B](refatoracao-r2b.md). Quatro arquivos de produção e três arquivos de testes mudaram de pasta sem alterações no conteúdo.

## Responsabilidades

| Arquivo | Responsabilidade |
|---|---|
| [DocumentTab.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/DocumentTab.cs) | Manter o relatório, o histórico, os catálogos, os valores dos parâmetros e as alterações pendentes de cada aba. |
| [TabBar.razor](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/TabBar.razor) e [TabBar.razor.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/TabBar.razor.cs) | Exibir as abas e o indicador de alterações e encaminhar os pedidos de ativação, criação e fechamento. |
| [ReportDesigner.Documents.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/ReportDesigner.Documents.cs) | Conectar o Designer ao gerenciador, aos arquivos locais e aos downloads. |
| [DesignerDocumentManager.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/DesignerDocumentManager.cs) | Coordenar abertura, gravação e confirmação de descarte. |
| [SubreportTabs.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/SubreportTabs.cs) | Identificar a aba de um sub-relatório pelo identificador do catálogo ou pelo elemento que contém a definição embutida. |

Os namespaces públicos de `DocumentTab` e `TabBar` continuam sendo `Reporting.Designer.Blazor.ViewModels` e `Reporting.Designer.Blazor.Components`. A integração com `IReportStorage` e os formatos dos arquivos permanecem iguais.

## Validação

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [quatro novos casos](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Documents/DocumentTabTests.cs) passaram antes e depois da movimentação. Dois exercitam a gravação e a reabertura em REPX e REPJSON com armazenamento em memória, histórico por aba e confirmação de descarte. Os demais verificam que dois elementos com o mesmo identificador de catálogo reutilizam a aba até o fechamento e que dois elementos com a mesma definição embutida mantêm edições independentes.

No exemplo 01 do Blazor Server, baixe uma cópia em cada formato antes de alterar o original. Duplique um elemento com Ctrl+D e abra uma cópia em outra aba. A cópia deve ter 18 elementos e o original, 19. Duplique um elemento na cópia e cancele a tentativa de fechamento. Desfaça no original e verifique que a cópia mantém seus 19 elementos. Descarte a cópia e refaça no original. Repita com o outro formato.

O fluxo passou no Edge em inglês e pt-BR. A suíte do Designer passou com 730 testes. O CSS gerado da biblioteca permaneceu idêntico e as 580 entradas da documentação XML coincidiram com a referência local da R4C.
