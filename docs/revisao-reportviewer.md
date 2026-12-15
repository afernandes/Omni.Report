# Revisão do ReportViewer do Omni.Report

O Viewer agora usa SVG com texto selecionável por padrão. As observações sobre leitura em PNG na comparação abaixo descrevem a versão avaliada originalmente. [Exibição atual e configuração do PNG](viewer-svg.md)


30 de novembro de 2026 · Revisão de produto, interface e integração

Quem conhece a seção do relatório já consegue chegar diretamente a ela. Quem conhece apenas o número de um pedido precisa percorrer páginas visualmente. A melhoria de maior impacto é permitir **encontrar um valor, chegar à ocorrência e copiá-la**. O primeiro incremento pode corrigir os controles e o encaixe da página em telas estreitas enquanto se prepara essa capacidade.

### Entrega da etapa 1A

O seletor de zoom oferece **Fit width** e **Fit page**. O navegador recalcula o tamanho da folha quando a área de leitura muda, inclusive quando só o painel é redimensionado. As seções acompanham a escala da folha. O modo manual continua sendo o padrão. [Como usar e configurar o modo inicial](user-guide.md#11-visualizador-blazor)

| Cenário verificado no Chromium | Resultado |
|---|---|
| Janela de 390 px, registro de despachos com 100 páginas preparadas | O Viewer ocupou os 390 px. A folha ocupou os 372 px úteis em **Fit width**, com as colunas de despacho e parada visíveis juntas. A segunda página conservou o ajuste. |
| Janela fixa, painel ampliado de 390 para 650 px | Em **Fit width**, a folha passou de 372 para aproximadamente 622 px de largura, sem rolagem horizontal. |
| Painel de 650 px, altura alterada de 300 para 600 px | Em **Fit page**, a folha passou de aproximadamente 367 × 195 para 622 × 331 px. A página inteira permaneceu visível nos dois tamanhos. |
| Botão **+** após o ajuste, seguido de redimensionamento | O zoom partiu de aproximadamente 61% e passou a 86%. A largura da folha permaneceu em 520 px ao aumentar o painel. A seleção manual de 150% também funcionou. |

Para reproduzir, abra `/report/dispatch-register` na aplicação Blazor de exemplo, selecione o modo em **Zoom** e varie a largura e a altura de `.viewer-host` nas ferramentas do navegador. Os cenários com `Report` também foram conferidos em `/report/vendas` e `/report/nfce`.

## Comparação por tarefa

| Tarefa do leitor | Omni.Report observado | FastReport e edição avaliada | Decisão sugerida para o Omni |
| --- | --- | --- | --- |
| Chegar a uma seção conhecida | No *Dispatch register*, escolher *Uptown* abriu a página 91 de 100 e moveu o foco ao marcador. O seletor ocupa pouco espaço com poucas seções. | No WebReport Open Source, o sumário lateral de *Outline* levou de 1 a 25 ao escolher *Wolski Zajazd*. O contexto dos outros destinos continuou visível. | Preservar o salto com foco. Em relatórios com muitas seções, oferecer sumário recolhível com filtro, página e destino ativo. |
| Ler e copiar um número | O código visível `DS-0091` é parte de um PNG. A busca do navegador não o encontrou e o leitor não tem um trecho de texto para selecionar. | No exemplo Open Source, o número `11044` da página 25 estava no HTML. Foi possível selecioná-lo pelo DOM e localizá-lo com a busca do navegador naquela página. | Manter a imagem paginada e acrescentar texto selecionável e destinos interativos à página visível. |
| Buscar no relatório inteiro | O Viewer não oferece busca entre páginas. | O Blazor comercial documenta busca com salto e destaque. No pacote Open Source 2025.2.0 executado, o controle de busca apareceu, mas procurar `11044` a partir da página 1 retornou *Not found*. O código aberto de referência também condiciona esse botão à edição. | Definir o aceite pelo resultado encontrado em outra página, incluindo ocorrências repetidas, troca de documento e cancelamento. |
| Obter uma cópia | Na demonstração, PDF e XLSX geraram arquivos. A barra não expõe intervalo nem os demais formatos registrados. Sem impressora configurada, o botão mostrou uma mensagem de DI ao leitor. | No exemplo Open Source executado, o menu de impressão ofereceu *Print from browser* e o de salvamento mostrou apenas *Prepared report*. | Aproveitar os exportadores e drivers do Omni, com escolha de páginas, impressão pelo navegador e retorno de falhas. |
| Incorporar e personalizar | A aplicação entrega um relatório renderizado ou preparado e pode fornecer opções e impressora por instância. A página e o zoom atuais ficam privados. | No Blazor comercial, a aplicação passa um objeto `WebReport` ao `WebReportContainer`. O manual descreve preparação, sumário, abas, modos e interações configuráveis. | Manter simples a incorporação atual. Permitir que a aplicação controle página, zoom e navegação somente quando precisar. |

Referências do comparativo. [Demonstração MVC Open Source](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/Demos/OpenSource/MVC/FastReport.OpenSource.MVC.6.0/Controllers/HomeController.cs) · [Configuração da barra por edição](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/FastReport.Core.Web/Application/ToolbarSettings.cs#L40-L65) · [Renderização do botão de busca](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/FastReport.Core.Web/Templates/toolbar.cs#L104-L114) · [Componentes Blazor do FastReport](https://www.fast-report.com/public_download/docs/FRNet/online/en/ProgrammerManual/en-US/Blazor/Components.html) · [Busca entre páginas, versão 2025.2](https://www.fast-report.com/public_download/docs/FRNet/online/en/ProgrammerManual/en-US/ReleaseNotes/2025.2.html#search-across-the-entire-report).

## Problemas reproduzidos e melhorias

### 1. Confiar na página, no zoom e nas ações disponíveis

**Incremento implementado.** Ao confirmar com Enter ou sair do campo, o Viewer mostra a página efetivamente aberta. Uma entrada vazia ou inválida recupera a página atual. Percentuais intermediários, como 175%, aparecem no seletor. Botões nos limites e operações sem páginas ficam desabilitados. O estado vazio distingue a ausência de um relatório de um documento com zero páginas. Os controles têm nomes acessíveis em inglês, o foco fica visível no teclado e a região de status anuncia a página e o total. [Controles do Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor) · [Testes do incremento](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.Controls.cs)

Uma falha ao iniciar o download apresenta um alerta e permite repetir pelo mesmo botão. O evento `OnExported` continua entregando os bytes gerados. O aplicativo pode consultar `BrowserDownloadStarted` e definir `HandledByHost = true` após entregar o arquivo por outro meio. Se o navegador já iniciou o download e o callback falhar, a mensagem informa que o download começou. [Resultado da exportação](../src/Blazor/Reporting.Viewer.Blazor/ReportExportEventArgs.cs)

Cada provedor de DI recebe suas próprias opções. O registro `AddOmniReportViewer()` usa `IOptions<ReportViewerOptions>`, incluindo as configurações de `services.Configure<ReportViewerOptions>(configuration.GetSection("ReportViewer"))`. O parâmetro `Options` do componente continua tendo precedência. Os textos padrão podem ser traduzidos pelo aplicativo com `IStringLocalizer<ReportViewer>`; as chaves são as frases em inglês e mantêm os marcadores de formatação, como `Page {0} of {1}`. [Registro dos serviços](../src/Blazor/Reporting.Viewer.Blazor/ServiceCollectionExtensions.cs)

**Diagnóstico anterior à correção.**

Na última página, digitar `999` e sair do campo deixou o valor `999` na barra e a página 100 no documento. O código limita o destino da navegação, mas o campo pode continuar exibindo o texto digitado quando o destino coincide com a página atual. Partindo de 150%, o botão de aumento aplicou 175% e o seletor ficou em branco. Os botões usam passos de 25 e a lista salta de 150 para 200. Pelo código, ao exibir um documento vazio a barra ainda pode mostrar `1 / 0` e oferecer ações sem conteúdo. [Campo de página e seletor de zoom](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor#L14) · [Navegação e zoom](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L148) · [Percentuais configuráveis](../src/Blazor/Reporting.Viewer.Blazor/ReportViewerOptions.cs#L15).

**Mudança proposta.** Ao confirmar ou sair do campo, mostrar a página efetiva. Se a entrada estiver vazia ou for inválida, restaurar a atual. Manter legível o percentual efetivamente aplicado mesmo quando ele fica entre as opções configuradas. Desabilitar ações nos limites e, no estado vazio, explicar como abrir um relatório quando o aplicativo oferecer essa ação. Usar mensagens distintas para documento vazio, página em carregamento e falha com possibilidade de tentar novamente.

### 2. Ler em uma tela estreita e navegar por teclado

Em uma janela de 1366 × 820, o Viewer ocupava 1.058 px. A barra usava 41 px de altura e a página de 605 px ficava à esquerda. A separação visual entre papel e fundo funciona bem. Em 390 × 844, a barra lateral fixa da **aplicação de exemplo** deixou somente 82 px para o Viewer. Ao dar ao **componente** os 390 px completos, a área de leitura ficou com 388 px, o conteúdo rolável com 653 px e a barra com 113 px de altura. A coluna *Stop on route* ainda exigia rolagem horizontal. Cada um dos dois problemas requer uma correção própria. [Estilos da aplicação de exemplo](../samples/Reporting.Samples.BlazorServer/wwwroot/app.css#L17) · [Área de leitura e página](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.css#L116) · [Captura em janela larga](evidencias/revisao-reportviewer/review-viewer-desktop.png) · [Captura do componente com 390 px disponíveis](evidencias/revisao-reportviewer/review-viewer-390.png).

**Mudança proposta.** Recolher a navegação do exemplo em telas estreitas. No Viewer, oferecer *Fit width* e *Fit page*, calculados pela área disponível do componente, inclusive dentro de um painel redimensionável. Centralizar a folha quando houver espaço. Preservar o zoom manual e a rolagem para inspecionar detalhes. Agrupar ações secundárias em um menu, mantendo navegação, página e acesso à busca visíveis. Também esclarecer a ação atual *Go*, que pode levar o leitor de volta ao início da seção selecionada.

Com foco na área de leitura, o Viewer já aceita setas, Page Up/Down, Home/End e atalhos de zoom. A árvore de acessibilidade do Chromium, entretanto, identificou botões pelos glifos `⏮`, `◀` e `▶`. A área de leitura remove o contorno de foco. A barra mistura *Section*, *Go* e *Imprimir*. O texto de estado vazio, com 13 px, tem contraste calculado de aproximadamente **3,08:1** sobre o fundo, abaixo dos **4,5:1** do critério AA para texto comum. O WebReport executado também apresentou controles sem nome descritivo na árvore de acessibilidade. [Atalhos do Omni](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L200) · [Controles e nomes acessíveis](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor#L7) · [Cores e foco](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.css#L116) · [WCAG 2.2, contraste mínimo](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html).

**Aceite de acessibilidade.** Completar por teclado o percurso da barra até o conteúdo e de volta à busca, com foco visível em cada passo. Anunciar página, resultado de busca e falha de operação com contexto. Dar nome às ações no idioma da interface, usar inglês como padrão do projeto e oferecer um ponto de localização para o aplicativo. Validar a leitura das células e de seus cabeçalhos em um leitor de tela real.

### 3. Encontrar, copiar e seguir informações dentro do relatório

O texto alternativo da imagem informa a página atual e o total. Quem precisa de um código, um valor ou uma célula não encontra esse conteúdo na árvore de acessibilidade. O layout, por sua vez, já contém o texto formatado, o valor original quando disponível, os limites geométricos e destinos de links e marcadores. As seções carregam nome, página e posição. Falta uma relação explícita entre seção e seção-pai para montar uma árvore confiável. [Página exibida](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor#L86) · [Texto emitido pelo layout](../src/Reporting.Document/Primitives/DrawTextPrimitive.cs#L6) · [Destinos e recortes](../src/Reporting.Document/Primitives/LayoutPrimitive.cs#L19) · [Modelo de seção](../src/Reporting.Layout/ReportSection.cs#L6).

**Mudança proposta.** Começar pelo texto já formatado da página visível. Alinhar seleção, destaque e links com as coordenadas da folha em qualquer zoom, respeitando recortes e evitando leitura duplicada da imagem. Acrescentar busca cancelável no documento preparado ou em memória. Mostrar as primeiras ocorrências assim que estiverem disponíveis, com página, contexto, ações anterior/próxima e destaque no destino. A busca deve ler texto sem gerar imagens das páginas intermediárias. Tabelas exigem ordem de leitura, cabeçalhos e associações entre linhas e colunas explícitos para o leitor de tela. O Tablix com cabeçalhos multinível é um bom caso de aceitação.

**Fluxo proposto para o leitor**

```mermaid
flowchart LR
    A["Pesquisar DS-0091"] --> B["Ver ocorrência, contexto e página"]
    B --> C["Abrir página 91 e destacar o código"]
    C --> D["Selecionar e copiar DS-0091"]
    C --> E["Ir à ocorrência seguinte ou voltar à busca"]
```

Preservar o carregamento sob demanda e o limite atual de três imagens em cache. Para documentos longos, iniciar com um sumário recolhível e filtrável. Adicionar níveis somente quando houver metadados de parentesco. Miniaturas, rolagem contínua virtualizada, abertura de detalhes e retorno à posição anterior podem vir depois, conforme as tarefas reais dos usuários. [Cache do Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportPageImageCache.cs#L74) · [Índice de seções](../src/Reporting.Layout/Internal/Pagination/ReportSectionIndex.cs).

### 4. Exportar ou imprimir as páginas necessárias

**Impressão corrigida após a revisão.** O Viewer passou a abrir o diálogo do navegador quando o aplicativo não fornece driver ou callback. A pré-visualização inclui o relatório completo ou o intervalo configurado. Os resultados abaixo descrevem o comportamento observado antes da correção. [Impressão pelo ReportViewer](printing.md#impressão-pelo-reportviewer)

O exemplo entregou `Dispatch register.pdf` (109.055 bytes) e `Dispatch register.xlsx` (10.458 bytes). Em um ensaio controlado, tornar indisponível a função JavaScript de download produziu **zero downloads e zero alertas** ao clicar em PDF. A exceção de interop é absorvida e a aplicação pode receber `OnExported` com os bytes gerados. Quem usa apenas o comportamento padrão fica sem arquivo e sem indicação para tentar novamente. A exportação ainda acumula a saída completa em memória e chama `ToArray()` antes da entrega. [Geração, callback e entrega ao navegador](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L301).

O Viewer cria seu próprio exportador PDF e descobre apenas XLSX via DI. A biblioteca agregadora já registra nove formatos e a API de saída aceita intervalos de páginas. Ao imprimir no exemplo sem driver nem callback, o leitor recebe instruções para registrar `IReportPrinter`. Com driver registrado, o destino padrão do componente é `Microsoft Print to PDF`. O manipulador trata resultados de falha retornados, mas uma exceção lançada pelo driver pode escapar. O Designer já possui um caminho de impressão por diálogo do navegador que pode ser compartilhado. [Exportação e impressão do Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L235) · [Exportadores registrados](../src/Output/Reporting.Output.All/OutputServiceCollectionExtensions.cs#L18) · [Intervalo de páginas](../src/Output/Reporting.Output/ReportExporterExtensions.cs#L51) · [Impressão no navegador pelo Designer](../src/Blazor/Reporting.Designer.Blazor/Features/Output/Printing/BrowserPrintService.cs#L53).

**Mudança proposta.** Oferecer um menu de exportação com os formatos habilitados pelo aplicativo e as opções *Current page*, *All pages* e *Page range*. Preservar PDF pronto para uso e o callback de bytes existente. Diferenciar arquivo gerado de entrega iniciada no navegador, permitir que a aplicação assuma a entrega e exibir falha recuperável quando nenhum destino a assumir. Para saídas grandes, oferecer entrega em fluxo e cancelamento. Na impressão, respeitar a impressora e os callbacks existentes. Oferecer o diálogo do navegador quando disponível e explicar em linguagem de usuário quando a impressão estiver indisponível. Exibir progresso, destino e possibilidade de repetir.

### 5. Integrar o Viewer de maneira previsível

Antes da correção do item 1, um programa isolado com dois contêineres de DI mostrou **44 em `IOptions` e 25 nas opções injetadas no componente**. Alterar esse nível para 47 pelo registro do segundo contêiner também mudou o primeiro e o padrão estático para 47. O registro partia de `ReportViewerOptions.Default` e compartilhava o vetor de níveis de zoom. O teste de regressão configura dois contêineres e uma instância de Viewer e verifica a independência de seus valores. [Teste de configuração](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.Controls.cs) · [Opções públicas](../src/Blazor/Reporting.Viewer.Blazor/ReportViewerOptions.cs#L4).

**Mudança proposta.** Fazer a configuração documentada chegar ao componente e isolar as opções de cada aplicação, com precedência explícita de opções da instância, configuração do aplicativo e padrões da biblioteca. Acrescentar controle opcional de página e zoom, eventos de mudança e navegação para marcador. Uma aplicação poderia abrir uma ocorrência recebida por URL e restaurar a posição ao voltar, sem precisar manipular o DOM. Manter a numeração pública a partir de 1, o funcionamento autônomo, a precedência de `PreparedReport` e a responsabilidade do aplicativo por seu descarte. [Parâmetros atuais](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L17) · [Testes das duas entradas](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.OnDemand.cs).

Para dimensionar trabalho de desempenho, medir a primeira página, o salto sem cache e com cache, o tempo até o primeiro resultado, os bytes transferidos e o pico de memória. Hoje a página é rasterizada no caminho síncrono da navegação e convertida em Base64. O cache limita cada rasterização a 16 milhões de pixels; o Viewer passa o zoom à escala, sem considerar a densidade da tela. Avaliar nitidez em telas de alta densidade e medir o percentil 95 antes de mudar transporte ou agendamento. Em qualquer implementação assíncrona, a última navegação deve prevalecer inclusive após troca de relatório. [Carregamento de página](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L361) · [Escala e limite de rasterização](../src/Blazor/Reporting.Viewer.Blazor/ReportPageImageCache.cs#L54).

## Ordem de entrega e critérios de aceite

| Ordem | Entrega | Critério de aceite proposto |
| --- | --- | --- |
| 1 · Correções de uso diário | Página e zoom coerentes, foco e nomes acessíveis, idioma, estados vazio/erro, erro de download e isolamento das opções. | Na página 100, digitar 999 termina mostrando 100. O zoom de 175% tem indicação visível. Documento vazio informa zero páginas e desabilita operações. Uma falha de entrega tem retorno visível e permite repetir. Dois aplicativos mantêm configurações independentes. |
| 2 · Leitura em telas estreitas | Corrigir o exemplo e implementar ajuste à largura e à página no componente. Manter acessíveis as ações recolhidas. | Em 390 px, o exemplo oferece toda a área útil ao Viewer. Em *Fit width*, ambas as colunas aparecem sem rolagem horizontal. Redimensionar o painel recalcula o encaixe; escolher zoom manual permite ampliar de novo. |
| 3 · Busca, seleção e leitura acessível | Texto selecionável na página atual, busca progressiva entre páginas, destaque, navegação de ocorrências e ordem de leitura. | A partir da página 1, localizar e copiar `DS-0091` na página 91 sem gerar os 89 PNGs intermediários. Validar resultado repetido, ausente e cancelado, zoom de 200%, troca de relatório e leitura de uma tabela com cabeçalhos. Exercitar as duas entradas do Viewer e um documento de 1.000 páginas. |
| 4 · Saída por página | Formatos registrados, seleção de páginas, impressão por navegador ou driver, progresso e recuperação. | Exportar apenas a página 91 em PDF e um intervalo em JSON, com conteúdo e ordem conferidos. O exportador personalizado é respeitado. Diferenciar cancelamento, falha e entrega ao navegador. Verificar o diálogo de impressão e um driver simulado. |
| 5 · Navegação integrada e extensões | Estado opcional para o aplicativo, links e marcadores, retorno à origem e sumário filtrável. Avaliar miniaturas e rolagem contínua com usuários. | Abrir na página solicitada pela aplicação, seguir um destino e retornar à página, seção e zoom originais. O exemplo simples continua operando sem fornecer estado externo. |

Para cada incremento, conservar a paginação dos relatórios existentes, as duas entradas do Viewer e as exportações atuais. Usar inglês no código, nos testes e nos textos padrão da interface, e português na documentação.

## Alcance da validação

- **Omni.Report.** Checkout de trabalho sobre `bad91fe`, incluindo as etapas de paginação sob demanda e exportação por página presentes localmente. Execução em Chromium do exemplo *Dispatch register* de 100 páginas, com janela larga e viewport móvel emulado. A suíte Release passou em 25 projetos, **2.212 testes ao todo, dos quais 24 do Viewer**. Os cenários manuais acima revelaram lacunas de cobertura.
- **FastReport.** Foi executado o exemplo MVC oficial *Outline* (25 páginas) usando a dependência `FastReport.OpenSource.Web 2025.2.0`. Para executar localmente, uma cópia temporária do exemplo foi adaptada para .NET 10, com registro de serviços e caminho dos dados ajustados. O código aberto foi inspecionado separadamente na revisão `8909466f`. A comparação com o Blazor comercial usa a documentação oficial. [Captura do sumário do WebReport](evidencias/revisao-reportviewer/review-fastreport-outline.png) · [Código aberto na revisão consultada](https://github.com/FastReports/FastReport/tree/8909466f7fe9c093c558d695dff8a94e66e105c6).
- **Limites.** As medições de interface descrevem o exemplo e o navegador usados. Dispositivo móvel físico, leitor de tela real, impressora física, carga concorrente e o Blazor comercial em execução ficam fora da evidência desta revisão.
