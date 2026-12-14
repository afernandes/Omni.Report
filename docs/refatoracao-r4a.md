# R4A · Organização da impressão e exportação no Designer

A [R4](auditoria-arquitetural-r0.md) prevê uma funcionalidade por PR. O primeiro conjunto reúne o fluxo de saída, desde os comandos do Designer até a escolha de exportador ou impressora. A [sessão de prévia](refatoracao-r2a.md) continua responsável pelo documento preparado.

## Onde fazer alterações

| Necessidade | Local |
|---|---|
| Integrar os comandos e o estado da tela | [ReportDesigner.Output.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Output/ReportDesigner.Output.cs) |
| Controlar exclusão mútua, cancelamento ou falhas | [DesignerOutputSession.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Output/DesignerOutputSession.cs) |
| Alterar a descoberta de formatos ou o nome do arquivo | [Export](../src/Blazor/Reporting.Designer.Blazor/Features/Output/Export) |
| Alterar o diálogo, a seleção de páginas ou os adaptadores de impressão | [Printing](../src/Blazor/Reporting.Designer.Blazor/Features/Output/Printing) |
| Alterar registros de serviços da saída | [ServiceCollectionExtensions.Output.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Output/ServiceCollectionExtensions.Output.cs) |
| Testar o fluxo com exportadores ou impressoras simuladas | [Testes de saída](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Output) |

## Integração

Os aplicativos continuam usando `Reporting.Designer.Blazor.Services` e `Reporting.Designer.Blazor.Components`. Os métodos de extensão mantêm a mesma classe pública. O registro do Monaco continua independente. O diálogo preserva o conjunto de arquivos Razor, C# e CSS isolado. O JavaScript permanece em `wwwroot` para preservar URLs e importações.

## Verificação

Execute `dotnet build src/Blazor/Reporting.Designer.Blazor -c Release` e `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. No exemplo Blazor Server, abra o relatório 01 em inglês e em pt-BR. Use Ctrl+P, confirme os parâmetros, confira as opções e cancele. Repita o atalho e selecione o destino PDF. Abra o arquivo baixado e verifique o título do relatório e os dados.

Na validação local, passaram os 723 testes do Designer. As 580 entradas do XML de documentação permaneceram iguais. O CSS do diálogo manteve as regras após a normalização do identificador de escopo gerado pelo SDK. No Edge, ambos os idiomas produziram um PDF de uma página com o título e os dados do exemplo. A impressão física não foi exercitada.
