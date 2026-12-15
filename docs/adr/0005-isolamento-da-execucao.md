# ADR 0005 · Isolamento da execução e dos adaptadores

**Aceito** · [Paginação](../refatoracao-r6b-r6d.md) · [Mapas, conectores e saídas](../refatoracao-r7.md)

## Contexto

Contagem e emissão podem divergir quando consultam estado mutável compartilhado. Drivers concretos também elevam as dependências mínimas de hosts que não os utilizam.

## Decisão

Uma sessão reúne o estado da paginação. A mudança de coluna ou página e a emissão de bandas têm regras próprias. Para mapas por nome, usar o catálogo da solicitação, o do paginador ou a captura do registro padrão, nessa ordem. Compartilhar a escolha nas passagens e nos sub-relatórios. O host seleciona mapas autorizados por cliente e registra os provedores de dados e exportadores necessários. O Viewer resolve a prévia e a criação do exportador PDF por contratos substituíveis.

## Consequências

Um catálogo explícito não procura nomes ausentes no registro global. Um contexto externo deve declarar `IClippingRenderingContext` quando o recorte for essencial. Verificar cancelamento, descarte, geometria, ordem, totais, duração e memória antes de mudar a paginação. A seleção geral do documento preparado pode ser materializada. Só contar com exportação incremental para implementações de `IPageReportExporter`.
