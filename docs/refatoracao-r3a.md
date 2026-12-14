# R3A — Estado comum e contratos de edição de elementos

A [R2E](refatoracao-r2e.md) encerrou a separação dos fluxos principais do Designer. A R3A trata do estado compartilhado pelos elementos. A API pública de `ElementViewModel` continua sendo a entrada para o canvas, a grade de propriedades e as extensões.

## Responsabilidades

| Unidade | Responsabilidade |
|---|---|
| [ElementCommonState](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/ElementCommonState.cs) | Nome, retângulo, visibilidade, seleção e bloqueio. A cópia mantém o bloqueio e começa sem seleção. |
| [IElementPosition](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/IElementPosition.cs) | Permite ao comando de movimento alterar somente X e Y. |
| [IElementSize](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/IElementSize.cs) | Permite ao comando de redimensionamento alterar somente largura e altura. |
| [ElementBindings](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/ElementBindings.cs) | Armazena expressões, consulta conflitos entre caminhos e materializa o dicionário imutável do relatório. |
| [ElementAppearance](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/ElementAppearance.cs) | Converte estilos, preserva herança ao carregar e salvar e copia as regras condicionais. |
| [ElementNavigation](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/ElementNavigation.cs) | Marcadores, mapa do documento, visibilidade inicial, ações e parâmetros de detalhamento. |

Cada elemento possui seu próprio estado. Alterações são encaminhadas pelo evento `Changed` já utilizado pelo Designer. Os comandos continuam aceitando o mesmo objeto público e mantêm referências ao estado de edição ao longo do histórico.

### Limites entre famílias

O retângulo é a área ocupada no canvas. A direção de uma linha permanece na família de linhas. O crescimento e o encolhimento de caixas de texto continuam sendo mapeados por `TextBoxFacet`. Componentes externos conservam o tipo original e seu estilo ao passar pelo editor. A R3A não altera o esquema REPX ou REPJSON, o catálogo do host ou as regras de paginação.

### Verificação

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [testes de estado comum](../tests/Blazor/Reporting.Designer.Blazor.Tests/ElementCommonStateTests.cs) cobrem as famílias internas, cópia de ações, expressões e notificações, recarga de metadados e o histórico de posição e tamanho de um componente externo.

Para comparar os templates, gere uma biblioteca com `omni-report-componentlib` e adicione outro elemento com `omni-report-component`. Registre ambos no mesmo catálogo. Crie o relatório pelo Code First, altere a posição e vincule `Visible` no segundo componente pelo modelo do Designer. Reabra cada formato e compare os tipos, expressões e textos da saída paginada e do PDF.

A verificação local comparou o commit `8e4b335` com a extração. Os 19 casos de caracterização passaram antes e depois. As 353 assinaturas públicas declaradas em `ElementViewModel` e os textos e pixels dos PDFs coincidiram. A biblioteca gerada usou referência ao projeto Code First local para exercitar a revisão em desenvolvimento. No Edge, o exemplo 01 permitiu distribuir, alinhar, igualar tamanho, mover a seleção e desfazer cada operação.

### Correção da cópia de fontes

O teste de copiar e colar reproduziu a perda da fonte herdada. A [correção anterior à R3B](refatoracao-r3b.md) preserva a distinção entre a fonte herdada e uma escolha explícita de Arial 10.
