# P3.3C · Formulários pré-impressos e marcas reutilizáveis

**Opção B aprovada · C.1 a C.5 implementadas** sobre a [main após o PR #387](https://github.com/afernandes/Omni.Report/commit/6642897eb5b84456a77ecb0b0940c037476a0e61). O escopo de origem está na [etapa C](plano-marca-dagua-p5.md).

## C.1 · Prova de composição

O formulário pertence à folha orientada e fica atrás da marca e dos campos. A imagem de referência permanece editável nos formatos nativos JSON e pacote. O Designer preserva a configuração ao alterar o papel. A guia Formulário permite editar a imagem, a geometria e os destinos. REPX e REPJSON também preservam o formulário. A extensão opcional RDL informa a perda e pode bloquear a exportação.

```csharp
var form = new PageForm(File.ReadAllBytes("invoice.png"))
{
    Area = PageFormArea.Content,
    Destinations = PageFormDestination.Digital
};

var report = ReportBuilder.Create("Invoice")
    .Page(page => page.A4().Landscape().Margins(11, 12, 13, 14).Form(form))
    .Detail(detail => detail.Height(20).Label("Invoice").At(0, 0).Size(40, 8))
    .Build();
var prepared = await report.PaginateAsync();

var sheet = new PhysicalPageSetup(PaperSize.A4, Orientation.Landscape,
    new Thickness(14.Mm(), 11.Mm(), 12.Mm(), 13.Mm())) { Form = form };
using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
recorder.DrawPage(sheet, page => page.Text("Invoice", text => text.Size(40, 8)));
var recorded = recorder.ToRenderedReport();
```

Use `Page` para a folha inteira, `Content` para descontar as margens e `Manual` para definir `X`, `Y`, `Width` e `Height` a partir do canto superior esquerdo da folha. O ajuste preserva a proporção e centraliza por padrão. Use `PreserveAspectRatio = false` para preencher o retângulo por esticamento. O contrato exige folha fixa e retângulo positivo inteiramente contido nela. A verificação inicial do cabeçalho aceita PNG e JPEG comuns até 16 MiB e 40 milhões de pixels. A decodificação gráfica depende do backend.

`DesignOnly` é o padrão. `Digital` inclui prévia e exportação. `All` acrescenta impressão. Também é possível combinar os três destinos por flags. A escolha de papel vale para uma operação de impressão. O host pode vetar a inclusão com `form.Includes(destination, paper, allowed: false)` e omitir o destino no contexto. Essa decisão controla a composição, sem retirar uma imagem já gravada do arquivo.

```csharp
using var bitmap = new SKBitmap(1123, 794);
bitmap.Erase(SKColors.White);
using var canvas = new SKCanvas(bitmap);
using var output = new SkiaCanvasRenderingContext(canvas, 96)
{
    FormDestination = PageFormDestination.Print,
    PaperMode = PaperMode.PreprintedPaper
};
RenderedReportPlayer.PlayPage(prepared.Pages[0], output);
```

O exemplo usa Skia explicitamente. Troque para `PlainPaper` para incluir a imagem disponível ou use `UseDocumentSettings` para respeitar a configuração. Para simular a exportação, use `FormDestination = PageFormDestination.Export` sem sobrescrever o papel. O destino padrão de um contexto gráfico é a exportação. No contexto Skia sobre canvas do aplicativo, atribuir explicitamente `null` a `FormDestination` omite a composição.

## C.2 · Persistência e reprodução

O JSON nativo e o pacote nativo armazenam os bytes no catálogo de recursos. O REPJSON guarda a configuração em `pageSetup.form` e o REPX em `PageSetup/Form`. Os dois preservam a mídia incorporada, a área, a geometria, o ajuste e os destinos. Uma guia usada só para desenhar permanece na definição. Distribua a cópia preparada para omitir essa guia.

| Caminho | Regra |
|---|---|
| Prévia SVG e PNG do Viewer | Usa `Preview`, mesmo quando a exportação está desativada. |
| SVG, HTML baseado em SVG, PNG, TIFF e PDF para download | Usam `Export`. A composição ocorre antes da marca de fundo e das primitivas. |
| PDF para impressão, Windows gráfico, Android e ESC/POS rasterizado | Usam `Print`. A impressão de texto continua sem imagem. |
| JSON de layout | Inclui o objeto `form` para exportação, exceto no modo de textos. |
| CSV, planilhas e Word | Não há reprodução de formulário nesta etapa. |
| RDL opcional | Emite `RDL_PAGE_FORM`. Com `StrictMode = true`, rejeita o arquivo antes da escrita. |

Para aplicar a regra de impressão ao PDF no servidor, use uma configuração por operação. O arquivo PDF gerado já contém a decisão de composição. Imprimir por um leitor externo não altera o fundo.

```csharp
var defaults = new PdfExportOptions();
var download = new SkiaPdfExporter(defaults).ExportToBytes(prepared);
var print = new SkiaPdfExporter(defaults.ForPurpose(PdfPurpose.Print))
    .ExportToBytes(prepared);
```

Para reabrir uma cópia sem dados ou scripts, use `RenderedReportFile.OpenPackage`. A propriedade `Version` informa a versão verificada e `HasPageForms` consulta o índice sem materializar as páginas. O limite padrão de 8 MiB por página soma a página e suas imagens distintas. Para imagens maiores, ajuste `MaxPageBytes` e os limites globais de forma compatível.

```csharp
using var package = RenderedReportFile.OpenPackage("invoice.repdoc", new RepDocLimits
{
    MaxPageBytes = 20 * 1024 * 1024,
    MaxFormBytes = 12 * 1024 * 1024,
    MaxFormPixels = 24_000_000
});
var first = package.GetPage(0);
```

O índice limita os bytes antes da leitura do recurso. A leitura da página confere a integridade dos bytes, o cabeçalho da imagem e as dimensões. As cotas de formulário permitem reduzir os limites de 16 MiB e 40 milhões de pixels. O leitor rejeita referências de formulário em v4 e pacotes v5 sem referência. O tamanho descomprimido do ZIP e o custo de materialização seguem os limites gerais do REPDOC.

**Decisão de formato.** A presença de ao menos um formulário de saída exige REPDOC v5. Leitores v4 recusam a versão. Sem formulário de saída, inclusive no modo de guia exclusiva, a escrita continua em v4. O índice associa `formImageHash` a um recurso compartilhado com o catálogo de imagens da marca. O limite de página inclui os recursos distintos. A leitura confere a referência, o conteúdo e a geometria. A imagem de saída pode ser extraída por quem recebe o arquivo.

Os [testes de saída](../tests/Output/Reporting.Output.Tests/PageFormOutputTests.cs) verificam os destinos individualmente após a reabertura. Os [testes de impressão do Windows](../tests/Printing/Reporting.Printing.WindowsSpooler.Tests/WindowsSpoolerPrinterTests.cs) usam Microsoft Print to PDF para conferir a presença da imagem por folha. A calibração de uma impressora física depende do equipamento e do papel.

A [prova executável](../tests/Reporting.CodeFirst.Tests/PageFormTests.cs) cobre gravação, leitura seletiva, alternância de papel e composição simultânea.

## C.3 · Usar o formulário no Designer

1. Abra **Relatório → Configuração de página → Formulário**. Em telas pequenas, a configuração está em **Mais ações**. Use as setas, Home e End para navegar pelas guias.
2. Escolha um PNG ou JPEG de até 4 MiB. Esse limite se aplica ao envio pelo Designer. Por padrão a imagem fica restrita ao desenho. Substituir a imagem mantém suas configurações. Remover e aplicar retira a imagem da definição.
3. Em **Utilização**, escolha **Papel pré-impresso** para gerar uma cópia digital com o formulário e imprimir só o conteúdo do relatório. Use **Papel branco** para incluir a imagem também na impressão. **Destinos personalizados** permite selecionar prévia, exportação e impressão separadamente.
4. Escolha a folha inteira, a área dentro das margens ou a posição manual. As medidas são em milímetros a partir do canto superior esquerdo da folha orientada. Desmarque **Preservar proporção** para esticar a digitalização. O ajuste de opacidade afeta somente a referência no desenho.
5. Alterne as miniaturas por destino para verificar a presença da imagem. Elas usam os valores fixos e mostram apenas o formulário. A superfície das bandas representa uma ocorrência de cada banda. Confira a prévia com dados reais para conferir repetições, rodapés e dimensões calculadas.
6. Clique em **Aplicar** para registrar todas as mudanças em uma operação. **Cancelar** descarta o rascunho. Ctrl+Z e Ctrl+Y desfazem e refazem a operação. **Exibir → Alternar guia do formulário** altera só a visualização local, sem modificar o arquivo.

### Expressões e Canvas

Em **fx · Expressões da página**, informe valores booleanos para visibilidade e preservação de proporção. No modo manual, X, Y, largura e altura recebem números em milímetros. Use parâmetros declarados e dados da página. Campos de registro ficam fora desse contexto. Os destinos são autorizações fixas. Uma expressão pode suprimir a imagem, sem habilitar um destino excluído. Uma guia exclusiva de desenho não executa expressões.

```csharp
var finalSheet = form with
{
    Area = PageFormArea.Manual,
    Width = Unit.FromMm(90),
    Height = Unit.FromMm(40),
    Expressions = new PageFormExpressions
    {
        Visible = "Page.Number = Page.Total",
        X = "Parameters.Offset"
    }
};

var reportWithForm = ReportBuilder.Create("Receipt")
    .Parameters(p => p.Add("Offset", defaultValue: 7))
    .Page(p => p.A4().Form(finalSheet))
    .Detail(d => d.Height(20).Label("Receipt").At(0, 0).Size(40, 8))
    .Build();
```

No Canvas Low Level, a aplicação fornece os valores por folha antes de desenhar. Assim o pacote de desenho continua independente do motor de expressões. Passe a configuração resolvida ao gravador ou ao dispositivo.

```csharp
var page = PhysicalPageSetup.A4Portrait with { Form = finalSheet };
var resolved = page.ResolveForm(binding => binding switch
{
    "Page.Number = Page.Total" => true,
    "Parameters.Offset" => 7,
    _ => throw new InvalidOperationException("Unknown form binding.")
});
recorder.DrawPage(resolved, canvas => canvas.Text("Receipt", text => text.Size(40, 8)));
```

O REPDOC conserva os resultados por folha. Expressões pendentes impedem a gravação de um formulário de saída. Guarde a definição editável para alterar as fórmulas.

## C.4 · Escolher o papel por operação

No **ReportViewer**, selecione as páginas e clique em **Imprimir**. Quando a seleção contém um formulário disponível para saída, a janela mostra a primeira página afetada. O número identifica a folha ilustrada. A escolha vale para toda a seleção, respeitando a presença de imagem em cada página. Cancelar ou pressionar Esc descarta a escolha. A próxima operação começa com o padrão do host.

| Escolha | Resultado na impressão |
| --- | --- |
| Usar configurações do documento | Cada folha segue seu destino de impressão. |
| Papel branco | Inclui o formulário disponível, mesmo quando o padrão é apenas digital. |
| Papel pré-impresso | Omite o formulário para evitar duplicar o timbre. |

Em **Exportar PDF**, use a configuração de exportação do documento ou **Omitir formulário**. O download nunca força a inclusão de uma imagem excluída da exportação. O Designer oferece as mesmas escolhas na janela de impressão, inclusive ao selecionar PDF como destino. A exportação direta da barra do Designer segue o documento.

A miniatura reflete a composição do formulário antes de eventuais ajustes de papel e escala do driver. A escolha preserva os campos, marcas-d’água, a prévia e o REPDOC. Guias exclusivas de desenho e folhas sem imagem ficam fora da escolha. Em documentos com imagens diferentes, confira cada folha no Designer.

### Serviços, Code First e Canvas Low Level

O mesmo código recebe um REPDOC criado nas três formas de autoria. O exemplo supõe um fluxo aberto, uma impressora registrada e um fluxo de saída. Os índices passados a `PrintPreparedAsync` começam em zero.

```csharp
using var document = RenderedReportFile.OpenPackage(input);
var job = new PrintOptions(printerName) { PaperMode = PaperMode.PreprintedPaper };
var result = await printer.PrintPreparedAsync(document, job, indexes: [0]);
if (!result.Succeeded) throw new InvalidOperationException(result.ErrorMessage);

var defaults = new PdfExportOptions();
await new SkiaPdfExporter(defaults).ExportAsync(document, digitalCopy);

var printPdf = defaults.ForPrinting(PaperMode.PlainPaper);
var withoutForm = defaults with { IncludePageForm = false };
```

Use `printPdf` ou `withoutForm` ao construir outro `SkiaPdfExporter`. Na configuração fluente por exportação, use `pdf => pdf.IncludePageForm(false)`. A composição precede assinatura, validação de arquivo e proteção. PDF/A-2b assinado e PDF protegido são saídas distintas. A seleção de papel não altera permissões nem autorizações.

Defina `ReportViewerOptions.AllowPaperSelection = false` para não perguntar e forneça `PrintOptions.PaperMode` ao Viewer para escolher o papel. Quando o host assume a impressão por `OnPrintRequestedWithoutDriver`, ele controla a escolha. Drivers próprios devem respeitar `PrintOptions.PaperMode`. Fontes preparadas próprias podem expor `HasPageForms` e `HasPageForm(index)` para habilitar a descoberta sem decodificar todas as páginas.

## C.5 · Exemplos, calibração e medidas

### 43 · Nota de entrega

No servidor Blazor de exemplos, abra `/designer`, selecione **43 · Delivery forms** e abra **Prévia**. Confira as duas folhas e o Code 128 de cada remessa. O cabeçalho e os quadros pertencem ao papel. Os campos, o código e o aviso CONFIDENTIAL permanecem na via pré-impressa. A [arte de demonstração](../samples/Reporting.Samples.CodeFirst/Reports/Forms/DeliveryFormArtwork.cs) gera um PNG de 2.970 × 2.100 pixels. Para usar um formulário próprio, substitua a imagem em **Configuração de página → Formulário**.

Compare `/report/delivery-forms` e `/report/delivery-forms-canvas`. No [exemplo 43](../samples/Reporting.Samples.CodeFirst/Reports/Forms/Sample43_DeliveryForms.cs), o detalhe usa coordenadas relativas às margens. O Canvas usa a origem física da folha. Assim, o destinatário em (7, 46) mm no detalhe fica em (22, 58) mm na folha, pois as margens esquerda e superior medem 15 e 12 mm.

Execute a partir da raiz do repositório.

```powershell
dotnet run --project samples/Reporting.Samples.CodeFirst -- --sample 43 out
dotnet run --project samples/Reporting.Samples.CodeFirst -- --sample 44 out
```

Abra `delivery.omnireport` no Designer para editar. O servidor de exemplos fornece os registros fictícios de Orders. Em outro aplicativo, forneça a fonte ou abra `delivery.repdoc` ou `delivery-canvas.repdoc` para reproduzir as páginas prontas. Cada versão produz um SVG da primeira folha e PDFs das duas folhas, com e sem o formulário. O sufixo `-preprinted` identifica a via para papel timbrado.

### 44 · Calibração física

Abra **44 · Print calibration** no Designer, acesse `/report/print-calibration` ou imprima `calibration.pdf`. Use A4 retrato, escala real de 100% e desative o ajuste à página. A [folha](../samples/Reporting.Samples.CodeFirst/Reports/Forms/Sample44_PrintCalibration.cs) possui quatro cruzes. Meça de centro a centro.

1. As cruzes adjacentes devem ficar a 100 mm tanto na horizontal quanto na vertical. Se a distância variar, confira o papel, a escala e o driver.
2. A cruz superior esquerda deve ficar a 50 mm da esquerda e 80 mm do topo. Se a distância entre cruzes estiver correta, registre o deslocamento da origem em cada eixo.
3. Repita na bandeja de produção e registre a variação entre folhas. A calibração física depende do modelo e da alimentação. A medição digital não homologa a impressora.

Os [testes de coordenadas e PDF](../tests/Output/Reporting.Output.Pdf.Tests/DeliveryFormTests.cs) usam tolerância de 0,1 mm para as posições de texto das duas autorias e os centros das cruzes. O [teste gráfico](../tests/Rendering/Reporting.Rendering.Gdi.Tests/DeliveryFormGraphicsTests.cs) verifica as dimensões do SVG e a presença da imagem. No PNG do Skia e no bitmap GDI a 127 dpi, o início do cabeçalho deve ficar em (75, 60) pixels com tolerância de um pixel. Essas verificações cobrem pontos de referência, sem exigir igualdade de antialiasing de todos os glifos.

### Custo do formulário no REPDOC

```powershell
$env:DOTNET_TieredCompilation = "0"
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --page-forms
```

O [benchmark](../benchmarks/Reporting.Benchmarks/PageFormMeasurement.cs) alterna as duas folhas do Canvas e renumera as páginas antes da medição. Compara as mesmas páginas com e sem imagem, aquece cada cenário e imprime três amostras em CSV. Medianas locais em Windows e .NET 10, usando fluxo em memória.

| Páginas | Formulário | Arquivo (bytes) | Gravar (ms) | Abrir índice (ms) | Ler última (ms) | Alocações (bytes) |
|---:|:---:|---:|---:|---:|---:|---:|
| 1 | Não | 1.719 | 0,322 | 0,093 | 0,198 | 77.376 |
| 1 | Sim | 37.553 | 2,351 | 0,177 | 0,664 | 267.640 |
| 100 | Não | 105.814 | 21,854 | 0,833 | 0,316 | 3.310.232 |
| 100 | Sim | 147.426 | 20,619 | 0,969 | 0,624 | 3.757.352 |
| 1.000 | Não | 1.053.953 | 146,065 | 5,279 | 0,264 | 34.147.776 |
| 1.000 | Sim | 1.147.649 | 149,808 | 6,699 | 0,525 | 35.580.248 |

A imagem de 63.258 bytes ficou em uma única entrada em cada pacote com formulário. As referências por página também ocupam espaço. Em 1.000 páginas o acréscimo total foi de 93.696 bytes. As alocações são cumulativas na thread durante gravação, abertura e leitura seletiva. A medição exclui autoria, paginação, rasterização e disco. Os tempos variam com o ambiente e a compressibilidade dos dados.

### Consumidores independentes

Em dois aplicativos .NET 10 externos à solução, use apenas os pacotes necessários. A validação usou pacotes locais sem publicação.

| Referência direta | Dependências Omni adicionais | Verificação |
|---|---|---|
| `AndersonN.Omni.Report.Document` | Drawing e Canvas | Gravar e reabrir REPDOC v5 e consultar o índice |
| `AndersonN.Omni.Report.Output.Pdf` | Drawing, Canvas, Document, Output e Rendering.Skia | Reabrir as duas versões do exemplo 43 e gerar cópias com e sem formulário |

Nenhum desses consumidores requer Core, Layout, Designer ou Viewer. A aplicação que desenha o relatório com Canvas precisa fornecer um medidor de texto quando usar o gravador.

## Caso de aceite

Uma empresa usa papel com logotipo, quadros e linhas previamente impressos. O autor posiciona nome, valores e código de barras sobre uma digitalização da folha. A cópia digital precisa do formulário. A impressora de papel timbrado recebe só os campos e os avisos aplicáveis. Uma impressora com papel branco deve poder incluir o fundo na mesma operação, sem salvar outra definição.

Teste decisivo: preparar uma vez, fechar a aplicação, reabrir o REPDOC sem a fonte de dados, alternar entre esses destinos e repetir em ordem inversa. O texto, o número de páginas, a posição dos campos, os links e uma marca dinâmica de confidencialidade permanecem iguais. Apenas a composição do formulário muda.

## Referências comparadas

Pesquisa documental de APIs e manuais. Não houve ensaio lado a lado com instalações dos concorrentes. Uma função de guia em tempo de desenho não comprova que o fabricante permite mudar a impressão depois de reabrir um documento preparado.

| Motor | Comportamento documentado | Decisão para o Omni.Report |
|---|---|---|
| [Telerik Reporting](https://www.telerik.com/products/reporting/documentation/styling/rendering-and-paging/watermarks) | BackgroundOverlay ocupa a página física, ignora margens e inicia com RenderInReportDocument desativado. Aceita imagem, dimensionamento, opacidade e regras de página. | Melhor referência para o padrão seguro de guia e para a origem da folha. |
| [DevExpress Reporting](https://docs.devexpress.com/eud/eud-for-devexpress-reports/reporting-for-desktop/report-designer/report-designer-for-winforms/add-extra-information/add-watermarks-to-a-report) | Exibe a imagem de um formulário na superfície de desenho pelo menu de visualização. Admite seleção por expressão e configurações de acessibilidade. | Separar a ação temporária de mostrar o molde da configuração persistida. |
| [FastReport .NET](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Watermark.html) e [prévia](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/PreviewPrintExport.html) | Marca de página com imagem e texto. Há comando de marca na prévia. | Preservar a edição centralizada na página. Em evolução posterior, permitir cópia de trabalho na prévia se o host autorizar. |
| [Stimulsoft](https://www.stimulsoft.com/documentation/en/user-manual/report_internals_watermarks_watermark_property.htm) | Controla separadamente imagem e texto, frente, fundo e repetição. | Não ocultar um aviso quando se omite o papel timbrado. |
| [SSRS](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/add-a-background-image-report-builder-and-ssrs) | Uma imagem pode pertencer ao fundo do corpo ou de um item. | Não presumir equivalência entre corpo e página física ao intercambiar RDL. |

## Pontos de integração verificados

- [PhysicalPageSetup](../src/Reporting.Drawing/Paper/PhysicalPageSetup.cs) é compartilhado pelos caminhos de desenho. [PageWatermark](../src/Reporting.Drawing/Paper/PageWatermark.cs) comporta uma imagem e um texto. [WatermarkPolicy](../src/Reporting.Core/Paper/Watermarks/WatermarkPolicy.cs) já tem marcas nomeadas, regras e imagens locais. A [passagem de paginação](../src/Reporting.Layout/Pagination/WatermarkPass.cs) resolve a marca da folha. Substituir essa imagem pelo formulário eliminaria um recurso que já existe.
- [RenderedPage](../src/Reporting.Document/RenderedPage.cs) contém a configuração física e as primitivas. A altura do rolo é resolvida pelo conteúdo. Uma guia não pode alterar esse cálculo. O [gravador v4](../src/Reporting.Document/Serialization/Package/PackageWriter.cs) separa a imagem de marca, e o [leitor](../src/Reporting.Document/Serialization/Package/PackageReader.cs) confere entradas, descritores e orçamentos. Um segundo recurso precisa de representação explícita.
- [BrowserReportOutput](../src/Blazor/Reporting.Viewer.Blazor/Output/BrowserReportOutput.cs) distingue [PdfPurpose.Print e Download](../src/Output/Reporting.Output.Pdf/Profiles/PdfPurpose.cs). O [Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs) também despacha para impressoras registradas. O formato PDF sozinho não identifica a intenção.
- [WatermarkLayout](../src/Rendering/Reporting.Canvas/WatermarkLayout.cs) já calcula áreas e posição. A [matriz das saídas](marca-dagua.md#saídas) distingue renderização gráfica, dados e avisos de intercâmbio. Preservar a [extensão RDL opcional](../src/Reporting.Serialization.Rdl/RdlExporter.cs).

## Alternativas

| Opção | Vantagem | Custo e risco |
|---|---|---|
| A. Adicionar destinos à imagem da marca atual | Mudança pequena | Disputa a única imagem da marca e mistura o aviso com o papel. |
| **B. Formulário independente na configuração física** | Uma imagem adicional com dimensões físicas e política própria. Reaproveita o desenho e permite mudar o destino depois de preparar. | Exige persistência, validação e propagação explícita da intenção em todos os caminhos gráficos. |
| C. Generalizar toda a página para uma coleção arbitrária de camadas | Permite fundos, carimbos e múltiplas marcas ordenadas | Maior impacto no contrato, na edição e nos exportadores. Avaliar depois da comprovação do caso de uso. |

**Recomendação B.** Separar o formulário da marca sem criar um novo motor de desenho, provedor de cache, banco ou pacote obrigatório. A aplicação que já utiliza Canvas continua sem dependência do Core. Não instalar infraestrutura quando a configuração estiver ausente.

## Contrato proposto

1. Adicionar `PhysicalPageSetup.Form` opcional do tipo `PageForm` em Drawing. Para a primeira versão, uma imagem PNG/JPEG incorporada, origem na folha orientada, `X`, `Y`, `Width` e `Height` nas unidades existentes. Reusar a representação de imagem e a matemática de escala e alinhamento compatíveis. Validar dimensões, proporção, limites e recorte. Não inferir a posição física apenas pelo DPI do scanner.
2. Oferecer três predefinições de interface e uma configuração avançada de destinos. Internamente distinguir visualização, exportação gráfica e impressão. Uma guia exclusiva de autoria fica na definição editável. Removê-la antes de criar páginas preparadas no fluxo de bandas e no Canvas. Não contar com o exportador para esconder esses bytes. No modo digital a imagem integra o documento e pode ser extraída por quem tem acesso ao arquivo.
3. A política de saída é resolvida por operação. Para imprimir, oferecer `UseDocumentSettings`, `PlainPaper` e `PreprintedPaper`, respeitando restrições do host e disponibilidade da imagem. Uma opção de impressão não transforma uma guia de autoria em conteúdo. Manter o padrão do documento quando não houver escolha. Marcas comuns permanecem independentes.
4. O adaptador de destino recebe a intenção, resolve a configuração efetiva sem mutar a página e compõe formulário, marca de fundo, primitivas e marca de frente, nessa ordem. Incluir o destino nas decisões de reaproveitamento de imagens locais. Não reaproveitar a rasterização do Viewer para imprimir em papel timbrado. Não alterar páginas originais nem reexecutar script ou consulta.
5. `fx` nas propriedades de autoria conforme as fases existentes. Resolver recursos e geometria por página quando aplicável. Aceitar chaves autorizadas e valores tipados. Não permitir que uma expressão torne uma guia exclusiva de autoria disponível na saída ou sobrescreva uma restrição do host. Persistir o resultado necessário, sem referência a serviço externo no REPDOC.
6. O REPDOC deve continuar indexado. Testar um descritor de recurso opcional com deduplicação por conteúdo e limites de bytes, pixels, expansão e quantidade de referências. Decidir o número da versão antes da integração. Se um leitor atual puder ignorar o formulário silenciosamente, exigir revisão identificável para documentos que o contenham. Manter a escrita v4 para documentos sem esse recurso. Documentar diagnósticos para leitores antigos. Não incorporar PNG repetido em todas as páginas para contornar o contrato.

### Comportamento inicial

| Predefinição | Designer | Viewer e prévia | PDF salvo e saídas gráficas | Impressão gráfica padrão | Imagem no REPDOC |
|---|---|---|---|---|---|
| Apenas guia (padrão ao inserir) | Sim | Não | Não | Não | Não |
| Papel pré-impresso com cópia digital | Sim | Sim | Sim | Não | Sim |
| Papel branco com formulário | Sim | Sim | Sim | Sim | Sim |

Imprimir pelo Viewer via PDF usa a coluna de impressão. Um PDF baixado e impresso por um leitor externo contém o que foi exportado. Para essa situação, oferecer a cópia sem formulário explicitamente. Compor antes da validação PDF/A, da assinatura ou da proteção. Nunca transformar os bytes finais assinados. Nos formatos analíticos, CSV, XLSX de dados e impressão em modo texto, manter apenas os dados. Documentar suporte e perdas para JSON de layout, DOCX, XLSX de layout e RDL. Bloquear conversões com perda em RDL estrito. Não prometer suporte a PDF como imagem de entrada, AcroForms ou marcação PDF acessível nesta primeira entrega.

## Experiência de autoria

Em **Configuração de página → Formulário**, ao lado de Papel e Marca-d’água, mostrar imagem, tamanho do papel, posicionamento em milímetros e miniatura por destino. Usar a mesma linguagem visual dos campos da Caixa de ferramentas. Indicar cortes e alterações de proporção. Incluir opções de ajustar à folha ou área útil, manter proporção, restaurar e remover. A guia não captura cliques, arraste ou seleção de componentes.

Em **Exibir → Mostrar formulário**, alternar localmente a referência sem sujar a definição. A opacidade da guia de trabalho é independente da cópia final. O Designer de bandas inclui cabeçalhos de edição, repetições e alturas variáveis. Projetar a imagem em coordenadas da página, sem contar os separadores da interface como milímetros impressos. Para conteúdo dinâmico, mostrar o resultado físico na prévia com dados e informar quando não for possível garantir alinhamento no desenho. Não introduzir um novo tipo de banda.

No Viewer, oferecer a escolha de papel no ato de imprimir apenas quando houver formulário disponível e o host permitir. O aplicativo pode definir a escolha por chamada, inclusive em serviço sem interface. Uma correção física da impressora deve pertencer ao perfil do dispositivo, sem deslocar os dados em PDF ou modificar o relatório para todos os usuários.

## Etapas para aprovação

| Etapa | Entregas | Critério de aceite |
|---|---|---|
| C.1 · Contrato e prova vertical | 1. Modelo e unidades. 2. Política de destinos. 3. Code First e Canvas. 4. Protótipo de persistência e decisão de versão. 5. Teste com marca simultânea. | Uma preparação produz variantes com e sem fundo, inclusive depois de reabrir. Uma guia exclusiva não deixa bytes no pacote. |
| C.2 · Persistência e reprodução | 1. Definições nativas e REPX/REPJSON. 2. Escrita e leitura indexada. 3. Deduplicação e validação. 4. Exportadores e impressão gráfica. 5. RDL opcional e diagnósticos. | Leitura independente, preservação das regras e nenhuma perda silenciosa. Arquivos sem formulário preservam o contrato vigente. |
| C.3 · Designer | 1. Guia e imagem. 2. Posição, ajuste e fx. 3. Referência na área das bandas. 4. Miniaturas por destino e alertas. 5. Desfazer, refazer, reabrir, teclado e localização. | Reproduzir o exemplo por interface e código. Validar no navegador em painel estreito, desktop e temas claro e escuro. |
| C.4 · Viewer e impressão | 1. Escolha por operação. 2. PDF de impressão e de download. 3. Impressoras registradas e serviço. 4. Seleções, miniaturas e concorrência. 5. PDF/A, proteção e assinatura. | Executar operações alternadas e simultâneas com o mesmo REPDOC. Imprimir sem duplicar o timbre e manter a cópia digital completa. |
| C.5 · Exemplos e aceite | 1. Formulário comercial nas três autorias. 2. Folha de calibração com réguas e cruzes. 3. Comparação visual e coordenadas. 4. Cargas de 1, 100 e 1.000 páginas com imagem repetida. 5. Documentação e consumidores mínimos. | Comparar SVG, PNG, PDF, Skia, GDI e impressão virtual. Verificar bytes por recurso, custo de abertura e fidelidade. Homologação física por modelo de impressora separada. |

O aceite digital da C.5 cobre as três autorias, a folha de calibração e a impressão virtual. O logotipo faz parte da arte pré-impressa no exemplo 43. Os testes da C.1 cobrem a composição com imagem independente e marca dinâmica.

### Continuação do escopo original sob aprovação específica

- **C.6 · Catálogo reutilizável**. Compartilhar recursos e predefinições entre relatórios pelo host, com chave, revisão e cópia incorporada no momento da preparação. Tratar colisões, reabertura sem provedor e alterações da identidade da empresa.
- **C.7 · Composição e recursos**. Múltiplas marcas ordenadas, SVG vetorial validado, imagem por parâmetro e repetição em um eixo. Retomar a opção C com dados de desempenho.
- **C.8 · Edição e acessibilidade**. Cópia editável na prévia sob autorização, descrição semântica para avisos e tratamento decorativo para o restante. Avaliar gradientes, padrões e escrita bidirecional junto com a P3.6F. Verificar separadamente o que DOCX, XLSX e PDF conseguem representar.
