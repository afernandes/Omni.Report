# Omni.Report — Roadmap ativo

Base da revisão de 16/12/2026 — [main após a P1.2](https://github.com/afernandes/Omni.Report/commit/7e3a513ad9ca914cf35ab396504f4c9058deae64). O [histórico até a R10](docs/roadmap-historico.md) conserva a avaliação original, a numeração antiga e as evidências da época.

## P0 · Estabilização e distribuição

| Ordem | Entrega | Estado e critério de conclusão |
|---|---|---|
| P0.1A | Consolidar o planejamento | Concluída. Histórico separado, decisões e prioridades reunidas nesta página. |
| P0.1B | Revisar a distribuição | Validada localmente. Consumidores isolados restauram o conjunto completo, incluindo Android, sem referências a projetos. |
| P0.1C | Preparar a versão 0.2.0 | [Pacotes locais e verificação](docs/distribuicao-0.2.0.md), [notas](CHANGELOG.md) e templates na mesma versão. |
| P0.1D | Publicar a versão | **Aguarda aprovação separada.** Confirmar os checks do commit escolhido, gerar os artefatos desse commit, publicar, validar instalação pelos feeds públicos e atualizar a Wiki. |
| P0.2 | [Fidelidade visual e impressão](docs/fidelidade-visual-p0-2.md) | Comparação local dos quatro destinos e testes de impressão virtual. Verificação adicionada ao CI do Windows. Homologação física por equipamento em aberto. |

## Fila de produto

A ordem abaixo orienta o desenvolvimento após a estabilização. A coluna de prioridade indica a frente de produto. As entregas são propostas, sujeitas à aprovação de cada escopo.

| Ordem | Item | Critério de aceite |
|---|---|---|
| 1 | P1.1 · [Editor visual do Tablix](docs/plano-p1-1-tablix.md) | A.1, A.2, B.1, B.2, B.2.1, B.3, B.4, C, D e E implementadas. [Edição de células e estrutura](docs/designer.md#editar-células-do-tablix), com fonte, repetição por registro, inserção, exclusão, larguras, distribuição, mesclagem segura e [alturas individuais](docs/designer.md#altura-das-linhas). [Formatação por célula](docs/designer.md#formatar-células-do-tablix) com bordas compartilhadas e expressões. [Dados da matriz](docs/designer.md#configurar-os-dados-da-matriz) com grupos, medidas, totais e amostra por mestre. [Produtividade](docs/designer.md#arrastar-campos-e-copiar-intervalos-no-tablix) com arraste de campos, cópia de intervalos, ações contextuais, teclado e toque. |
| 2 | P1.2 · [ReportViewer](docs/plano-p1-2-reportviewer.md) | A a E implementadas — [pesquisa global, destaque e retorno à origem](docs/pesquisa-reportviewer.md), [mapa de seções e grupos](docs/mapa-secoes-reportviewer.md) e [miniaturas sob demanda](docs/miniaturas-reportviewer.md). [CanvasViewer](samples/Reporting.Samples.CanvasViewer/README.md) com abertura e gravação de `.repdoc`, impressão e PDF sem repetir o desenho. |
| 3 | P1.3 · [Texto formatado](docs/plano-p1-3-texto-formatado.md) | A a G.2 integradas na [P1.3](https://github.com/afernandes/Omni.Report/pull/359). [Exemplos de autoria](docs/exemplos-texto-formatado.md) e [medições](docs/benchmarks.md#texto-formatado). [G.3A a G.3D](docs/plano-p1-3g3-repdoc.md#homologação-local-da-g3d) concluídas localmente. Publicação NuGet sujeita a aprovação separada. |
| 4 | P1.4 · Assistente de criação | Gerar definições editáveis de listagem, grupo, mestre e detalhe, matriz, etiquetas e comprovante. Aceitar modelos do host. |
| 5 | P1.5 · Dados no Designer | Usar os provedores extensíveis para configurar JSON, XML, REST e arquivos, com prévia, descoberta de tipos e autorização no host. |
| 6 | P2.2 · Excel | Separar layout e dados, validar tipos, filtros, cabeçalhos congelados e abas por grupo. |
| 7 | P2.1 · Leitura incremental | Ampliar o caminho sequencial para grupos ordenados e outras saídas. Medir memória, cancelamento e primeira página de mil a um milhão de registros. |
| 8 | P2.5 · REST paginado | Testar página, deslocamento, cursor e próxima URL com limites, cancelamento e autorização por destino. |
| 9 | P3.1 · Formatação condicional | Criar regras visuais com as expressões existentes e desfazê-las sem perder propriedades. |
| 10 | P3.2 · Estilos reutilizáveis | Aplicar estilos e temas por empresa com precedência previsível entre herança e configuração local. |
| 11 | P3.3 · Marca-d’água B e rotação | Selecionar páginas e conteúdo dinâmico. Tratar a rotação de outros elementos como escopo independente. |
| 12 | P2.3 · PDF corporativo | Avaliar bibliotecas e licenças. Validar separadamente metadados, criptografia, PDF/A, assinatura e acessibilidade. |
| 13 | P2.4 · Cache de páginas | Reutilizar documentos com invalidação por dados, definição, parâmetros e recursos. Testar isolamento por empresa e permissões. |
| 14 | P3.4 · Códigos 2D | Validar leitura de DataMatrix, PDF417 e Aztec em etiquetas. |
| 15 | P3.5 · Modelos | Registrar modelos reutilizáveis no host e abrir o resultado no Designer. |
| 16 | P3.6 · Consultas visuais | Compor consultas parametrizadas com acesso restrito pelo host. |
| 17 | P3.7 · Depuração Lua | Integrar DAP por sessão autorizada, com pontos de parada, inspeção e encerramento. |

### Continuação da P1.3

| Etapa | Prioridade e escopo |
|---|---|
| C | Implementada. [Autoria fluente no Code First e Canvas](docs/plano-p1-3-texto-formatado.md#autoria-fluente), pacote nativo, RDL e reabertura entre processos. |
| D | Implementada. [Editor visual de caixas de texto](docs/designer.md#texto-formatado), campos inteiros, histórico e integração com Propriedades. |
| E | Implementada. [Expressões de estilo, ações e navegação por trecho](docs/designer.md#expressões-e-ações-por-trecho) no Designer, Code First e Viewer. |
| F | Implementada. [Fidelidade por saída](docs/plano-p1-3-texto-formatado.md#fidelidade-por-saída), busca entre estilos, seleção e continuidade de impressão. |
| G | Implementada. Exemplos 32 a 34, tutorial e medições de 1 mil a 100 mil registros. |
| G.1 e G.2 | Implementadas. [Reutilização de fontes e estilos no Excel e na paginação](docs/benchmarks.md#otimizações-g1-e-g2), com comparativo antes e depois. |
| G.3 | [Plano e medições](docs/plano-p1-3g3-repdoc.md). A a D implementadas com [REPDOC v3](docs/plano-documento-canvas.md) como formato único. [Viewer com leitura indexada](samples/Reporting.Samples.CanvasViewer/README.md). [Distribuição](docs/refatoracao-r10f.md) e [desempenho](docs/benchmarks.md#repdoc-v3) validados localmente. |
| H | Importação de HTML simples com lista explícita de tags e estilos, conversão para o modelo nativo e diagnóstico de perdas. |
| I | Imagens em linha com recursos incorporados, limites, texto alternativo e paginação. |
| J | Avaliar Markdown como entrada opcional. Analisar RTF separadamente conforme a demanda. |

**HTML avançado · estudo adiado.** A decisão de criar um componente que interprete documentos HTML e CSS depende de uma [avaliação específica](docs/plano-p1-3-texto-formatado.md#html-avançado). Incluir uma fila de impressão executada por um serviço Windows sem sessão interativa. Nenhum mecanismo de navegador foi escolhido.

## P3 · Produtividade

Além da fila acima, manter para planejamento a [marca-d’água C](docs/plano-marca-dagua-p5.md), diagnósticos de layout antes da impressão, template de aplicação e exemplo completo de Hosting.AspNetCore. Os templates atuais atendem à criação de bibliotecas e componentes.

## P4 · Estudos sob demanda

- Manter uma página de design por definição. Estudar várias páginas de design, dados compartilhados e mais regiões de detalhe somente diante de casos concretos. Uma definição já pode produzir muitas páginas físicas.
- Avaliar Oracle, novos formatos de saída, RTL, metadados de datasets compartilhados e interoperabilidade RDL conforme a necessidade. Para RDL, exigir exemplos de leitura, escrita e diagnóstico de perdas.
- Tratar agendamento, servidor de relatórios e dashboards como módulos opcionais. Avaliar novos provedores de script após estabilizar Lua.

## Critérios transversais

- Manter paridade entre Designer e Code First e incluir Canvas quando a capacidade pertence ao desenho. Usar nomes consistentes, `fx` e diagnósticos de fase nas propriedades de autoria.
- Validar persistência e reabertura, teclado, acessibilidade, telas estreitas e localização em inglês e pt-BR. Usar código e testes em inglês e documentação em português.
- Preservar a independência dos pacotes. As mudanças na tradução RDL e nas funções escalares devem acompanhar casos concretos com testes.

## Entregas integradas

| Ciclo | Resultado | PRs |
|---|---|---|
| R0–R2 | Auditoria, interações, sessões, documentos e comandos | [336](https://github.com/afernandes/Omni.Report/pull/336) |
| R3 | Estado, tipografia e geometria de linhas | [340](https://github.com/afernandes/Omni.Report/pull/340) |
| R4 | Organização do Designer por funcionalidade | [341](https://github.com/afernandes/Omni.Report/pull/341), [342](https://github.com/afernandes/Omni.Report/pull/342), [343](https://github.com/afernandes/Omni.Report/pull/343), [344](https://github.com/afernandes/Omni.Report/pull/344), [345](https://github.com/afernandes/Omni.Report/pull/345), [346](https://github.com/afernandes/Omni.Report/pull/346) |
| R5–R7 | Formato nativo, paginação e extensibilidade | [347](https://github.com/afernandes/Omni.Report/pull/347), [348](https://github.com/afernandes/Omni.Report/pull/348), [349](https://github.com/afernandes/Omni.Report/pull/349) |
| R8–R9 | Qualidade e [inventário arquitetural](docs/inventario-arquitetural-r9.md) | [350](https://github.com/afernandes/Omni.Report/pull/350) |
| R10A–D e R10F | Drawing, Canvas, Document, adaptadores e [validação da distribuição](docs/refatoracao-r10f.md) | [351](https://github.com/afernandes/Omni.Report/pull/351), [352](https://github.com/afernandes/Omni.Report/pull/352), [353](https://github.com/afernandes/Omni.Report/pull/353), [354](https://github.com/afernandes/Omni.Report/pull/354) |
| P0.1A–C e P0.2 | Preparação da 0.2.0 e fidelidade de saída | [355](https://github.com/afernandes/Omni.Report/pull/355), [356](https://github.com/afernandes/Omni.Report/pull/356) |
| P1.1 e P1.2 | Tablix e ReportViewer | [357](https://github.com/afernandes/Omni.Report/pull/357), [358](https://github.com/afernandes/Omni.Report/pull/358) |

A R10E foi cancelada. O Minimal permanece focado no desenho direto e fluente. A localização, o editor de cores E1–E4, o teste de expressões por registro, o ajuste de zoom, a navegação por seção e a marca-d’água A já têm implementação. O [changelog](CHANGELOG.md) registra as entregas por versão.
