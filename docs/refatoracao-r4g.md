# R4G · Expressões, scripts e Monaco no Designer

A pasta [Features/Expressions](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions) reúne os editores usados na autoria de expressões e de funções do relatório. A organização acompanha o fluxo do usuário.

| Pasta | Responsabilidade |
|---|---|
| [Editor](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Editor) | Abrir o diálogo de expressões, validar a entrada e testar a expressão no contexto de um registro. |
| [Scripts](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Scripts) | Apresentar a guia Código e coordenar a edição dos módulos do relatório. |
| [Monaco](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Monaco) | Compartilhar o editor, as sugestões e a configuração do Monaco entre as duas interfaces. |

Os [testes](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Expressions) seguem a mesma divisão. Os 18 arquivos de produção e os quatro arquivos de testes mantiveram o conteúdo original. Os namespaces, a configuração do host, os caminhos dos recursos estáticos e as regras de execução dos scripts permanecem iguais.

## Como repetir a validação

1. No Designer do exemplo Blazor Server, abrir **28 · Order scripts**.
2. Abrir **Código**, aguardar o Monaco e clicar em **Validar código**. Conferir a mensagem **Sintaxe válida.**
3. Voltar a **Layout**, selecionar o campo de status da entrega e pressionar **F8**.
4. No editor de expressões, testar os três primeiros registros. A função `Code.ShippingStatus(Fields.Ordered, Fields.Available)` deve retornar, na ordem, `Ready`, `Partial` e `Backorder`. Esses textos vêm do script do exemplo.

O fluxo produziu os mesmos resultados no Edge antes e depois da mudança, em inglês e pt-BR. A compilação Release do Designer terminou sem erros ou avisos e os 737 testes passaram. A comparação dos 580 membros documentados e das regras de CSS isolado dos 40 componentes, normalizados os identificadores de escopo, confirmou a equivalência.
