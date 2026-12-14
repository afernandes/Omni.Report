# R4B · Prévia do Designer

A [pasta de prévia](../src/Blazor/Reporting.Designer.Blazor/Features/Preview) reúne a sessão da [R2A](refatoracao-r2a.md), a integração com o Designer, a interface, a navegação e o cache. Foram movidos oito arquivos de produção e seis arquivos de teste. A sessão já estava na pasta de destino.

| Responsabilidade | Arquivo |
|---|---|
| Integrar o editor, os parâmetros e a preparação dos dados | [ReportDesigner.Preview.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/ReportDesigner.Preview.cs) |
| Controlar a geração, o cancelamento e o descarte do documento | [PreviewSession.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/PreviewSession.cs) |
| Exibir a barra de ações e o Viewer | [PreviewMode.razor](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/PreviewMode.razor) |
| Buscar texto, navegar pelas miniaturas e selecionar a origem | [PreviewNavigator.razor](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/PreviewNavigator.razor) |
| Reutilizar o cache de imagens do Viewer | [PreviewPageCache.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/PreviewPageCache.cs) |

## Integração

Os componentes mantêm o namespace `Reporting.Designer.Blazor.Components`. A declaração explícita em `PreviewNavigator.razor` mantém o vínculo com a classe parcial após a mudança de pasta. O cache permanece em `Reporting.Designer.Blazor.Services`. Não há alterações nos registros do host, nas URLs dos recursos estáticos ou na responsabilidade da sessão pelo documento. Impressão e exportação continuam na [R4A](refatoracao-r4a.md).

## Como validar

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [testes de prévia](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Preview) cobrem a sessão, os dados, o isolamento de documentos, o cache, a densidade da tela e a navegação. O [teste do navegador de páginas](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Preview/PreviewNavigatorTests.cs) verifica que a primeira miniatura exibe 1 e solicita o índice 0. Verifica também que selecionar uma origem retorna o identificador do elemento.

No exemplo Blazor Server, abra o Designer com a cultura desejada e selecione o exemplo 18. Pressione F5, avance para a segunda página e abra **Buscar e navegar**. Volte à primeira página pela miniatura e procure `Cliente 50`. O resultado deve levar à segunda página. Aumente o zoom, saia com Esc e abra a prévia novamente com F5. A navegação deve recomeçar na primeira página.

O fluxo passou no Edge em inglês e pt-BR. As 580 entradas do XML de documentação permaneceram iguais. Os dois arquivos de CSS isolado mantiveram as regras após normalizar os identificadores de escopo gerados pelo SDK.
