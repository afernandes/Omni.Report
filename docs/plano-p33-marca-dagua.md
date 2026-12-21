# P3.3 · Marca-d’água dinâmica e rotação

A [etapa A](marca-dagua.md) já desenha texto e imagem em camadas independentes, inclusive com ângulo próprio. A etapa B foi aprovada. A [etapa C](plano-marca-dagua-p5.md) continua reservada para formulários, catálogo entre relatórios, múltiplas marcas simultâneas e saídas especializadas.

**Andamento.** B.1 a B.5 implementadas, com [autoria pelo Code First](marca-dagua.md#regras-por-página-no-code-first), Canvas gravado, persistência da definição e reprodução pelo REPDOC v3. O fechamento físico identifica a última folha. Quando só a marca exige o total, o aplicativo pode escolher [armazenamento temporário](marca-dagua.md#total-de-páginas-e-memória). O [editor do Designer](marca-dagua.md#no-designer) permite testar regras por página e grupo. A B.5 cobre o [exemplo 26 em cinco folhas](marca-dagua.md#exemplo-26-em-cinco-folhas).

## Referências e decisões

| Referência | Recurso documentado | Decisão proposta |
|---|---|---|
| [FastReport](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Watermark.html) | Texto e imagem com posição independente em relação aos objetos | Preservar a configuração atual como padrão da página. |
| [DevExpress](https://docs.devexpress.com/XtraReports/DevExpress.XtraReports.UI.XtraReport.WatermarkId) | Seleção de uma marca por identificador e expressão com índice de página | Oferecer marcas nomeadas locais e seleção por regra. Manter a numeração pública do Omni.Report a partir de 1. |
| [Telerik](https://www.telerik.com/products/reporting/documentation/styling/rendering-and-paging/watermarks) | Primeira e última página, condições por expressão e ausência do registro corrente na paginação da marca | Validar as referências na autoria. Preservar a paginação incremental sempre que o total for dispensável. |
| [Stimulsoft](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Report_Internals/Watermarks/Watermark_Property.html) | Ângulo, alinhamento de imagem e composição de texto e imagem | Mostrar a combinação resultante na prévia do diálogo, com página de teste selecionável. |

## Sequência de implementação

### B.1 · Seleção de páginas físicas

Oferecer todas, primeira, última, pares, ímpares e intervalos como `1,3-5,8`. Normalizar sobreposições sem enumerar as páginas. Rejeitar zero, valores negativos, intervalos invertidos e partes vazias. Uma página inexistente simplesmente não corresponde. Seleções de impressão e exportação preservam os números originais. Em uma folha única, primeira e última correspondem, com uma única composição.

Compartilhar o seletor puro com o Canvas na camada de desenho. O [PageRange](../src/Output/Reporting.Output/PageRange.cs) de exportação representa um intervalo contínuo. Evitar introduzir dependência de Output, Core ou Expressions no Canvas. Manter a [configuração física](../src/Reporting.Drawing/Paper/PhysicalPageSetup.cs) com a marca final e a política de autoria separada.

### B.2 · Conteúdo e escopo

Permitir regras ordenadas com seletor de páginas, condição opcional e escolha de marca nomeada ou supressão explícita. A primeira regra correspondente vence. Depois considerar a marca do grupo responsável pela folha e por fim a configuração padrão. Uma supressão encerra a escolha. Uma referência inexistente gera diagnóstico em vez de ocultar um aviso.

Usar o grupo mais interno com configuração aplicável ao primeiro detalhe principal visível da folha, inclusive nas continuações. Sem detalhe, usar o padrão após as regras explícitas. Grupos posteriores e sub-relatórios incorporados não substituem a marca. Para documentos que exigem troca obrigatória de timbre, iniciar cada grupo em nova página. [ReportSection](../src/Reporting.Document/ReportSection.cs) é um destino de navegação e não delimita a propriedade de uma folha.

Oferecer `fx` para ativação, texto e chave de imagem incorporada. Aceitar parâmetros, constantes e expressões de página como `Page.Number` e `Page.Total`. Recusar referências a registros, agregados de detalhe e dependências indiretas indisponíveis. A chave seleciona um recurso conhecido. Caminhos, URLs e carregamento externo ficam fora desta etapa.

### B.3 · Preparação, Canvas e persistência

Integrar a detecção de última página e dependências de total ao [planejamento da paginação](../src/Reporting.Layout/Pagination/PaginationSession.cs) e à [execução sequencial](../src/Reporting.Layout/Pagination/PaginationSession.Sequential.cs). Para última página isolada, usar a distinção entre quebra intermediária e fechamento do documento. Para total explícito, usar o caminho de total definitivo. Nunca repetir a leitura de uma fonte de passagem única. Se a estratégia precisar de armazenamento intermediário, sinalizar o custo antes de executar.

No Canvas direto, receber o número original e, quando necessário, o total fornecido pelo chamador. Recusar contexto insuficiente antes de desenhar. No Canvas gravado, permitir finalizar a escolha ao fechar o documento. O aplicativo fornece valores ou uma função C# por página. Preservar o acesso pelo contexto direto.

Persistir a política nos formatos de definição Omni JSON, Omni Package, REPX e REPJSON. Gravar em REPDOC v3 a marca resolvida com os recursos necessários. Testar a reabertura em outro processo sem parâmetros, funções nem desenho original. Verificar tamanho e compartilhamento de imagens repetidas. Preservar o diagnóstico RDL_WATERMARK no modo estrito, inclusive quando só houver regras.

### B.4 · Designer e Code First

Evoluir a guia Marca-d’água em Configuração de página. Manter o caso simples visível. Expor regras avançadas sob demanda, com reordenação, prévia da página escolhida e indicação da regra vencedora. Exibir erros junto ao campo. Cancelar descarta a sessão e Aplicar gera uma operação reversível. Validar teclado, foco, temas claro e escuro, inglês e pt-BR e largura de 393 px.

O Designer e o builder devem produzir definições equivalentes, usando o mesmo validador. Demonstrar no exemplo 26 uma fatura em rascunho, timbre na primeira folha e aviso na última. Comparar com a reprodução pelo Canvas.

### B.5 · Validação integrada

| Item | Evidência |
| --- | --- |
| B.5.1 | Exemplo 26 com timbre, aviso final, intervalo e parâmetro booleano. Comando dedicado para gerar e comparar os arquivos. |
| B.5.2 | Edição e reabertura no Designer, definição nativa, Code First e gravação do Canvas. Os testes comparam as marcas, os textos, os estilos e as coordenadas. |
| B.5.3 | Chromium em inglês e pt-BR, SVG e PNG, reprodução do REPDOC com comparação de pixels, PDF parcial, GDI em memória e Microsoft Print to PDF. CSV e XLSX sem decoração. |
| B.5.4 | Comparação das primitivas com e sem regras em matrizes, etiquetas, grupos, totais e sub-relatório em papel contínuo. Seleção de impressão das folhas 2 a 4 sem renumerar as regras. |
| B.5.5 | [Medições de tempo, memória, leitura e tamanho do REPDOC](benchmarks.md#marcas-por-página) em 100 mil e 1 milhão de registros. |

A impressão usou um driver virtual do Windows. A conferência de uma impressora física continua dependente do dispositivo e do papel utilizados.

#### Critérios de aceite

- Em uma fatura de cinco folhas com seleção `1,3-5`, exportar só 2 a 4. A marca deve aparecer nas folhas originais 3 e 4. Testar também zero dados, página única, duas regras concorrentes e supressão explícita.
- Conferir sub-relatório, troca de grupo na mesma folha, Tablix largo e alto, colunas e papel contínuo. Comparar coordenadas, contagem de páginas e totais com o relatório sem marca.
- Validar SVG e PNG no navegador, PDF, GDI em memória, impressão por seleção e reprodução do REPDOC. As grades CSV e XLSX continuam sem decoração. Registrar separadamente qualquer teste em impressora física.
- Medir primeira página, memória, leituras da fonte e tamanho do arquivo em 100 mil e 1 milhão de registros, separando marca fixa, pares, última folha e texto com total. Bloquear regressões que materializem todos os registros para regras locais.

## Rotação de controles

[FastReport](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/ReportObjectsFundamentals/TextObjectFundamentals/TextObjectProperties.html) e [Telerik](https://www.telerik.com/products/reporting/documentation/report-items/textbox) expõem Angle para texto. O [DevExpress](https://docs.devexpress.com/XtraReports/DevExpress.XtraReports.UI.XRLabel.Angle) desativa o efeito de CanGrow e CanShrink com ângulo diferente de zero.

A [rotação de texto](rotacao-de-texto.md) usa `Angle` em graus no sentido horário, como [WatermarkPart](../src/Reporting.Drawing/Paper/WatermarkPart.cs). A caixa permanece na posição original.

| Etapa | Situação e escopo |
| --- | --- |
| R.1 | Implementada. Contrato dos controles de texto, propriedade por expressão, validação e persistência. |
| R.2 | Implementada. Composição, alinhamento e recorte em quartos de volta, com prévia no Designer e desenho pelo Canvas. |
| R.3 | Implementada. [Provas de fidelidade](rotacao-de-texto.md#verificação-de-fidelidade) em PDF, SVG, PNG, GDI, impressão parcial, etiquetas, papel contínuo e consumidores independentes de REPDOC. |
| R.4 | Implementada. [Atalhos na barra de formatação](rotacao-de-texto.md#atalhos-na-barra-de-formatação), seleção múltipla, histórico e avisos de dimensionamento. |
| R.5 | Implementada. Pesquisa, seleção, ações, exportação para Word e Excel, interoperabilidade com RDL, [exemplo 36](rotacao-de-texto.md#exemplo-36--etiquetas-rotacionadas) e [medições](benchmarks.md#rotação-de-etiquetas). |
| R.6A | Implementada. Transformação pelo centro, projeção, inversão e medição da área envolvente em Reporting.Drawing. |
| R.6B | Implementada. [Texto inclinado](rotacao-de-texto.md#texto-inclinado), ângulos decimais, aviso preventivo, busca e diagnósticos de saída. |
| R.6C | Implementada. [Texto formatado](rotacao-de-texto.md#texto-formatado) em quartos de volta, com ações e seleção por trecho. |
| R.6D | Implementada. [Imagens, códigos de barras e QR Codes](rotacao-de-imagens-e-codigos.md) com validação de leitura no exemplo 36C e no Canvas. |
| R.6E | Implementada. [Manipulador visual, teclado e componentes externos](manipulador-de-rotacao.md). |
| R.6F.1 | Implementada. Coordenadas locais, projeção exata, composição e inversão em quartos de volta. |
| R.6F.2 | Implementada. [Contêineres aninhados](rotacao-de-conteineres.md), expressões, recortes, persistência e autoria no Designer, Code First e Canvas. |
| R.6F.3 | Implementada. [REPDOC v3, navegação e PDF incremental](rotacao-de-conteineres.md#reabertura-no-repdoc-v3), consumidores independentes e medições com 10 e 1.000 páginas. |
| R.6F.4 | Implementada. [Agrupamento e edição visual no Designer](rotacao-de-conteineres.md#criar-e-editar-um-grupo), com seleção, arraste, estrutura e histórico por nível. |
| R.6F.5 | Implementada. [Exemplo 36D](rotacao-de-conteineres.md#exemplo-36d--etiquetas-agrupadas), leitura dos códigos, impressão virtual, exportadores e medições com 10 e 1.000 páginas. Homologação física depende do equipamento. |
