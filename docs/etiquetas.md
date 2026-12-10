# Edição e impressão de etiquetas

## Geometria da folha

A área útil é a largura do papel orientado menos as margens laterais. O motor subtrai os intervalos horizontais e divide a largura restante pelas colunas, na unidade interna do relatório. No modo de etiquetas, a altura de cada etiqueta e o intervalo vertical são explícitos. A próxima coluna começa novamente no topo, e a última linha pode ocupar todo o espaço disponível sem reservar um intervalo depois dela.

```mermaid
flowchart LR
    A[Designer ou Code First] --> B[Configuração de página]
    B --> C[Área de edição da banda]
    B --> D[Paginação dos registros]
    D --> E[Viewer e PDF]
```

## Autoria

Em **Configuração de página → Papel**, escolha a quantidade de colunas e o espaçamento horizontal. Ative a opção de etiquetas para informar a altura e o espaço entre linhas. A primeira coluna é a área de edição do detalhe. O sombreado indica as repetições ou o intervalo reservados para a impressão. Cabeçalho e rodapé de página ocupam a largura útil da folha.

A mesma geometria orienta inserções, arrastes, redimensionamentos, teclado e propriedades. Ao estreitar uma coluna ou reduzir a altura de uma etiqueta, os objetos existentes que ultrapassam os limites ficam sinalizados. Selecione-os para corrigir a posição ou o tamanho.

## Code First e arquivos

```csharp
.Page(page => page.A4().Portrait().Margins(12.5)
    .Columns(2, spacingMm: 5)
    .Labels(heightMm: 42, rowSpacingMm: 3))
```

A configuração vale também para uma coluna. O detalhe usa a altura da etiqueta para a impressão, inclusive quando um campo de texto cresce. Na saída visual, o conteúdo que ultrapassa o limite é recortado. Os formatos `.repx` e `.repjson` conservam as medidas. Na exportação para RDL, o passo vertical é representado como altura da banda e o exportador informa a perda da configuração específica de etiquetas.

## Verificação

No exemplo **27 · Inventory labels**, a etiqueta mede 90 × 42 mm, com 5 mm entre colunas e 3 mm entre linhas. Confira se o campo de número permanece dentro da primeira coluna enquanto é arrastado e se a sétima etiqueta inicia a segunda coluna no PDF. Relatórios sem configuração de etiquetas usam a altura habitual da banda de detalhe.
