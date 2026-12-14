# R4F · Canvas e gestos do Designer

A [área de trabalho](refatoracao-r4e.md) continua responsável pelas réguas e pela região central. A pasta [Features/Canvas](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas) reúne oito arquivos de produção. Os namespaces, os nomes dos métodos chamados pelo JavaScript e os caminhos dos recursos estáticos foram preservados.

| Parte | Responsabilidade |
|---|---|
| [BandCanvas](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor) | Desenhar a página, as bandas, as guias e os elementos editáveis. |
| [Integração do canvas](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor.cs) | Associar os nós criados pelo Blazor aos manipuladores de gestos. |
| [ReportDesigner.Gestures](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/ReportDesigner.Gestures.cs) e os quatro tipos de dados recebidos | Validar movimentos, redimensionamentos e inserções e registrar alterações no histórico. |

## Correção ao trocar de relatório

Ao abrir Vendas sobre o relatório em branco, a alça do cabeçalho do relatório podia manter o manipulador do cabeçalho da página. A altura visível durante o arraste divergiria da altura gravada no histórico.

A chave da banda agora acompanha a instância da banda. A chave do elemento inclui a instância e o estado de bloqueio. Cada renderização entrega ao JavaScript somente as referências recém-criadas. As filas são esvaziadas antes da primeira espera assíncrona, evitando reter referências de relatórios fechados.

## Validação

- A compilação Release do Designer terminou sem erros ou avisos. Os 737 testes do projeto passaram. Os [cinco novos testes](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Canvas/CanvasGestureTests.cs) cobrem troca de documento, bloqueio, rejeição de movimento em grupo, crescimento da banda com desfazer e inserção de campo.
- Os 580 membros do XML de documentação permaneceram iguais. As regras dos 40 arquivos de CSS isolado coincidiram por componente após normalizar os identificadores de escopo gerados.
- No Edge em inglês e pt-BR, abrir o exemplo 01, aumentar o cabeçalho do relatório e conferir que o cabeçalho da página continua com 8 mm. Desfazer deve restaurar os 40 mm originais e refazer deve reaplicar o aumento. Também foram exercitados inserção pela caixa de ferramentas, movimento, seleção com Shift, alinhamento à esquerda e zoom com Ctrl e roda do mouse.
- No exemplo 27, a alça do detalhe ficou oculta e soltar um rótulo na coluna reservada manteve a contagem de cinco elementos.
