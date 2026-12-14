# R4I · PropertyGrid e seleção múltipla

A pasta [Features/PropertyEditing](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing) reúne a grade de propriedades, o registro de editores e os componentes de autoria. O painel direito continua responsável por alternar entre Propriedades e Estrutura. Os comandos de alinhamento e as regras de geometria permanecem compartilhados com o canvas.

| Pasta | Responsabilidade |
|---|---|
| [Grid](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid) | Composição do PropertyGrid, descritores, metadados, listas, dicionários e editores de linhas e medidas do Tablix. |
| [Editors](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Editors) | Editores padrão de valores simples e compostos. |
| [Sections](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Sections) | Seções especializadas por componente. |
| [Search](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Search) | Busca e identificação de propriedades. |
| [Selection](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Selection) | Propriedades comuns e ações disponíveis para vários controles selecionados. |

Foram movidos 83 arquivos de produção e 19 de [testes](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/PropertyEditing) sem alterar o conteúdo. Dois arquivos `_Imports.razor` preservam os namespaces inferidos pelo Razor. Aplicações que registram [editores personalizados](property-grid-metadata-design.md) mantêm as mesmas referências e chamadas de registro.

## Como validar

1. No exemplo **01 · Vendas**, selecionar um rótulo no cabeçalho da página. Favoritar a coordenada X, filtrar por favoritas, ativar a ordenação alfabética e abrir o editor pelo botão **fx**.
2. Restaurar o filtro de todas as propriedades. Com Shift, selecionar outro rótulo. Alinhar à esquerda pelo painel e usar Ctrl+Z para restaurar as posições.
3. Em `/designer/property-editors`, verificar que apenas `ExpiresOn` usa o calendário externo. Alterar a data nativa de `StartsOn`, desfazer e refazer a alteração. Abrir o **fx** de `ExpiresOn`.

O fluxo de Vendas passou antes e depois da reorganização no Edge com painel de 300 px em inglês e pt-BR. O exemplo externo foi verificado nos dois idiomas após a mudança. O teste automatizado `ForProperty_ExternalCalendar_ChangesOnlyTheRegisteredDate` também verifica que o calendário só altera a propriedade registrada.

A compilação Release do Designer terminou sem avisos ou erros e os 739 testes passaram. Os 580 membros documentados permaneceram iguais. As regras de CSS isolado de 40 componentes coincidiram após normalizar os identificadores gerados e ignorar comentários.
