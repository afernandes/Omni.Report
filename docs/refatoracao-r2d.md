# R2D — Geometria e edição da seleção

A [R2C](refatoracao-r2c.md) centralizou o despacho dos comandos. Na R2D, o Designer passou a delegar o alinhamento, a distribuição, o ajuste de tamanho, a centralização e o deslocamento por setas.

## Responsabilidades

- [SelectionGeometry](../src/Blazor/Reporting.Designer.Blazor/Features/Selection/SelectionGeometry.cs) calcula posições e tamanhos com retângulos e unidades físicas, sem acesso ao estado do Designer, ao histórico ou ao navegador.
- [SelectionLayout](../src/Blazor/Reporting.Designer.Blazor/Features/Selection/SelectionLayout.cs) verifica a seleção inteira, consulta os limites de edição e agrupa as mudanças em um único comando. O painel usado isoladamente pode aplicar o comando sem histórico.
- [SelectionCommands](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/SelectionCommands.cs) consulta o relatório e o histórico ativos a cada operação. Os [vínculos dos comandos](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/DesignerCommandBindings.cs) escolhem a operação.
- [BandDesignArea](../src/Blazor/Reporting.Designer.Blazor/ViewModels/BandDesignArea.cs) continua definindo os limites de colunas e etiquetas. As setas deslocam 1 mm ou 10 mm com Shift, limitando cada item ao espaço disponível.

## Decisões de compatibilidade

Uma expressão em `Bounds` ou em uma subpropriedade impede a operação geométrica em toda a seleção. O mesmo vale para bloqueios do item ou de um ancestral. O primeiro item selecionado fornece as dimensões de referência. A distribuição ordena por posição, mantendo a associação entre cada resultado e seu elemento.

Duas diferenças anteriores foram mantidas para evitar deslocamentos inesperados nesta refatoração.

| Operação | Barra, menu e paleta | Painel de propriedades e `Arrange.Compute` |
|---|---|---|
| Centralização entre itens | Média dos centros individuais | Centro do retângulo envolvente |
| Distribuição | Espaçamento arredondado para a unidade física mais próxima | Divisão inteira em milésimos de polegada |

Quando o espaço livre não é divisível pelo número de intervalos, a diferença acumulada pode deslocar a última extremidade. Uma mudança futura pode fixar os extremos e distribuir o resíduo entre os intervalos. Essa decisão altera o resultado e deve ser avaliada separadamente.

## Validação

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [testes geométricos](../tests/Blazor/Reporting.Designer.Blazor.Tests/SelectionGeometryTests.cs) verificam os dois eixos, a ordem, a centralização e o arredondamento. Os [testes de edição](../tests/Blazor/Reporting.Designer.Blazor.Tests/SelectionLayoutTests.cs) verificam limites de etiquetas, tamanhos, bloqueios, expressões e histórico.

No exemplo 01, selecione o primeiro rótulo do cabeçalho de página e pressione Ctrl+A. Com os cinco componentes selecionados, alinhe à esquerda, iguale largura e altura e use Shift+Seta direita. Desfaça cada ação com um único Ctrl+Z e confira as quatro coordenadas de todos os itens após cada restauração.

## Continuação

A [R2E](refatoracao-r2e.md) isolou a coordenação de exportação e impressão por instância do Designer.
