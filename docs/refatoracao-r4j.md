# R4J · Criação de componentes, estrutura e menus contextuais

A R4J reduziu [ReportDesigner.razor.cs](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.cs) de 760 para 492 linhas. A montagem dos menus e a inserção foram separadas em arquivos parciais. A criação de elementos passou a uma classe interna independente do componente Razor.

| Área | Responsabilidade |
|---|---|
| [Caixa de ferramentas](../src/Blazor/Reporting.Designer.Blazor/Features/Creation/Toolbox) | Catálogo, atributos de criação, componentes externos e campos do sistema. |
| [DesignerElementFactory](../src/Blazor/Reporting.Designer.Blazor/Features/Creation/DesignerElementFactory.cs) | Criar instâncias a partir dos padrões do catálogo e da fonte configurada ou usar a fábrica registrada pelo componente externo. |
| [Inserção](../src/Blazor/Reporting.Designer.Blazor/Features/Creation/ReportDesigner.Insertion.cs) | Ajustar o elemento à banda ou à célula, registrar a inclusão no histórico e atualizar a seleção. |
| [Estrutura](../src/Blazor/Reporting.Designer.Blazor/Features/Outline) | Navegar pela árvore de bandas e elementos, alterar propriedades e remover itens. |
| [Menus contextuais](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/ContextMenus) | Identificar o alvo do clique direito e apresentar os comandos da página, banda ou seleção. |

O clique usa a banda ativa. Sem banda ativa, a inclusão comum procura o detalhe e os campos do sistema procuram primeiro o rodapé da página. O arraste usa a banda de destino. O [canvas](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/ReportDesigner.Gestures.cs) continua validando o local da soltura antes de solicitar a inserção.

Os namespaces e os nomes chamados pelo JavaScript foram preservados. A resolução de ícones continua compartilhada em [Icons](../src/Blazor/Reporting.Designer.Blazor/Icons).

## Verificação

1. Abrir um relatório em branco no Designer do Blazor Server. Arrastar o selo de vencimento para o detalhe e inserir um rótulo por clique.
2. Abrir **Estrutura**, selecionar o selo e conferir a seleção no canvas. Excluir pela árvore, desfazer com Ctrl+Z, refazer com Ctrl+Y e desfazer novamente.
3. Duplicar o selo pelo menu contextual e desfazer. Inserir um rótulo pelo menu da banda e desfazer. Pelo menu da página, alternar a grade e conferir o estado da barra de ferramentas.
4. Conferir o calendário padrão do selo. Para exercitar o SVG personalizado, usar temporariamente uma cópia de [IconCatalogTests.resx](../tests/Blazor/Reporting.Designer.Blazor.Tests/IconCatalogTests.resx) como `ExpiryBadgeElement.resx` no projeto do selo. Recompilar e conferir que a imagem carregada contém o SVG do recurso `ToolboxIcon`. Remover a cópia e recompilar o exemplo original antes de executar a suíte, que também verifica o ícone padrão.

Os fluxos foram verificados no Edge em inglês e pt-BR. A compilação Release do Designer terminou sem erros ou avisos. Os 742 testes passaram com o exemplo original, incluindo os novos testes de [inserção](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Creation/ComponentInsertionTests.cs) e [histórico da árvore](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Outline/OutlineHistoryTests.cs).
