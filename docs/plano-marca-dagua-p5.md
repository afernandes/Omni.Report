# P5 · Marca-d’água por página

Plano original da [P3.3](plano-p33-marca-dagua.md). A etapa A permite pôr o timbre da empresa atrás dos dados e a palavra **CONFIDENCIAL** à frente, na mesma folha, pelo Designer, Code First e Canvas Low Level. A rotação de outros elementos requer aprovação separada.

## O que os outros motores oferecem

Levantamento da documentação pública dos produtos e do código aberto do FastReport .NET. A tabela descreve recursos documentados. A fidelidade de cada saída do Omni.Report terá validação própria.

| Motor | Comportamento relevante | Aplicação no Omni.Report |
| --- | --- | --- |
| FastReport .NET | A configuração pertence à página do modelo. Uma marca pode combinar texto e imagem, cada qual atrás ou à frente dos objetos. O texto tem fonte, preenchimento e quatro orientações. As diagonais seguem a inclinação da folha. A imagem tem transparência e cinco modos de tamanho. O controle de prévia também oferece edição da marca. | Base da etapa A. Edição no Viewer como opção do aplicativo na etapa C. [Configuração de página](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/ReportPages/ReportPageProperties.html) · [API de marca](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Watermark.html) · [Modos da imagem](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.WatermarkImageSize.html) · [Cálculo da diagonal](https://github.com/FastReports/FastReport/blob/master/FastReport.Base/Watermark.cs) · [Controle de prévia](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Preview.PreviewControl.html) |
| DevExpress Reporting | A coleção pode ter várias marcas identificadas. Cada página exibe uma marca, que pode conter texto e imagem. Há seleção por faixa ou expressão, atribuição por página, alinhamento, mosaico, uso como formulário-guia e descrição acessível. | A para composição e alinhamento, B para seleção por página, C para catálogo, formulários e acessibilidade dos formatos. [Guia de marcas-d’água](https://docs.devexpress.com/XtraReports/16128/feature-guide-to-devexpress-reports/add-extra-information/add-watermarks-to-a-report) |
| Telerik Reporting | A página admite uma coleção de marcas de texto e imagem. Há controle da primeira e da última página e expressões para pares ou intervalos. O formulário de fundo pode ocupar a folha inteira, inclusive as margens, e aparecer somente no Designer. As expressões da marca são avaliadas durante a paginação, quando o registro de detalhe já está fora de contexto. | B para regras por página física. C para usar a imagem de um impresso como guia e escolher em quais saídas ela aparece. [Marcas e formulários de fundo](https://www.telerik.com/products/reporting/documentation/styling/rendering-and-paging/watermarks) |
| Stimulsoft Reports | O estilo reutilizável permite ativar texto e imagem separadamente. Oferece ângulo numérico, pincel, escrita da direita para a esquerda, alinhamento, escala, proporção e mosaico de imagem. O padrão entrelaçado de ícones (*weave*) pertence a dashboards e painéis. | A para composição e posicionamento, C para estilos, tipografia e preenchimentos avançados. O mosaico comum está incluído em A. [Propriedades do estilo](https://www.stimulsoft.com/manuals/en/user-manual/report_internals_appearance_styles_creating_watermark_style.htm) |
| SAP Crystal Reports | A técnica documentada insere uma imagem no cabeçalho da página e ativa a sobreposição das seções seguintes. Esse cabeçalho não cobre o rodapé da página. | Validar timbrados que atravessam cabeçalho, detalhes e rodapé. A folha física é a referência para o desenho. [SAP KBA 1211007](https://userapps.support.sap.com/sap/support/knowledge/en/1211007) |
| SQL Server Reporting Services | A imagem de fundo do corpo ou de um item pode ser incorporada, externa ou proveniente do banco. O suporte a recorte e repetição horizontal ou vertical depende do elemento. | Reutilizar o conceito de recurso de imagem. Preservar o escopo original durante a migração RDL e sinalizar conversões com perda. [Imagens de fundo no SSRS](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/add-a-background-image-report-builder-and-ssrs?view=sql-server-ver15) |

## Como o recurso entra no Omni.Report

A configuração opcional pertence a `PageSetup`. Cada marca reúne uma parte de imagem e uma de texto com visibilidade, opacidade e camada próprias. Se ambas ocuparem a mesma camada, desenhar a imagem antes do texto. No Code First, a configuração entra em `Page(...)`. No Canvas, o autor poderá passar a mesma configuração a `BeginPage(setup)` ou `DrawPage(setup, ...)` e continuar desenhando diretamente com `page.Context`.

```mermaid
flowchart TD
    D[Designer · Configuração de página] --> P[PageSetup]
    C[Code First · PageSetupBuilder] --> P
    L[Canvas Low Level · BeginPage ou DrawPage] --> P
    P --> F[Página física com dimensões finais]
    F --> R[Resolver a marca da página]
    R --> B[Imagem e texto de fundo]
    B --> I[Conteúdo paginado ou desenhado no Canvas]
    I --> A[Imagem e texto de frente]
    A --> V[Viewer SVG ou PNG]
    A --> O[PDF, HTML paginado e impressão gráfica]
```

**A · Composição nas três formas de autoria**

- Texto literal, família e tamanho da fonte, negrito, itálico, cor e opacidade. Orientações horizontal, vertical e ambas as diagonais acompanhando a proporção da área escolhida. Ângulo fixo em graus para quem precisa, por exemplo, de exatamente 45° em retrato e paisagem.
- Imagem PNG ou JPEG incorporada. Preservar o canal alfa do PNG ao aplicar a opacidade da marca. Oferecer tamanho original na origem, original centralizado, esticado, ajuste proporcional e mosaico. Acrescentar alinhamento, escala e rotação explícita da imagem. Permitir escolher a folha inteira ou o retângulo dentro das margens.
- Ativar e desativar a marca ou cada parte preservando o conteúdo. Na API, opacidade 0 é invisível e 1 é opaco. No Designer, apresentar a escala em porcentagem, com prévia, Aplicar, Cancelar e remoção. Disponibilizar os controles em inglês e pt-BR.
- Compor uma vez por página física, inclusive nas continuações do Tablix, nas páginas com várias colunas e no papel contínuo após a resolução da altura. Conservar tamanho, quebras, coordenadas e estado gráfico do conteúdo. Pintar o papel, desenhar a marca de fundo e então desenhar os objetos. Uma célula opaca encobre o trecho do logotipo que fica sob ela.
- Salvar e reabrir a definição nos formatos XML e JSON nativos. Reproduzir o documento Canvas gravado em memória sem invocar novamente o código de desenho. A persistência das páginas prontas em arquivo segue o [plano do formato .repdoc](plano-documento-canvas.md).

**B · Escolha por página e conteúdo dinâmico**

- Todas, primeira, última, pares, ímpares e intervalos como `1,3-5`, contando a partir de 1. Numa página única, as condições primeira e última são ambas verdadeiras e a marca é aplicada uma única vez. A numeração acompanha as páginas físicas do documento original, inclusive quando o usuário imprime uma seleção.
- Permitir escolher uma marca nomeada por página ou seção e configurar texto, visibilidade e referência de imagem com parâmetros e expressões de página. Exemplo: o host informa a situação da fatura e o relatório exibe **RASCUNHO** apenas enquanto ela está em elaboração. Resolver os valores ao preparar o documento para que a reabertura e uma segunda exportação reproduzam a mesma marca.
- Definir precedência explícita entre configurações da página, seção e relatório. Cobrir sub-relatórios no mesmo papel, troca de seção e páginas de continuação. Regras que dependem da última página aguardam o total definitivo. As demais continuam compatíveis com o carregamento sob demanda.

**C · Formulários, reutilização e saídas especializadas**

- Formulário pré-impresso com imagem-guia só no Designer ou no Designer, Viewer e PDF, omitida na impressão sobre papel já timbrado. Separar ocultação temporária no editor da regra que acompanha o documento. Permitir edição de uma cópia na prévia quando o aplicativo habilitar esse comando.
- Catálogo reutilizável entre relatórios e composição de múltiplas marcas com ordem explícita. Recurso nomeado do aplicativo, SVG vetorial, imagens resolvidas a partir de parâmetros, deslocamento e repetição em um único eixo. Uma imagem dinâmica deve permanecer disponível na representação preparada.
- Preenchimentos de texto além da cor sólida, inclusive gradiente e padrão, e escrita da direita para a esquerda com validação de caracteres e fontes. Distinguir logotipo decorativo de aviso significativo como **CONFIDENCIAL**. Expor descrição acessível no Viewer e verificar o suporte a marcação semântica antes de anunciar equivalência no PDF.
- Documentar e testar a representação própria de DOCX, XLSX e RDL. O padrão de ícones entrelaçados de dashboards permanece como referência para um produto que ofereça esse tipo de superfície.

## Critérios de aceite

| Contexto | Evidência necessária |
| --- | --- |
| Autoria e persistência (A) | Editar e reabrir no Designer em inglês e pt-BR. Cancelar deve restaurar os valores anteriores. Exemplos compiláveis em Code First, Canvas direto e Canvas fluente devem produzir a mesma página de referência. Uma definição antiga sem marca conserva o resultado anterior. |
| Geometria e camadas (A) | Sobrepor uma faixa opaca ao logotipo e pôr texto à frente da faixa. Verificar ambas as camadas, as duas diagonais em retrato e paisagem, ângulo fixo, margens assimétricas, cinco modos da imagem, PNG com alfa, opacidade de 0% e 100%, mosaico recortado nas bordas e ausência de transformação residual no próximo elemento. |
| Paginação e reprodução (A e B) | Validar fatura de várias páginas, Tablix com continuação horizontal e vertical, duas colunas e papel contínuo. Comparar contagem de páginas e posição do conteúdo com a marca desativada. Reproduzir duas vezes o Canvas gravado e conferir que a função autoral executou uma única vez. Em B, testar página única, impressão parcial e acesso direto à última página. |
| Saídas gráficas (A) | Comparar Viewer SVG e PNG, HTML paginado, PDF e impressão gráfica com a mesma página de referência. Conferir geometria, recorte, opacidade, ordem e seleção do texto do relatório no SVG. Registrar se a impressão usou fila virtual ou impressora física. Verificar que a mesma imagem não é decodificada repetidamente para cada ladrilho do mosaico. |
| Dados e outros formatos (A e C) | Em A, verificar que CSV, Markdown e células de negócio no XLSX não ganhem registros fictícios. JSON de layout representa páginas e primitivas e deve distinguir decoração de conteúdo. Declarar o comportamento observado de cada formato. Em C, validar recursos nativos de Word/Excel, impressão gráfica versus impressoras em modo texto e perdas na interoperabilidade RDL, com diagnóstico no modo estrito. |
| Formulário pré-impresso e acessibilidade (C) | Usar o mesmo relatório para alinhar os campos no Designer, imprimir somente os dados e gerar uma cópia digital com o timbre. Conferir que o leitor de tela reconheça o aviso significativo, sem anunciar cada repetição de um logotipo decorativo. |

A etapa **A** está implementada. Consulte o [guia de autoria e saídas](marca-dagua.md). A [etapa B](plano-p33-marca-dagua.md) está em andamento, com B.1 e B.2 implementadas. A etapa C permanece no roadmap.

Pontos de integração no repositório: [configuração de página](../src/Reporting.Core/Paper/PageSetup.cs), [builder](../src/Reporting.CodeFirst/PageSetupBuilder.cs), [diálogo do Designer](../src/Blazor/Reporting.Designer.Blazor/Features/PageSetup/PageSetupDialog.razor), [Canvas](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Rendering/Reporting.Rendering/Fluent/CanvasPage.cs), [gravação](../src/Reporting.Document/Recording/RecordingRenderingContext.cs), [reprodução](../src/Reporting.Document/Playback/RenderedReportPlayer.cs) e [HTML paginado](../src/Output/Reporting.Output.Html/SvgHtmlExporter.cs).
