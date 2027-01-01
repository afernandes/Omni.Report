# Omni.Report — Roadmap ativo

Revisão da fila após a [P2.4A](https://github.com/afernandes/Omni.Report/pull/387) e os [formulários pré-impressos](https://github.com/afernandes/Omni.Report/pull/388). O [histórico até a R10](docs/roadmap-historico.md) conserva a avaliação original, a numeração antiga e as evidências da época.

## P0 · Estabilização e distribuição

| Ordem | Entrega | Estado e critério de conclusão |
|---|---|---|
| P0.1A | Consolidar o planejamento | Concluída. Histórico separado, decisões e prioridades reunidas nesta página. |
| P0.1B | Revisar a distribuição | Validada localmente e na CI do PR #386, com 49 pacotes. Consumidores isolados restauram o conjunto completo, incluindo Android, sem referências a projetos. |
| P0.1C | Preparar a versão 0.2.0 | [Pacotes locais e verificação](docs/distribuicao-0.2.0.md), [notas](CHANGELOG.md) e templates na mesma versão. |
| P0.1D | Publicar a versão | **Aguarda aprovação separada.** Revisar as notas da versão, incluindo as entregas até a P3.6E.4 e a correção da referência ao REPDOC v1 para v4. Confirmar os checks do commit escolhido, gerar os artefatos desse commit, publicar, validar instalação pelos feeds públicos e atualizar a Wiki. |
| P0.2 | [Fidelidade visual e impressão](docs/fidelidade-visual-p0-2.md) | Comparação local dos quatro destinos e testes de impressão virtual. Verificação adicionada ao CI do Windows. Homologação física por equipamento em aberto. |
| P0.3A | [Diagnóstico de contêineres](docs/diagnosticos-imagens-p0-3.md) | Integrada no PR #375. Limites locais, rotação, expressões, crescimento, navegação e correção no Designer. |
| P0.3B | [Imagens no PDF](docs/diagnosticos-imagens-p0-3.md) | Integrada no PR #375. Qualidade JPEG e limite de resolução opcionais na exportação integral e indexada. |

## Produto já integrado

| Ordem | Item | Critério de aceite |
|---|---|---|
| 1 | P1.1 · [Editor visual do Tablix](docs/plano-p1-1-tablix.md) | A.1, A.2, B.1, B.2, B.2.1, B.3, B.4, C, D e E implementadas. [Edição de células e estrutura](docs/designer.md#editar-células-do-tablix), com fonte, repetição por registro, inserção, exclusão, larguras, distribuição, mesclagem segura e [alturas individuais](docs/designer.md#altura-das-linhas). [Formatação por célula](docs/designer.md#formatar-células-do-tablix) com bordas compartilhadas e expressões. [Dados da matriz](docs/designer.md#configurar-os-dados-da-matriz) com grupos, medidas, totais e amostra por mestre. [Produtividade](docs/designer.md#arrastar-campos-e-copiar-intervalos-no-tablix) com arraste de campos, cópia de intervalos, ações contextuais, teclado e toque. |
| 2 | P1.2 · [ReportViewer](docs/plano-p1-2-reportviewer.md) | A a E implementadas — [pesquisa global, destaque e retorno à origem](docs/pesquisa-reportviewer.md), [mapa de seções e grupos](docs/mapa-secoes-reportviewer.md) e [miniaturas sob demanda](docs/miniaturas-reportviewer.md). [CanvasViewer](samples/Reporting.Samples.CanvasViewer/README.md) com abertura e gravação de `.repdoc`, impressão e PDF sem repetir o desenho. |
| 3 | P1.3 · [Texto formatado](docs/plano-p1-3-texto-formatado.md) | A a G.2 integradas na [P1.3](https://github.com/afernandes/Omni.Report/pull/359). [Exemplos de autoria](docs/exemplos-texto-formatado.md) e [medições](docs/benchmarks.md#texto-formatado). [G.3A a G.3D](docs/plano-p1-3g3-repdoc.md#homologação-local-da-g3d) integradas no [PR #360](https://github.com/afernandes/Omni.Report/pull/360). Publicação NuGet sujeita a aprovação separada. |

## P2.1A · PDF incremental integrado no PR #361

- **P2.1A.1** · [Medição de 100 mil pedidos](docs/benchmarks.md#pdf-incremental-por-página). O pico gerenciado caiu de 216,81 para 17,75 MiB. O tempo passou de 10,398 para 15,874 s.
- **P2.1A.2** · [PDF por página](src/Output/Reporting.Output.Pdf/SkiaPdfExporter.cs) com duas leituras da seleção. Validados documento completo, intervalo, fontes, navegação, recortes, cancelamento, arquivo danificado, bobina e consumidor independente.

## P2.1B · Saída do ReportViewer integrada no PR #361

- **B.1 e B.2** · [Medição e entrega por fluxo](docs/saida-reportviewer.md). O Viewer usa arquivo temporário no servidor e `DotNetStreamReference` para baixar e imprimir.
- **B.3 e B.4** · Progresso do PDF, cancelamento, descarte, `OnExportStream` para entrega própria e preservação de `OnExported`.
- **B.5** · Chrome, 100 mil pedidos, 2.273 páginas, intervalo de 132 pedidos e abertura da prévia nativa. Sem impressão física.

## P1.5 · Fontes de dados integradas no PR #363

Etapas A.1 a F concluídas no [plano de integração](docs/plano-p1-5-fontes-de-dados.md). O [catálogo](docs/fontes-catalogo.md) atende o Designer e o Code First com fontes da aplicação, JSON, [CSV](docs/importacao-csv.md), [XML e NF-e](docs/importacao-xml.md) e [HTTP](docs/servicos-http.md). A [validação integrada](docs/validacao-fontes.md) inclui um provedor externo e medições de 100 mil registros.

## P3.1A a P3.1C e P3.2A a P3.2D · Estilos e regras

A [base compartilhada de estilos](docs/estilos-e-formatacao-condicional.md) cobre A.1 a A.5. O Designer e o Code First preservam alterações parciais, herança e restauração de padrões nos formatos nativos. A paginação detecta ciclos antes de processar os dados.

A P3.1B inclui o [editor de regras](docs/estilos-e-formatacao-condicional.md#editor-de-regras), a prévia por ocorrência, a ordenação, a ativação e a parada condicional. A [P3.1C](docs/estilos-e-formatacao-condicional.md#regras-em-bandas-e-células) cobre bandas, componentes compatíveis, comparação visual, valores de matriz, subtotais, totais e diagnóstico da regra vencedora por propriedade.

A [P3.2B](docs/estilos-e-formatacao-condicional.md#gerenciador-de-estilos) inclui busca, amostras, criação pela seleção, edição de herança, referências diretas e indiretas, substituição e exclusão com preservação da aparência. O Designer aplica cada sessão como uma ação no histórico e compartilha as operações com o Code First.

A [P3.2C](docs/estilos-e-formatacao-condicional.md#temas-por-empresa) oferece catálogo versionado por empresa, prévia no Designer, intercâmbio JSON de estilos e isolamento do cache por catálogo, versão e definição. O exemplo 17 demonstra a troca de versões sem alterar o modelo.

A [P3.2D](docs/estilos-e-formatacao-condicional.md#exemplo-35--contas-a-receber) cobre o exemplo 35, reprodução GDI em memória, SVG, PDF, Excel, formatos nativos, diagnósticos de perda em RDL e medições com até um milhão de registros. A impressão física depende da homologação do equipamento.

## P3.3B e R.1 a R.6F · Marca-d’água e rotação integradas

[P3.3 · Marca-d’água B e rotação](docs/plano-p33-marca-dagua.md). B.1 a B.5 concluídas com o [exemplo 26](docs/marca-dagua.md#exemplo-26-em-cinco-folhas) e [medições até um milhão de registros](docs/benchmarks.md#marcas-por-página). [Rotação de texto](docs/rotacao-de-texto.md) R.1 a R.6C implementadas com o [exemplo 36](docs/rotacao-de-texto.md#exemplo-36--etiquetas-rotacionadas) e [ângulos livres](docs/rotacao-de-texto.md#texto-inclinado). [Exemplo 36B](docs/rotacao-de-texto.md#texto-formatado) com Rich Text em quartos de volta. R.6D implementada com [imagens e códigos no exemplo 36C](docs/rotacao-de-imagens-e-codigos.md). R.6E implementada com [manipulador e extensão do selo de vencimento](docs/manipulador-de-rotacao.md). R.6F.1 a R.6F.5 implementadas com [contêineres aninhados, edição de grupos e reprodução do REPDOC v3](docs/rotacao-de-conteineres.md). [Exemplo 36D](docs/rotacao-de-conteineres.md#exemplo-36d--etiquetas-agrupadas) com validação de códigos, impressão virtual e desempenho.

## Próximas entregas propostas para aprovação

### Homologações e preparação da versão em paralelo

- **P0.2 e P3.4** · Validar em impressoras e leitores reais do PDV. Usar a [folha de calibração 44](docs/plano-p3-3c-formularios.md#44--calibração-física) a 100% e a nota 43 em papel branco e pré-impresso. Conferir dimensões, recorte, margens e leitura das etiquetas nas quatro orientações. Registrar equipamento, mídia, DPI e resultado.
- **P2.3C e D** · Completar a homologação externa de assinatura e proteção em leitores independentes e no serviço Windows instalado. Decidir separadamente a distribuição dos módulos experimentais.
- **P0.1C e D** · Atualizar o changelog e a matriz de pacotes antes de selecionar o commit da versão. A publicação NuGet exige aprovação separada.

### Fila de desenvolvimento

| Ordem | Item | Primeiro resultado esperado |
|---|---|---|
| 1 | P3.8 · Consultas visuais | Permitir escolher campos, filtros parametrizados e ordenação nas fontes autorizadas pelo host. Apresentar amostra limitada e reproduzir a consulta no Code First. |
| 2 | [P3.6F · Globalização avançada](docs/plano-p3-6-globalizacao.md) | Começar por pseudolocalização e comparação visual para detectar cortes. Planejar pluralização, layout regional, XLIFF, escrita bidirecional e tradução assistida conforme a demanda. |
| 3 | P3.7 · Depuração Lua | Integrar DAP por sessão autorizada, com pontos de parada, inspeção limitada e encerramento garantido. |

A P3.8 aproveita as fontes da P1.5 e reduz a necessidade de preparar uma consulta diferente no aplicativo para cada relatório. Começar com uma fonte autorizada pelo host e validar a mesma seleção, os mesmos filtros e a mesma ordenação no Designer e no Code First. Manter o acesso aos dados e os limites de execução sob controle do host.

### P2.4 · Reuso entre execuções em espera

[P2.4A concluída](docs/desempenho-cache-documentos.md). Manter B–F fora da fila ativa. Na emissão única não há segunda consulta a evitar. O Viewer continua usando o documento aberto e o aplicativo pode salvar e reabrir um REPDOC explicitamente. Nenhuma retenção automática entre execuções.

Retomar somente com demanda observada por revisões equivalentes, autorizadas e válidas. Exigir ganho líquido sobre o fluxo usado pelo cliente, incluindo custos de retenção, invalidação e coordenação. O [plano de arquitetura](docs/plano-p2-4-cache-documentos.md) reserva a implementação para uma extensão independente, sem referência obrigatória do motor, da interface ou dos exportadores.

### Entregas recentes na main

| PR | Item | Alcance e pendências |
|---|---|---|
| #388 | [P3.3C · Formulários e marcas reutilizáveis](docs/plano-p3-3c-formularios.md) | C.1 a C.5 concluídas com REPDOC v5 condicional, autoria visual, expressões por página, impressão por operação e PDF com omissão opcional do formulário. Exemplos 43 e 44, testes de fidelidade, consumidores mínimos e benchmarks de até 1.000 páginas concluídos. Calibração física por equipamento. C.6 a C.8 sob aprovação separada. |
| #378 e #380 | [P3.4 · Códigos 2D](docs/plano-p3-4-codigos-2d.md) | A a D implementadas. Data Matrix no Designer, Code First e Canvas, com teste por registro e análise de impressão por DPI. [P3.4E · GS1 e Digital Link](docs/plano-p3-4e-gs1.md) com E.1 a E.5 implementadas, incluindo [GS1 DataMatrix, GS1-128 e Digital Link](docs/gs1-validacao.md). [Exemplos 37 a 39 e medições](docs/gs1-etiquetas.md) até 100 mil etiquetas. Homologação física pendente. [P3.4F · PDF417](docs/plano-p3-4f-pdf417.md) com F.1 a F.5 implementadas. [Exemplo 40, verificação de leitura e medições](docs/pdf417.md) até 100 mil volumes. |
| #381–383 | [P2.3 · PDF corporativo](docs/plano-p2-3-pdf-corporativo.md) | A e B integradas no PR #381. [Assinatura C.1–C.5](docs/assinatura-pdf.md) integrada no PR #382, com homologação e distribuição pendentes. [D.1 · Opções por arquivo](docs/pdf-corporativo.md) integrada no PR #383 e validada no navegador. [D.2 · Proteção e permissões](docs/protecao-pdf.md) integrada no PR #383, em avaliação controlada. [D.3](docs/plano-p2-3d-protecao-pdf.md) integrada no PR #383, com homologação pelo gerenciador de serviços Windows pendente. [D.4 · Interface de proteção](docs/protecao-pdf.md#habilitar-o-diálogo) integrada no PR #383. [D.5 · Benchmarks e aceite local](docs/aceite-protecao-pdf.md) com 100 mil registros. Homologação externa em Acrobat Reader independente, leitores do PDV e serviço Windows instalado ainda pendente. Acessibilidade segue separada. |
| #386 | [P3.6 · Globalização do conteúdo](docs/plano-p3-6-globalizacao.md) | [A a E.4](docs/globalizacao.md) implementadas. Editor, prévia por idioma, Tr(), Lua e funções registradas em C#. Exemplos 41 e 42. Intercâmbio JSON e Excel v1 com revisão e histórico. Viewer com idioma por execução e saídas localizadas. [RDL opcional](docs/rdl-import.md) e metadados de idioma no REPDOC. [Desempenho e isolamento](docs/desempenho-globalizacao.md) validados até 1 milhão de linhas em execução individual e com quatro execuções simultâneas de 2 mil linhas. Etapa F planejada. |

### Evidências para a priorização

- **P2.1D · referência v3.** O [benchmark do 36D](docs/rotacao-de-conteineres.md#desempenho-do-exemplo-36d) repetiu uma página preparada mil vezes. O arquivo de 10,42 MiB expande para 510,63 MiB, acima dos [256 MiB padrão](src/Reporting.Document/Serialization/Package/RepDocLimits.cs). A exportação indexada teve pico gerenciado de 17,10 MiB e alocou 4,98 GB ao longo da execução.
- **P2.1D · D.1 a D.5 integradas no PR #376.** [Contrato e validação integrada](docs/plano-documento-canvas.md#validação-integrada-do-v4), [cache de conteúdo](docs/plano-documento-canvas.md#pdf-indexado-na-p21d4) e [cargas distintas](docs/plano-documento-canvas.md#cargas-realistas-da-p21d5). O lote de 4.000 etiquetas ocupou 5.350.074 bytes. Os 8.000 lotes vetoriais eram distintos. Avaliar o compartilhamento de imagens maiores e estilos antes de considerar uma nova revisão do formato.
- **P2.1D · v4.** O mesmo cenário de mil folhas repetidas coube nos limites padrão de leitura indexada, com 39,62 MiB expandidos. O teste em navegador verificou busca, miniaturas, seleção, cancelamento e reabertura sem executar o desenho. A [comparação de fidelidade](docs/fidelidade-visual-p0-2.md) incluiu três folhas da impressora virtual e a [distribuição local](docs/refatoracao-r10f.md) validou os consumidores independentes. A homologação em dispositivos físicos segue separada.

### Outras entregas integradas

- **P1.4A–D e P3.5A–C concluídas.** [Galeria, fontes em rascunho, listas, grupos, mestre-detalhe, matrizes, etiquetas, recibos, faturas e identidade visual com Code First](docs/plano-p1-4-p3-5-assistente-modelos.md). Os oito tipos têm [testes de reabertura e PDF](tests/Blazor/Reporting.Designer.Blazor.Tests/ReportBlueprintTests.cs). A prévia limita a amostra por fonte, identifica totais parciais e respeita as permissões do host. A [biblioteca externa de pedidos](samples/Reporting.Samples.OrderTemplates) demonstra o formulário pronto e o assistente parametrizado com reabertura sem o provedor.
- **P2.5 integrada no PR #365.** [Paginação REST](docs/servicos-http.md#paginação-rest-com-json) por número, deslocamento, cursor e próxima URL no catálogo compartilhado pelo Designer e pelo Code First. Limites cumulativos, autorização por requisição, cancelamento e exemplo com 75 pedidos.
- **P2.2A concluída.** O [XLSX de layout](docs/plano-p2-2-excel.md) congela até a terceira linha do exemplo 01, preserva os valores e aplica formatos conforme a cultura.
- **P2.2B concluída.** [Dados para análise](docs/plano-p2-2-excel.md) permite selecionar colunas no Designer e no Code First e executar a projeção autorizada pela aplicação com autofiltro.
- **P2.2C concluída.** [Abas e Tablix](docs/plano-p2-2-excel.md) permite dividir o layout por página, agrupar dados em abas e exportar matrizes retangulares ou normalizadas.
- **P2.2D concluída.** [Escrita sequencial e medições](docs/plano-p2-2-excel.md) com Open XML para análise, leitura sob demanda e validação em 10 mil, 100 mil e 1 milhão de registros.
- **P2.2E concluída.** [Exportação pelo Viewer e Designer](docs/plano-p2-2-excel.md) com opções por página e região, autorização, filtros, progresso, cancelamento e exemplo de 100 mil registros.
- **P2.1C integrada no PR #365.** [Paginação incremental de grupos ordenados](docs/paginacao-grupos.md) com subtotais, validação da ordem, cancelamento e comparação de memória e tempo até a primeira página de mil a um milhão de registros.

## P1.3 · Histórico e extensões opcionais

A entrega aprovada termina em G.3D. H, I e J são propostas independentes. Se houver demanda por importação, começar por H e validar as perdas antes de ampliar o conjunto de formatos.

| Etapa | Prioridade e escopo |
|---|---|
| C | Implementada. [Autoria fluente no Code First e Canvas](docs/plano-p1-3-texto-formatado.md#autoria-fluente), pacote nativo, RDL e reabertura entre processos. |
| D | Implementada. [Editor visual de caixas de texto](docs/designer.md#texto-formatado), campos inteiros, histórico e integração com Propriedades. |
| E | Implementada. [Expressões de estilo, ações e navegação por trecho](docs/designer.md#expressões-e-ações-por-trecho) no Designer, Code First e Viewer. |
| F | Implementada. [Fidelidade por saída](docs/plano-p1-3-texto-formatado.md#fidelidade-por-saída), busca entre estilos, seleção e continuidade de impressão. |
| G | Implementada. Exemplos 32 a 34, tutorial e medições de 1 mil a 100 mil registros. |
| G.1 e G.2 | Implementadas. [Reutilização de fontes e estilos no Excel e na paginação](docs/benchmarks.md#otimizações-g1-e-g2), com comparativo antes e depois. |
| G.3 | [Plano e medições](docs/plano-p1-3g3-repdoc.md). A a D implementadas com REPDOC v3, substituído pelo [contrato v4](docs/plano-documento-canvas.md) na P2.1D. [Viewer com leitura indexada](samples/Reporting.Samples.CanvasViewer/README.md). [Distribuição](docs/refatoracao-r10f.md) e [desempenho](docs/benchmarks.md#repdoc-v3) validados no [PR #360](https://github.com/afernandes/Omni.Report/pull/360). |
| H | Importação de HTML simples com lista explícita de tags e estilos, conversão para o modelo nativo e diagnóstico de perdas. |
| I | Imagens em linha com recursos incorporados, limites, texto alternativo e paginação. |
| J | Avaliar Markdown como entrada opcional. Analisar RTF separadamente conforme a demanda. |

**HTML avançado · estudo adiado.** A decisão de criar um componente que interprete documentos HTML e CSS depende de uma [avaliação específica](docs/plano-p1-3-texto-formatado.md#html-avançado). Incluir uma fila de impressão executada por um serviço Windows sem sessão interativa. Nenhum mecanismo de navegador foi escolhido.

## P3 · Produtividade

Além da fila acima, manter para planejamento a ampliação dos diagnósticos de layout antes da impressão, template de aplicação e exemplo completo de Hosting.AspNetCore. Os templates atuais atendem à criação de bibliotecas e componentes.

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
| P1.3 | Rich Text e REPDOC v3 | [359](https://github.com/afernandes/Omni.Report/pull/359), [360](https://github.com/afernandes/Omni.Report/pull/360) |
| P2.1A–B | PDF incremental e saída do Viewer | [361](https://github.com/afernandes/Omni.Report/pull/361) |
| P1.4 e P3.5 | Assistentes e modelos personalizados | [362](https://github.com/afernandes/Omni.Report/pull/362) |
| P1.5 | Fontes de dados | [363](https://github.com/afernandes/Omni.Report/pull/363) |
| P2.2 | Exportação Excel | [364](https://github.com/afernandes/Omni.Report/pull/364) |
| P2.1C e P2.5 | Grupos ordenados e paginação REST | [365](https://github.com/afernandes/Omni.Report/pull/365) |
| P3.1, P3.2 e P3.3B | Regras, estilos, temas e marca-d’água dinâmica | [366](https://github.com/afernandes/Omni.Report/pull/366), [367](https://github.com/afernandes/Omni.Report/pull/367) |
| R.1–R.6F | Rotação, edição de grupos e contêineres aninhados | [368](https://github.com/afernandes/Omni.Report/pull/368), [373](https://github.com/afernandes/Omni.Report/pull/373), [374](https://github.com/afernandes/Omni.Report/pull/374) |
| P0.3A–B | Diagnósticos de contêineres e imagens no PDF | [375](https://github.com/afernandes/Omni.Report/pull/375) |
| P2.1D | REPDOC v4 | [376](https://github.com/afernandes/Omni.Report/pull/376) |
| P3.4A–F | Data Matrix, GS1 e PDF417 | [378](https://github.com/afernandes/Omni.Report/pull/378), [380](https://github.com/afernandes/Omni.Report/pull/380) |
| P2.3A–D | PDF/A-2b, assinatura e proteção | [381](https://github.com/afernandes/Omni.Report/pull/381), [382](https://github.com/afernandes/Omni.Report/pull/382), [383](https://github.com/afernandes/Omni.Report/pull/383) |
| P3.6A–E.4 | Globalização e RDL opcional | [386](https://github.com/afernandes/Omni.Report/pull/386) |

A R10E foi cancelada. O Minimal permanece focado no desenho direto e fluente. A localização, o editor de cores E1–E4, o teste de expressões por registro, o ajuste de zoom, a navegação por seção e a marca-d’água A já têm implementação. O [changelog](CHANGELOG.md) registra as entregas por versão.
