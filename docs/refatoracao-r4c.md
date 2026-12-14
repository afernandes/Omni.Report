# R4C · Comandos do Designer

A [pasta de comandos](../src/Blazor/Reporting.Designer.Blazor/Features/Commands) reúne os componentes da interface e o catálogo com os serviços de execução da [R2C](refatoracao-r2c.md). Oito arquivos de produção e quatro de testes mudaram de pasta sem alterações no conteúdo.

## Onde alterar um comando

| Responsabilidade | Arquivo |
|---|---|
| Identificador, título, ícone, menu e atalho exibido | [DesignerCommandCatalog.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/DesignerCommandCatalog.cs) |
| Vínculo entre o identificador e a ação do Designer | [ReportDesigner.Commands.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/ReportDesigner.Commands.cs) |
| Tratamento das teclas e escopo dos atalhos | [ReportDesigner.Keyboard.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/ReportDesigner.Keyboard.cs) |
| Exibição e seleção de uma entrada de menu | [MenuCommandItem.razor](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/MenuCommandItem.razor) |
| Busca e navegação pela paleta | [CommandPalette.razor.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/CommandPalette.razor.cs) |

Ao adicionar um atalho, confira tanto o texto exibido no catálogo quanto o tratamento da tecla. Se o navegador também usar a combinação, confira a captura em [keyboard.js](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer/interactions/keyboard.js). O controle de foco dos diálogos permanece compartilhado. Os namespaces públicos e os caminhos dos recursos estáticos continuam iguais.

## Verificação

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. O [teste de menu e paleta](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Commands/CommandSurfaceTests.cs) usa os catálogos em inglês e pt-BR. Ele seleciona **Salvar como…** pelo menu e pela busca com seta para baixo e Enter, verifica a opção ativa indicada à tecnologia assistiva e compara os identificadores executados.

No exemplo 01 do Blazor Server, selecione um elemento e use Ctrl+K e Esc para conferir a preservação da seleção. Reabra a paleta, busque **Duplicar** e pressione Enter. Desfaça com Ctrl+Z e refaça pelo menu **Editar**. Desfaça pela paleta, refaça com Ctrl+Y e desfaça com Ctrl+Z. O total deve alternar entre 18 e 19 elementos e terminar em 18.

No Edge, o cenário passou em inglês e pt-BR. Os 726 testes do Designer passaram. A comparação com o commit de integração da R4B confirmou as mesmas 580 entradas do XML de documentação e o mesmo arquivo CSS isolado da biblioteca, byte a byte.
