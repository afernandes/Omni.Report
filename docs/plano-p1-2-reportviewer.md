# P1.2 · Pesquisa e navegação no ReportViewer

**A, B, C, D e E implementadas · 16/12/2026.** Consulte o [guia de pesquisa](pesquisa-reportviewer.md). Referência local [main após o PR #357](https://github.com/afernandes/Omni.Report/tree/3fabc4e267b0632f0d619d408beb06f22a6e4042). A análise combina inspeção do código com documentação oficial das versões web. Não houve teste prático dos concorrentes nem medição comparativa de desempenho.

**Objetivo.** Quem recebe um relatório de mil páginas deve conseguir encontrar um pedido, conferir em que seção ele aparece e voltar ao ponto anterior sem executar o relatório de novo. Quem recebe um comprovante do Canvas deve poder abri-lo, imprimi-lo e exportá-lo sem a aplicação que o desenhou.

## O que adotar de cada referência

| Referência web | Comportamento documentado | Decisão proposta para o Omni.Report |
|---|---|---|
| FastReport WebReport | [Pesquisa no relatório inteiro e troca automática de página no Blazor Server e WASM](https://www.fast-report.com/public_download/docs/FRNet/online/en/ProgrammerManual/en-US/ReleaseNotes/2025.2.html), [painel Outline no Blazor](https://www.fast-report.com/public_download/docs/FRNet/online/en/ProgrammerManual/en-US/Blazor/Components.html) e [exibição de documento preparado no WebReport](https://www.fast-report.com/public_download/docs/FRNet/online/en/ProgrammerManual/en-US/UsingWebReport/AspReportInFile.html). | Abrir o destino com um comando e manter o termo pesquisado. Tratar o documento já produzido como entrada independente. |
| DevExpress Web Document Viewer | [Lista de resultados, palavra inteira, distinção de maiúsculas, interrupção e destaque do elemento](https://docs.devexpress.com/eud/eud-for-devexpress-reports/reporting-for-web/document-viewer/viewing-and-navigating/search-for-a-specific-text). O [mapa aparece quando há marcadores](https://docs.devexpress.com/eud/eud-for-devexpress-reports/reporting-for-web/document-viewer/viewing-and-navigating/navigate-using-bookmarks). | Principal referência de interação. Usar resultados com contexto e comandos anterior, próximo e cancelar. Ocultar seções indisponíveis. |
| Telerik HTML5 | [Texto e limites físicos dos itens; a opção sob demanda pode reprocessar o relatório](https://www.telerik.com/products/reporting/documentation/embedding-reports/display-reports-in-applications/web-application/search). O [mapa hierárquico](https://www.telerik.com/products/reporting/documentation/interactivity/document-map) pode incluir grupos da tabela. | Principal referência técnica. Ler o texto e a geometria das páginas já preparadas. Preservar a origem e a hierarquia dos grupos. |
| Stimulsoft Reports.Blazor | [Configuração de busca, abertura, marcadores, barra e modo de páginas](https://www.stimulsoft.com/en/documentation/online/programming-manual/reports_web_blazor_using_web_viewer_settings.htm). A [matriz de recursos](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Stimulsoft_Reports_Features_Stimulsoft_Reports_Product_Line/Viewers/Features) distingue miniaturas por plataforma. | Permitir que o host controle a disponibilidade de comandos. Manter a abertura de arquivos opcional e evitar uma barra extensa. |

Não foi confirmada uma implementação uniforme de miniaturas virtualizadas nas quatro versões web. A prioridade de D vem do uso de documentos longos e do que já existe na prévia do Omni.Report. Recursos de versões desktop não foram atribuídos automaticamente ao Blazor.

## Cenário anterior à P1.2A

| Área | Evidência e consequência |
|---|---|
| Apresentação | O [Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor) exibe a página corrente em SVG selecionável ou imagem. O [cache](../src/Blazor/Reporting.Viewer.Blazor/ViewerPageCache.cs) mantém até três imagens. A pesquisa do navegador só encontra o texto disponível na página montada. |
| Prévia do Designer | [PreviewNavigator](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/PreviewNavigator.razor.cs) percorre as páginas em busca da próxima primitiva textual e gera miniaturas até duas páginas antes e depois. Duas ocorrências no mesmo texto não têm posições independentes. O comando para localizar a origem no layout pertence ao Designer. |
| Leitura | [PreparedReport.OpenPages](../src/Reporting.Layout/PreparedReport.cs) já fornece um leitor descartável, com cancelamento e armazenamento em arquivo temporário. [RenderedReport](../src/Reporting.Document/RenderedReport.cs) já contém as páginas em memória. Preservar as duas entradas. |
| Seções | O seletor existente navega até uma posição. [ReportSection](../src/Reporting.Document/ReportSection.cs) guarda rótulo, marcador, página e ponto. O [índice](../src/Reporting.Document/ReportSectionIndex.cs) elimina repetições por chave e não guarda pai. Uma árvore fiel exige distinguir ocorrências antes da deduplicação. |
| Canvas | [RenderedReportFile](../src/Reporting.Document/Serialization/RenderedReportFile.cs) já salva e carrega a versão 4. O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/Components/PackingSlipViewer.razor.cs) chama `PackingSlipReport.Create()` ao iniciar. Separar o caminho de abrir do caminho de gerar. |

## Experiência proposta

Um botão **Buscar e navegar** abre uma única área com **Resultados**, **Seções** e **Páginas**. O campo, o contador e as opções ficam em Resultados. A página permanece visível ao lado em telas largas. Em painel estreito, abrir uma folha sobreposta, recolher ao escolher um destino e restaurar a posição da lista quando for reaberta. Não duplicar o seletor de seções. Preservar um modo compacto para integrações que já o utilizam.

- Enter inicia ou avança após a pesquisa, Shift+Enter volta, Esc fecha e restaura o foco. Interceptar Ctrl/Cmd+F apenas com foco no leitor e fora de campos editáveis. Não capturar atalhos da aplicação inteira.
- Anunciar progresso e resultado ativo sem mover o foco a cada lote. Oferecer ação de retorno ao ponto anterior sem misturar o histórico de pesquisa com o retorno de detalhamento.
- Mostrar página e trecho suficiente para distinguir ocorrências. Exibir, por exemplo, “3 de 12 encontradas até agora” durante a leitura. Após cancelar, indicar busca incompleta.
- Preservar zoom, ajuste à largura e à página. Garantir contraste, foco visível e seleção de texto. Interface em inglês e pt-BR, código e testes em inglês, documentação em português.

## Incrementos e critérios de aceite

### A · Pesquisa no documento inteiro

1. Em `Reporting.Document`, extrair uma rotina de busca sobre páginas físicas sem referência ao Blazor, Core, Skia ou às bandas. Consumir um leitor de [IPreparedPageSource](../src/Reporting.Document/Pages/IPreparedPageSource.cs) no preparado e as páginas existentes no relatório em memória. Compartilhar os resultados com o Designer. Não converter o documento inteiro para outra representação.
2. Buscar em `DrawTextPrimitive.Text`, já formatado, com comparação cultural, opção de diferenciar maiúsculas e opção de palavra inteira. Identificar cada ocorrência por página, ordinal da primitiva, início e comprimento. Incluir texto de contexto e limites do bloco. Não consultar campos ocultos ou valores brutos das células.
3. Iniciar por ação explícita. Percorrer páginas em ordem física, entregar lotes, permitir salto antes do fim e interromper ao cancelar, fechar, mudar parâmetros ou trocar documento. Descartar leitores e ignorar respostas antigas. Manter resultados por instância, com limite inicial proposto de 1.000 ocorrências em memória e continuação explícita sem perder a posição.
4. Não construir índice global na abertura. A primeira varredura completa ainda tem custo proporcional ao conteúdo. Medir antes de considerar um índice persistente.

**Aceite.** Encontrar uma ocorrência somente na página 987 sem renderizar as 986 anteriores. Contar duas ocorrências na mesma primitiva, testar acentos, moedas formatadas, palavras inteiras, zero resultados, fonte vazia e troca de documento durante a busca. Confirmar que nenhuma consulta de dados, script ou paginação foi repetida. A primeira versão não une primitivas distintas nem faz OCR ou busca por expressão regular.

### B · Destaque e navegação por ocorrência

1. Reutilizar o carregamento da página e as coordenadas do [Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs). Sobrepor uma camada visual sem interceptar seleção, links ou detalhamento. Atualizar após a página ficar pronta.
2. Destacar o bloco encontrado em SVG e PNG. Diferenciar a ocorrência atual pelo contador e pelo trecho marcado na lista. Duas palavras no mesmo bloco podem compartilhar o retângulo. Fazer uma prova de precisão por trecho no SVG antes de prometer destaque por glifo, considerando alinhamento, quebra, rotação e fontes substitutas.
3. Não alterar o arquivo, a impressão, o PDF ou a planilha. Restaurar o estado ao voltar de um relatório de detalhe e limpar resultados quando o documento realmente mudar.

**Aceite.** Navegar para frente e para trás, inclusive na mesma página. Conferir alinhamento em 75%, 100%, 150%, ajuste à página e à largura, alta densidade e redimensionamento. Comparar a mesma saída com e sem pesquisa. A e B formam a primeira entrega utilizável.

### C · Mapa de seções e grupos

1. Manter a ordem física, o destino exato e os rótulos existentes. Lista simples para documentos sem parentesco. Não deduzir hierarquia por barras, recuos ou nomes iguais.
2. Propagar metadados opcionais de ocorrência e de pai quando o mecanismo conhecer os grupos. Conservar a assinatura de `ReportSection`. Validar chaves repetidas, ciclos, pais ausentes e cabeçalhos em páginas de continuação. Documentos físicos sem esses metadados continuam planos.
3. Reutilizar `Bookmark` e `DocumentMapLabel`. Se for necessária nova configuração de autoria, entregar em conjunto no Designer, Code First e formatos nativos, com testes de reabertura. Não gerar uma entrada para cada linha de dados por padrão.

**Aceite.** Navegar por região, loja e categoria, inclusive lojas homônimas, duas seções na mesma página e grupos que atravessam páginas. Sincronizar o item atual, permitir recolher e expandir pelo teclado e ocultar a guia quando vazia.

### D · Miniaturas sob demanda

1. Virtualizar a lista e gerar miniaturas apenas para itens visíveis e uma pequena margem. Reaproveitar o mecanismo de prévia registrado pelo host. Separar o cache de miniaturas do cache de leitura.
2. Proposta inicial de até duas gerações simultâneas e cache de até 24 miniaturas ou 8 MiB de imagens codificadas, prevalecendo o primeiro limite. Medir também memória decodificada e tráfego do Blazor Server. Cancelar itens que saíram da fila e liberar o cache ao trocar o documento.
3. Exibir número, página atual, indicação de carregamento e opção de repetir após erro. Preservar proporções de páginas de tamanhos diferentes.

**Aceite.** Com a guia fechada, gerar zero miniaturas. Ao rolar diretamente à página 900, não renderizar as 899 anteriores. Conferir que o cache principal continua limitado a três prévias. Manter a ação de voltar ao componente na prévia do Designer.

### E · Arquivo físico do Canvas

1. No CanvasViewer, oferecer **Abrir .repdoc** e **Gerar exemplo** como caminhos independentes. A aplicação escolhe a origem do arquivo. O Viewer continua recebendo um documento pronto.
2. Usar `RenderedReportFile.OpenUploadAsync` com limite configurado pelo host e arquivo temporário privado. O [formato v4](plano-documento-canvas.md) permite abrir páginas de forma independente após a transferência. Tratar cancelamento, arquivo inválido, excesso de tamanho e versão desconhecida sem perder o documento atual.
3. Abrir a [amostra v4](../tests/Fixtures/Document/receipt-v4.repdoc) e outro documento multipágina gerado em processo anterior. Pesquisar, navegar, exportar para PDF e imprimir pelo caminho existente, sem depender do código de desenho.

**Aceite.** Instrumentar a fábrica do exemplo para provar zero chamadas no fluxo de abertura. Comparar páginas, texto, dimensões e elementos gráficos com a referência. Testar impressão em PDF e envio a um destino controlado. Identificar separadamente eventual validação em impressora física. Sem mudança do formato ou das dependências mínimas do Canvas.

## Organização, validação e orçamento

- Concentrar os contratos independentes da UI em `Reporting.Document`. Manter a produção de hierarquia em `Reporting.Layout`. Em `Reporting.Viewer.Blazor`, separar pesquisa, seções e miniaturas por funcionalidade, com componentes Razor, lógica e CSS em arquivos próprios. O Designer já referencia o Viewer. Não criar referência inversa.
- Expor a disponibilidade dos recursos por opções do Viewer, com padrões compatíveis e sem exigir serviços novos para os casos comuns. O host mantém a propriedade do documento emprestado. A pesquisa liberará apenas os leitores que abrir.
- Usar documentos de 1, 100 e 1.000 páginas com texto repetido, termos únicos na primeira e na última página, tabela com valores formatados e páginas em retrato e paisagem. Validar `RenderedReport` em memória e `PreparedReport` em arquivo temporário, além do arquivo reaberto. Exercitar o Viewer independente e a prévia do Designer com os exemplos 20, 21 e 23.
- Medir tempo até a primeira ocorrência e até a conclusão, páginas lidas e renderizadas, bytes de imagens, memória e tempo para interromper. Comparar abertura com recursos fechados à revisão inicial. Definir metas absolutas após obter a referência no mesmo ambiente.
- Validar no navegador com painéis de 320, 390 e 768 px e desktop, temas claro e escuro, mouse, teclado e toque. Testar também dois Viewers na mesma página, atualização de parâmetros, retorno do detalhamento e descarte durante a leitura. Preservar os limites de cobertura, compatibilidade pública e arquitetura da CI.

| Ordem | Escopo | Estimativa em dias úteis de desenvolvimento e testes |
|---|---|---:|
| A | Motor e painel de pesquisa compartilhados | 4–6 |
| B | Destaque por bloco, lista e navegação | 3–5 |
| C | Hierarquia de seções e integração com autoria | 4–7 |
| D | Miniaturas, fila e limites | 3–5 |
| E | Reabertura e saídas do CanvasViewer | 2–3 |
| **Total** | **Uma pessoa, execução sequencial** | **16–26** |

Faixas preliminares, sem contar espera por revisão, infraestrutura ou equipamento. A maior incerteza está na propagação da hierarquia. Se o destaque exato por trecho em todos os formatos for obrigatório, reestimar após a prova de B. E é independente de C e D e pode ser antecipada para priorizar o PDV.

**Andamento.** O Viewer e a prévia do Designer compartilham a busca e o [mapa de seções](mapa-secoes-reportviewer.md). A guia [Páginas](miniaturas-reportviewer.md) substitui a faixa de miniaturas do Designer. O seletor compacto é opcional. O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/README.md) abre e salva documentos físicos. Na validação da etapa E, o servidor foi reiniciado antes da reabertura. As duas páginas A5 produziram texto, dimensões e pixels idênticos no PDF de referência, na exportação e no PDF encaminhado ao navegador para impressão. O comprovante em papel contínuo manteve a mesma saída na impressão e na exportação. O contador de geração permaneceu em zero. O envio a um driver foi validado com destino de teste, sem impressora física. Deixar índice persistente, OCR, expressões regulares, pesquisa entre blocos, modo contínuo de leitura e nova versão do formato físico para avaliação futura. A publicação de pacotes permanece separada.
