# PDF corporativo · geração e validação

O perfil padrão continua sendo PDF comum. Use PDF/A-2b para arquivamento visual. O perfil pertence à operação de saída e não muda o relatório nem o REPDOC. Gerar com esse perfil não certifica qualquer documento. Para exigir conformidade, valide os bytes finais de cada arquivo.

## Configurar um arquivo por vez · P2.3D.1

Com `Reporting.Output.Pdf`, defina os padrões uma vez. A chamada que gera o arquivo pode substituir somente os campos necessários. A prioridade é ajuste do arquivo, padrão do host e padrão da biblioteca. Restrições do host continuam obrigatórias.

```csharp
var defaults = new PdfOptionsBuilder()
    .Defaults(pdf => pdf.Author("Accounting").Creator("Point of sale").ImageQuality(90, 300))
    .Profile(PdfProfile.Standard, allowSelection: true)
    .Build();

var exporter = new SkiaPdfExporter(defaults);
await exporter.ExportAsync(report, reviewStream, pdf => pdf
    .Title("Invoice 1024 - Review")
    .Metadata(subject: "Internal review")
    .Keywords("invoice", "review")
    .ImageQuality(80), cancellationToken);

await exporter.ExportAsync(report, originalStream, cancellationToken);
```

A primeira via mantém o autor, o criador e o limite de 300 dpi. A segunda volta à qualidade 90 e usa o nome do relatório como título. As duas chamadas podem compartilhar o exportador com fluxos distintos. Cada operação recebe seu próprio construtor de opções. Não o armazene nem o modifique depois de concluir a configuração.

- `Metadata` preserva campos omitidos ou nulos. Use os métodos individuais, como `Author(null)`, para retirar uma substituição herdada. `Title(null)` restaura o título derivado do documento.
- `ImageQuality` ativa a compressão. Use `CompressImages(false)` para desativá-la, `MaxImageDpi(null)` para remover o limite de resolução e `SubsetFonts(false)` para solicitar fontes completas. `CreationDate` recebe `DateTimeOffset?` e converte a data para UTC.
- `Profile(PdfProfile.PdfA2b)` exige que o perfil já esteja selecionado ou que o host permita a troca. O validador de arquivos, os limites de validação e as regras de impressão pertencem ao host.
- `defaults.ForExport(configure)` retorna opções imutáveis. `exporter.WithOptions(configure)` retorna um exportador configurado para a operação. Na integração via DI, a capacidade de configuração é identificada por `IConfigurablePdfExporter`. Um exportador personalizado sem essa capacidade ainda aceita mudança de nome e cancelamento. Ajustes de PDF incompatíveis interrompem o download.

### REPDOC e Canvas Low Level

Com `Reporting.Layout` e `Reporting.Output`, abra um REPDOC já preparado e escolha as páginas originais. Para o Canvas direto, configure antes do primeiro desenho. O exemplo também mostra como reproduzir uma página já gravada.

```csharp
using var package = RenderedReportFile.OpenPackage(input);
await exporter.ExportAsync(package, selectedStream, pdf => pdf.Title("Order - Page 1"),
    cancellationToken, selection: PageRange.Parse("1"));

using (var context = defaults.CreateCanvasContext(canvasStream, "Order",
    pdf => pdf.Title("Order - Copy"), leaveOpen: true))
{
    RenderedReportPlayer.PlayPage(report.Pages[0], context);
}
```

O limite de resolução também se aplica às imagens e marcas-d’água do Canvas direto. A otimização de fontes por análise de todos os textos (`SubsetFonts`) é exclusiva do exportador de páginas preparadas. No desenho direto, o Skia gerencia a incorporação das fontes. Se o perfil exigir validação externa, use o fluxo de exportação preparado para validar o arquivo completo. Para [assinatura](assinatura-pdf.md), importe `Reporting.Output.Pdf.Signing` e use a mesma configuração em `SignedPdfExporter.ExportAsync` ou após a ação de desenho em `DrawAsync`. A assinatura cobre os metadados finais. A autorização continua vinculada ao documento original.

### Designer, ReportViewer e CanvasViewer

No Blazor, importe `Reporting.Viewer.Blazor` e associe os eventos ao `ReportDesigner` ou ao `ReportViewer`. O exemplo CanvasViewer usa esse mesmo Viewer.

```razor
<ReportViewer Report="_report" OnExporting="BeforeExport" OnPdfExporting="BeforePdf" />
```

No arquivo de código do componente, use o primeiro evento para decisões comuns aos downloads e o segundo para os ajustes de PDF. Ambos aceitam métodos assíncronos.

```csharp
private static void BeforeExport(ReportExportingEventArgs args)
{
    if (args.PageCount == 0)
        args.Cancel = true;
}

private static void BeforePdf(PdfExportingEventArgs args)
{
    args.CancellationToken.ThrowIfCancellationRequested();
    args.FileName = args.IsSigned ? "invoice-1024-signed.pdf" : "invoice-1024.pdf";
    args.Options.Title("Invoice 1024").Subject("Sales");
}
```

O evento geral ocorre primeiro. Se ele cancelar, o evento específico não é chamado. Ambos podem cancelar antes da geração do arquivo. A prévia e a impressão pelo navegador não disparam esses eventos. O nome do download é independente do título interno. Consulte `DocumentName`, `PageCount` e `Selection` para conhecer o documento e o intervalo. No evento de PDF, `Profile` identifica o perfil solicitado inicialmente. Preserve o sufixo de assinatura ao personalizar o nome se quiser diferenciar as vias.

Para senhas e permissões por arquivo, consulte a [integração opcional de proteção D.2](protecao-pdf.md).

## Habilitar no host

Com a integração ASP.NET Core e o pacote de saída PDF, importe `Reporting.Hosting` e `Reporting.Output.Pdf`.

```csharp
services.AddReporting(reporting => reporting.UsePdfOutput(pdf => pdf
    .Profile(PdfProfile.Standard, allowSelection: true)
    .Metadata(author: "Operations")
    .BrowserPrinting(true)));
```

No host Blazor sem esse construtor, registre as mesmas opções e o exportador antes dos exportadores padrão, como no [exemplo Blazor Server](../samples/Reporting.Samples.BlazorServer/Program.cs).

```csharp
var options = new PdfOptionsBuilder()
    .Profile(PdfProfile.Standard, allowSelection: true)
    .Build();
services.AddSingleton(options);
services.AddSingleton<Reporting.Output.IReportExporter>(new SkiaPdfExporter(options));
```

- No Designer, abra a prévia. A ação principal usa o perfil do host. Na seta ao lado, escolha **PDF/A-2b · Arquivamento** para baixar uma cópia.
- No Viewer e no CanvasViewer, selecione o perfil pela seta e acione o botão com o nome do perfil. Pelo teclado use Tab, as setas e Enter. A seleção não altera o registro compartilhado.
- Para fixar o download de arquivo, use `.Profile(PdfProfile.PdfA2b)` sem liberar seleção. O diálogo de impressão do navegador usa PDF comum. Para impedir essa cópia, use `.BrowserPrinting(false)`. Salvar como PDF pelo diálogo do Designer usa o perfil de download do host. Impressoras nativas têm política própria.
- O host decide as permissões. Em aplicações com políticas por usuário, resolva a fábrica do Viewer e o exportador do Designer no escopo autorizado. Não compartilhe opções específicas de usuário em singleton. Uma implementação personalizada de `IPdfExporterFactory` deve respeitar a política também em `CreatePrintPdf`. Um decorador pode implementar `IPageReportExporter` para manter a exportação incremental e `IProfiledPdfExporter` para permitir a escolha.

## Code First, Canvas e REPDOC

Para um `RenderedReport` obtido por paginação ou gravação de Canvas, use o mesmo exportador. O exemplo completo está em [PdfArchiveExamples.cs](../samples/Reporting.Samples.CodeFirst/Reports/PdfArchiveExamples.cs).

```csharp
var options = new PdfExportOptions { Profile = PdfProfile.PdfA2b };
var exporter = new SkiaPdfExporter(options);
await exporter.ExportAsync(report, destination, cancellationToken);
```

Para gerar diretamente, sem materializar o documento, desenhe no contexto retornado por `options.CreateCanvasContext(destination, "Invoice", leaveOpen: true)` e encerre o contexto antes de ler o PDF. No projeto mínimo, use `SkiaPdfRenderingContext` com `new SKDocumentPdfMetadata { PdfA = true }` sem adicionar o pacote de saída. O caminho direto compartilha o perfil nativo. A coleta prévia de glifos, a política de resolução das imagens, as anotações de navegação do exportador e a validação obrigatória exigem o caminho gravado. Confira disponibilidade, cobertura e permissão de incorporação das fontes no servidor.

## Exigir validação no servidor

Passe uma implementação confiável de `IPdfArchiveValidator` a `.VerifyArchives(validator, maxBytes)`. Resolva o serviço obrigatório com `GetRequiredService`. O método rejeita uma referência nula. Sem essa configuração há geração direta, sem execução automática do veraPDF em produção.

O exportador prepara o PDF/A em arquivo temporário exclusivo com limite de 256 MiB por padrão. Depois do fechamento, o validador recebe o fluxo emprestado, somente leitura e posicionado no início. Valide como 2b, observe o cancelamento e só retorne verdadeiro se o documento completo passar. Não retenha o fluxo. Defina tempo máximo no provedor. Recusa, erro, cancelamento na validação ou excesso de tamanho impedem a entrega e liberam o arquivo. Uma falha posterior durante a cópia ao destino pode deixar bytes parciais. Para publicação atômica, publique apenas após concluir a cópia. O Canvas direto e a execução local em WebAssembly não oferecem essa verificação obrigatória. Use o exportador no servidor.

## Reprodução

Com .NET 10, Python 3 e Java no PATH, execute na raiz do repositório.

```sh
python tools/quality/pdf_archive.py
```

O teste baixa o instalador oficial do [veraPDF](https://software.verapdf.org/rel/1.30/), verifica os hashes e extrai somente o CLI 1.30.4. Para trabalho offline, informe `--jar caminho/verify.jar`. Use `--corpus pasta` para validar uma geração anterior. O teste confere cada resultado XML, o perfil e a lista de arquivos. Há nove positivos e um controle negativo por plataforma.

A geração local no Windows e no Ubuntu via WSL passou nos nove casos em cada ambiente. O veraPDF rodou no Windows sobre os dois conjuntos. O PDF comum falhou no perfil 2b conforme esperado. O conjunto cobre vendas, marca-d’água com imagem e transparência, papel contínuo, hiperlink interno, matriz, PDF417, Canvas gravado e direto e páginas 2–3 de um REPDOC v4. No Edge, os downloads da prévia e do Viewer passaram em inglês e pt-BR, com teclado e painel de 390 px. O CanvasViewer reabriu o REPDOC e entregou o PDF/A aprovado sem executar o desenho (contador de gerações em zero). No exemplo 40, o PDFium renderizou as páginas em escala 3. A comparação dos pixels coincidiu com a referência PDF comum nas três autorias, nos downloads dos dois idiomas, no CanvasViewer e no intervalo 2–3. O ZXing reconheceu o PDF417 em todas as páginas comparadas. Essa verificação de imagem cobre o exemplo de transporte. A configuração de CI executa a validação nos dois sistemas.

## Desempenho local

REPDOC v4 com texto formatado, 100 mil registros e 2.273 páginas. Execute a compilação Release e use o executável de benchmarks com `--repdoc rich 100000 large.repdoc`, depois `--pdf-pages indexed large.repdoc ordinary.pdf` ou `--pdf-pages indexed-archive large.repdoc archive.pdf`. Use um nome de saída novo por rodada. Descarte o aquecimento e compare a mediana de três processos por cenário. O limite de materialização foi de um byte. A exportação fez duas passagens de 2.273 páginas, sem temporário adicional do exportador e sem verificador síncrono. A primeira escrita mede a chamada ao fluxo, não a chegada ao navegador.

| Cenário | Primeira escrita | Total | Pico gerenciado | Pico privado | Pico residente | Alocações totais | PDF |
|---|---:|---:|---:|---:|---:|---:|---:|
| PDF anterior | sem medição | 20,243 s | 19.122.864 B | 47.816.704 B | 86.151.168 B | 3.503.970.832 B | 4.216.381 B |
| PDF comum | 7,926 s | 15,193 s | 19.233.960 B | 55.439.360 B | 91.697.152 B | 3.503.853.392 B | 4.216.381 B |
| PDF/A-2b | 6,980 s | 14,736 s | 19.250.264 B | 55.484.416 B | 91.308.032 B | 3.503.896.416 B | 4.220.918 B |

Os tempos variaram com a carga da máquina. A mediana do pico privado do PDF comum aumentou 15,9%, acima do limite de investigação de 10%. O pico gerenciado variou menos de 1%. A estimativa fora do GC passou de 26,8 para 33,2 MB. Ela inclui o runtime e o alocador. Para investigar, recompilamos a referência `1b9c397` em diretório isolado e intercalamos os executáveis com o mesmo arquivo de entrada, um aquecimento por versão e mais três processos por versão.

| PDF comum, mediana intercalada | Tempo total | Pico privado | Pico residente | Alocações |
|---|---:|---:|---:|---:|
| Referência | 23,484 s | 46.346.240 B | 84.893.696 B | 3.504.898.504 B |
| Atual | 23,049 s | 47.177.728 B | 85.016.576 B | 3.504.826.632 B |

A diferença de pico privado foi de +1,8% e a de tempo de −1,9%. O tamanho permaneceu em 4.216.381 bytes. O aumento acima de 10% não se repetiu. A causa da variação inicial não foi isolada. Convém acompanhar em máquina dedicada antes de afirmar ganho ou regressão permanente.

O veraPDF aprovou o arquivo grande. Em ensaio separado, o cancelamento na entrada do verificador do host, após preparar 4.220.918 bytes, deixou zero bytes no destino e zero arquivos temporários remanescentes. A medição não inclui custo de assinatura, proteção ou acessibilidade. Essas etapas permanecem no [plano](plano-p2-3-pdf-corporativo.md).
