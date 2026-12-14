# R2C — Comandos do Designer

A [R2B](refatoracao-r2b.md) isolou o gerenciamento de documentos. A R2C retirou de `ReportDesigner.RunCommandAsync` a decisão de qual operação executar para cada identificador. Cada instância do Designer monta seus próprios comandos.

## Responsabilidades

- [DesignerCommandCatalog](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/DesignerCommandCatalog.cs) descreve títulos, atalhos, menus e identificadores. A lista varia com os exportadores e a biblioteca do host.
- [DesignerCommandBindings](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/DesignerCommandBindings.cs) associa identificadores a ações síncronas e assíncronas. A seleção e o histórico são consultados no momento da execução para acompanhar a aba ativa.
- [DesignerCommandService](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/DesignerCommandService.cs) verifica os vínculos ao montar o catálogo. Uma ação interna sem implementação falha com o identificador correspondente. O serviço consulta a disponibilidade ao apresentar o comando e novamente antes de executá-lo.
- [ReportDesigner.Commands](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/ReportDesigner.Commands.cs) conecta as ações aos serviços de documentos, à prévia e aos controles da interface. A paleta continua responsável pelo foco e pela navegação até uma propriedade.

## Como acrescentar um comando

Para um comando interno, declare os metadados no catálogo, associe o mesmo identificador com `Bind` ou `BindAsync` e registre a regra de disponibilidade em `Reason`. Encaminhe as novas entradas da interface ao mesmo comando. Para uma ação da aplicação, registre [IDesignerAction](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/IDesignerAction.cs) na injeção de dependências. Uma edição retornada por `CreateCommand` entra no histórico da aba ativa.

Ações com alvo próprio, como editar uma propriedade específica ou agrupar uma banda, conservam esse contexto. A navegação por setas, a entrada de texto e o fechamento de diálogos permanecem sob responsabilidade da interface.

## Verificação

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [testes de roteamento](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Commands/DesignerCommandRoutingTests.cs) cobrem vínculo ausente, início de exportação após a exibição do comando, colagem com histórico, posição por expressão e persistência da grade.

No Edge com o exemplo 01, duplique um elemento pelo menu de contexto. Desfaça pelo teclado, refaça pela barra, desfaça pela paleta, refaça por Editar e desfaça pela barra. A quantidade de elementos deve alternar entre 18 e 19.

Em uma janela de 393 × 852 px, escolha 100% e depois ajuste à largura. No exemplo testado, o zoom passou para 49%. Insira um rótulo pela paleta e use os botões móveis para desfazer, refazer e desfazer. Confira o retorno à contagem inicial.

## Continuação

A [R2D](refatoracao-r2d.md) extraiu a geometria da seleção e a aplicação das alterações ao histórico.
