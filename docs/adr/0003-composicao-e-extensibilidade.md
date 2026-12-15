# ADR 0003 · Composição do Designer e extensibilidade

**Aceito** · [R2](../refatoracao-r2a.md) · [R3](../refatoracao-r3a.md) · [R7](../refatoracao-r7.md)

## Contexto

Um novo componente não deve exigir que o integrador altere o Designer, o paginador e as telas de propriedades em paralelo. Uma classe base com todas as propriedades também tornaria conceitos específicos, como os pontos de uma linha, obrigatórios em famílias sem esse comportamento.

## Decisão

Manter o estado comum e as capacidades por família separados. A composição da página, o ciclo de vida da prévia e os comandos têm responsáveis diferentes. A interface lê descritores e usa os editores registrados. O modelo de edição precisa preservar o estado ao clonar, desfazer, copiar e reabrir. Um componente externo usa `ReportComponentElement.CreateVisual` para produzir seu desenho. `IElementContainer` informa a ordem de visita dos filhos e não substitui o registro do componente.

## Consequências

A organização física pode variar sem exigir novos namespaces públicos. A linha compartilha o cálculo dos pontos com a paginação. Ao alterar o contrato de extensão, validar a biblioteca e o segundo item dos templates em consumidor externo. Verificar autoria no Designer e no Code First, expressões, persistência, prévia e PDF. Os mapeamentos antigos ainda explícitos devem ser revistos por família quando sua semântica mudar.
