# R4H · Fontes de dados, parâmetros e variáveis

A [guia Dados](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/LeftPanel.razor) continua responsável pela navegação e pela busca. A pasta [Features/Data](../src/Blazor/Reporting.Designer.Blazor/Features/Data) reúne os grupos da guia e os tipos de campo compartilhados.

| Pasta | Responsabilidade |
|---|---|
| [Sources](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources) | Árvore, campos, cálculos, relações entre fontes e conversão das definições do relatório. |
| [Sources/Editor](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor) | Editor de fonte, exploração do esquema e vínculo de parâmetros SQL. |
| [Sources/Connections](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Connections) | Contratos de conexão, descoberta de esquema, prévia e resolução de segredos. Os provedores continuam no projeto DataConnect. |
| [Parameters](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Parameters) | Lista, edição, solicitação de valores, conversão e histórico dos parâmetros do relatório. |
| [Variables](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Variables) | Edição de variáveis do relatório e modelo de variáveis de grupo. |

Foram movidos 58 arquivos de produção e cinco arquivos de testes, preservando o conteúdo. O arquivo que declarava somente o enum `DesignerFieldType` passou de `DataSourceCatalog.cs` para `DesignerFieldType.cs`. Os namespaces e os contratos públicos permanecem iguais.

Os [testes de dados](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Data) seguem a mesma divisão. O teste de persistência compartilhado por parâmetros e variáveis fica na raiz. Dois novos testes da lista de variáveis verificam a edição isolada e a identificação do item removido após a filtragem.

## Verificação

No exemplo **01 · Vendas**, abrir **Dados** e repetir o fluxo em inglês e pt-BR.

1. Conferir uma fonte, seis campos e dois parâmetros. Buscar `PrecoUnitario` e confirmar que apenas esse campo aparece. Limpar a busca.
2. Abrir o editor da fonte e conferir o nome `Vendas`. Fechar, editar o texto de apresentação de `DataInicio`, aplicar e reabrir o parâmetro para conferir a alteração.
3. Adicionar a variável `Gross`, escolher o escopo por registro e preencher `Fields.Total`. Buscar pelo nome, conferir o escopo e a expressão e remover a variável.

O fluxo passou no Edge antes e depois da mudança. O build Release do Designer terminou sem erros ou avisos. Passaram 739 testes do Designer e 25 do DataConnect. A comparação dos 580 membros do XML de documentação e das regras de CSS isolado de 40 componentes preservou os resultados após normalizar os identificadores gerados e ignorar comentários.
