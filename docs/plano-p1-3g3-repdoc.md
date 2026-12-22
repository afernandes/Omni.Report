# P1.3G.3 · Documentos preparados com acesso por página

**Opção B aprovada · G.3A a G.3D implementadas em 17/12/2026.** Consulte o [contrato atual e os exemplos do REPDOC v4](plano-documento-canvas.md). A extensão e os modelos físicos foram preservados. A política do cache temporário permanece independente.

## Diagnóstico anterior ao v3 na [base faeb155](https://github.com/afernandes/Omni.Report/tree/faeb155978650690024328aba495c5b3558893af)

- [RenderedReportFile](https://github.com/afernandes/Omni.Report/blob/faeb155978650690024328aba495c5b3558893af/src/Reporting.Document/Serialization/RenderedReportFile.cs#L19) valida e serializa o documento inteiro. O escritor usa JSON UTF-8 v1 ou v2 conforme a presença de linhas compostas. A gravação por caminho já usa arquivo temporário e substituição ao final.
- [Load](https://github.com/afernandes/Omni.Report/blob/faeb155978650690024328aba495c5b3558893af/src/Reporting.Document/Serialization/RenderedReportFile.cs#L48) copia a entrada para memória, desserializa todas as páginas e valida o conjunto. O limite padrão é 32 MiB. O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/Components/PackingSlipViewer.razor.cs#L62) ainda cria outra cópia do upload. Aumentar o limite sozinho permite alocar mais memória antes da primeira página.
- [PreparedReport](../src/Reporting.Layout/PreparedReport.cs#L74) já oferece seleção preguiçosa, seções, cancelamento e leitores que sobrevivem ao descarte do dono. Seu arquivo privado temporário usa acesso aleatório, limite padrão de 256 MiB e [metadados de fluxo](../src/Reporting.Layout/Internal/Prepared/PreparedPageCache.cs). Esse arquivo é descartável e possui contrato diferente do documento portátil.
- [IPreparedPageSource](../src/Reporting.Document/Pages/IPreparedPageSource.cs) e [IRenderedPageReader](../src/Reporting.Document/Pages/IRenderedPageReader.cs) já vivem em Reporting.Document. Preservar o uso do Canvas sem referenciar Reporting.Core, Reporting.Layout ou Reporting.Serialization.
- O [cache visual](../src/Blazor/Reporting.Viewer.Blazor/ViewerPageCache.cs) e as miniaturas conhecem PreparedReport. A busca já admite IPreparedPageSource. [Exportadores](../src/Output/Reporting.Output/ReportExporterExtensions.cs#L69) e [impressoras](../src/Printing/Reporting.Printing/ReportPrinterExtensions.cs#L10) abrem seleções. JSON, [PDF desde a P2.1A](benchmarks.md#pdf-incremental-por-página), WindowsSpooler e ESC/POS possuem caminhos por página. Adaptadores convencionais, incluindo XLSX, materializam a seleção.

## Comparação com os concorrentes

| Motor | Evidência pública | Aplicação no Omni.Report |
|---|---|---|
| FastReport .NET | [FPX](https://www.fast-report.com/public_download/docs/OnlineDesigner/online/en/UserManual/en-US/Export/Saving_in_FPX_format.html) salva a prévia. Na edição aberta, [PreparedPages.Save](https://github.com/FastReports/FastReport/blob/master/FastReport.Base/Preview/PreparedPages.cs#L432) escreve XML e aplica opcionalmente o [compressor GZip](https://github.com/FastReports/FastReport/blob/master/FastReport.Base/Utils/Compressor.cs). O [cache em arquivo](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/TheReport/ReportProperties.html) atende à preparação. | Separar a escolha de compactação da política de memória. O código aberto consultado não comprova ZIP com uma entrada por página. |
| DevExpress | [PRNX](https://docs.devexpress.com/XtraReports/5157/feature-guide-to-devexpress-reports/store-and-distribute-reports/store-report-layouts-and-documents/store-report-documents) armazena XML compactado com imagens incorporadas. [CachedReportSource](https://docs.devexpress.com/XtraReports/400038/feature-guide-to-devexpress-reports/store-and-distribute-reports/export-reports/export-large-reports) armazena páginas geradas para relatórios grandes. | Manter um documento autônomo e um contrato de acesso a páginas reutilizável por diferentes armazenamentos. |
| Telerik Reporting | [TRDP](https://www.telerik.com/products/reporting/documentation/embedding-reports/program-the-report-definition/serialize-report-definition-in-xml) empacota definição e recursos. Há [cache de páginas e recursos](https://www.telerik.com/products/reporting/documentation/embedding-reports/cache-management/overview) e [consulta de página por REST](https://www.telerik.com/products/reporting/documentation/embedding-reports/host-the-report-engine-remotely/rest-api-reference/documents-api/get-document-page). | TRDP equivale conceitualmente ao .omnireport. A referência para o .repdoc é o contrato de acesso à página. |
| Stimulsoft | O [manual](https://www.stimulsoft.com/manuals/Stimulsoft_Reports_and_Dashboards_User_Manual.En.pdf) distingue MDC (renderizado), MDZ (compactado) e MDX (criptografado). O [Viewer Blazor](https://www.stimulsoft.com/en/documentation/online/programming-manual/reports_web_blazor_using_web_viewer_showing_reports.htm) recebe o relatório já renderizado. | Abrir o resultado sem executar a definição. Tratar criptografia e assinatura em uma decisão própria. |

As fontes descrevem produtos e APIs. Não foi medido o desempenho desses produtos nem confirmado que os arquivos proprietários suportam acesso aleatório interno. A escolha de granularidade abaixo resulta das medições locais.

## Experimento de viabilidade

Reprodução exploratória em Windows, .NET 10 Release, base e cultura do [benchmark de Rich Text](benchmarks.md#texto-formatado). Regerados dois arquivos com 100 mil registros e 2.273 páginas cada. Para isolar a compactação, agruparam-se os bytes das páginas JSON emitidas pelo gravador anterior em entradas ZIP Deflate nível 6 (Python zipfile), com manifesto mínimo. Validação de CRC de todas as entradas e conferência de cinco posições. Nenhum índice de seções, hash adicional ou deduplicação de recursos no ensaio.

| Organização | Simples (MiB) | Misto (MiB) | Maior unidade a descompactar no misto |
|---|---:|---:|---:|
| JSON anterior | 57,53 | 209,83 | documento completo na leitura anterior |
| ZIP com entrada única | 0,852 | 2,699 | 220.018.515 bytes |
| ZIP por página | 2,421 | 4,146 | 96.852 bytes |
| ZIP a cada 8 páginas | 1,088 | 2,897 | 774.825 bytes |
| ZIP a cada 32 páginas | 0,918 | 2,750 | 3.099.297 bytes |

**Escolha inicial:** uma página por entrada. Com texto misto, economiza 98% em relação ao JSON e permite buscar uma única folha sem abrir vizinhas. Blocos de oito economizam mais 1,25 MiB nesse arquivo, mas multiplicam o volume a descompactar em acessos esparsos e ampliam a unidade de falha. Avaliar blocos apenas se o diretório ou o volume de arquivos pequenos se tornarem gargalos. Um índice binário próprio exigiria novo protocolo de offsets, integridade e ferramentas. Compactar tudo em um fluxo único dificulta saltar à última página.

### Prova separada em .NET

O segundo ensaio gravou com ZipArchive e CompressionLevel.Optimal um envelope completo de uma página por entrada para reutilizar o Load existente. Resultaram 2,56 e 4,43 MiB. Cada leitura ocorreu em processo novo, sem aquecimento, com arquivo local. Para a referência integral foi autorizado explicitamente o limite de 256 MiB só no experimento. A alternativa abriu o diretório ZIP e desserializou a última entrada, confirmando o número 2.273. Medianas de três execuções por caso.

| Carga | Tempo | Alocações gerenciadas | Pico residente do processo |
|---|---:|---:|---:|
| Simples integral | 1.765 ms | 368,35 MiB | 228,01 MiB |
| Simples página final | 167 ms | 3,44 MiB | 38,76 MiB |
| Misto integral | 4.873 ms | 1.730,24 MiB | 591,31 MiB |
| Misto página final | 158 ms | 3,85 MiB | 39,31 MiB |

São tarefas com escopos distintos. As medições incluem inicialização das APIs, sem upload, renderização no browser, pré-validação integral ou criação de miniaturas. Os dados são repetitivos. Imagens comprimidas, muitas páginas pequenas, gráficos e fontes variadas exigem nova medição. A prova usou arquivos temporários e ainda não constitui um leitor v3. O pico anterior de 1 GiB foi medido em paginação e exportação, não na abertura. Esta etapa não promete reduzi-lo na mesma proporção.

## Contrato implementado

As [medições do gravador e leitor v3](benchmarks.md#repdoc-v3) incluem o caso de 2.273 páginas, bobinas e imagens. O ensaio anterior descreve apenas o protótipo.

- Mesmo sufixo `.repdoc`. Somente ZIP v3. O produto ainda está em desenvolvimento e não mantém leitores para os formatos JSON experimentais.
- `manifest.json` com identificador, versão 3, nome, quantidade de páginas, diagnósticos e hashes do índice e do mapa. `pages/000000.json` em diante com uma página física por posição. Índice de armazenamento começa em zero e independe da numeração impressa. O diretório ZIP localiza os bytes. Um índice lógico ordenado registra tamanho expandido, resumo SHA-256 e dimensão por página. `sections.json` conserva hierarquia, marcadores e destinos para abrir o mapa sem percorrer todas as folhas.
- Gravar as entradas em sequência, finalizar o índice e o manifesto no fim. Validar uma página por vez, sem converter todo o documento em bytes. Reutilizar o contrato JSON portátil e a validação de linhas compostas. Preservar o comportamento de gravação atômica por caminho. Para saída sem busca, declarar que uma falha exige descartar a gravação incompleta.
- `Save` grava v3 e `Load` materializa o documento com orçamento próprio. `SavePackage` aceita também uma fonte preparada e `OpenPackage` oferece acesso indexado.
- Em Reporting.Document, RepDocPageSource implementa IPreparedPageSource e IDisposable. Oferecer o mapa de seções por capacidade opcional compartilhada com PreparedReport. Usar OpenPages para seleção ordenada, índices repetidos e cancelamento. Proteger leituras concorrentes do ZIP e manter o armazenamento aberto até o último leitor ser descartado. Evitar cache adicional de páginas descompactadas até medi-lo.
- Em arquivo local com busca, ler o diretório e os índices inicialmente. Em upload Blazor ou stream sem busca, copiar uma vez para arquivo temporário privado com cota e remoção no descarte ou falha. O upload inicial ainda é integral. Leitura remota por faixas HTTP fica fora do primeiro incremento.

## Proteções e limites

Seguir as [práticas de arquivos ZIP do .NET](https://learn.microsoft.com/en-us/dotnet/standard/io/zip-tar-best-practices). Proibir extração para caminhos fornecidos pelo pacote, nomes ambíguos, entradas extras, duplicações, formatos de compressão inesperados e referências externas de recursos. Verificar limites físicos antes de abrir o ZIP, inclusive orçamento para o diretório central. Contar bytes efetivamente descompactados e conferir tamanho, hash e estrutura antes de entregar cada página. Hash interno detecta inconsistência, sem autenticar a origem.

Os [limites independentes](plano-documento-canvas.md#contrato-e-limites) permitem acesso indexado aos dois casos de 100 mil registros. O arquivo com texto formatado expandido já ocupa cerca de 210 MiB dos 256 MiB disponíveis. Testar a carga do host antes de ampliar as cotas.

Na abertura rápida, uma corrupção de página ainda não lida pode surgir na navegação. Disponibilizar verificação integral sequencial, cancelável e de memória limitada. Antes de enviar um lote à impressora, validar toda a seleção no mesmo arquivo imutável para evitar a descoberta tardia de um erro. Manter proibição de fórmulas portáteis, validação de links, autorização do host para detalhamento e ausência de execução de scripts ou consultas. Uma falha física do dispositivo ainda pode interromper um trabalho.

## Integração com o Viewer

O parâmetro `PreparedReport` aceita `IPreparedPageSource`. O host é proprietário do pacote e deve mantê-lo aberto durante o uso. A capacidade opcional `IReportSectionSource` fornece o mapa. A busca já percorre lotes, enquanto as miniaturas e o cache visual usam seleções individuais. Veja a [aplicação completa](../samples/Reporting.Samples.CanvasViewer/README.md).

```razor
<ReportViewer PreparedReport="_package" Options="_options" />
```

No arquivo de código do componente, declare os campos e descarte o pacote ao remover o componente ou substituí-lo. A origem precisa ser um caminho confiável escolhido pelo host.

```csharp
private readonly ReportViewerOptions _options = new() { ShowOutputPageSelector = true };
private RepDocPageSource? _package;

private void OpenReport(string path)
{
    var next = RenderedReportFile.OpenPackage(path);
    _package?.Dispose();
    _package = next;
}

public void Dispose() => _package?.Dispose();
```

Implemente `IDisposable` no componente. O seletor é opcional e compartilhado por impressão e exportação. Fica oculto para uma única página, para uma faixa fixa do host em `PrintOptions.PageRange` ou para impressão delegada ao callback sem driver. Com driver configurado, o Viewer valida a seleção do pacote antes do envio e remove a faixa das opções após selecionar as páginas. A impressão do navegador prepara o PDF antes de abrir a prévia.

No Chrome com interface, a prévia nativa abriu com as duas páginas selecionadas no teste de 100 mil registros. A validação cobriu navegação, miniaturas, busca, PDF e ausência de chamadas à fábrica. O mapa foi testado com o exemplo 33. Sem impressão física. No modo sem interface, a chamada nativa de impressão encerrou a aba. A verificação da largura de 390 px e do mapa nesse modo isolou a chamada ao diálogo.

## Homologação local da G.3D

Em 17/12/2026, a compilação Release e o empacotamento produziram 47 pacotes NuGet locais 0.2.0, incluindo o Android, e 46 pacotes de símbolos. O pacote de templates não contém código compilado. Os dois avisos de empacotamento identificam aplicações Blazor de exemplo com `IsPackable=false`. Nenhum pacote foi publicado.

A [validação da distribuição](refatoracao-r10f.md) cria projetos em diretório temporário externo, fixa a versão das bibliotecas, isola o cache NuGet e compara tanto o grafo restaurado como as DLLs publicadas. As contagens abaixo abrangem apenas bibliotecas do Omni.Report, sem incluir runtime e pacotes de terceiros.

| Cenário | Referência direta | Bibliotecas Omni.Report | Inclui Core |
|---|---|---:|---|
| Gravar, reabrir e pesquisar | Document | 3 | Não |
| Exportar JSON | Output.Json | 5 | Não |
| Exportar PDF | Output.Pdf | 6 | Não |
| Imprimir ESC/POS ou via spooler | Printing.EscPos ou Printing.WindowsSpooler | 6 | Não |
| Abrir com o Viewer Blazor | Viewer.Blazor | 15 | Sim |

O pacote mínimo resolve `Document`, `Canvas` e `Drawing`. O [consumidor de documentos](../tools/quality/consumers/Document.cs) grava dois pedidos formatados e lê as páginas na ordem 2, 1, 2. O [consumidor Blazor](../tools/quality/consumers/Viewer.Blazor.cs) abre o arquivo em outro processo. Ambos usam um orçamento de um byte para materialização integral. O ensaio também cobre os nove exportadores de Output.All, os dois modos de autoria do Minimal e a compilação do Android. O ensaio com `--print-pdf` enviou duas páginas ao Windows Spooler e conferiu a estrutura e a contagem do arquivo gerado na fila virtual Microsoft Print to PDF. O ESC/POS produziu 122.711 bytes em memória. Não houve execução em dispositivo Android ou impressão física.

Os [testes dos exemplos 32 a 34](../tests/Reporting.CodeFirst.Tests/RepDocFidelityTests.cs) comparam cada página em ordem inversa, incluindo a variante Canvas do comprovante. Conferem pixels Skia antes e depois da reabertura, texto lógico, dimensões, linhas, fragmentos, estilos, destinos e parâmetros. As [referências gráficas](../tests/Rendering/Reporting.Rendering.Gdi.Tests/OutputFidelityTests.cs) passam pelo REPDOC antes das 16 verificações de etiqueta, painel, bobina e página vazia em Skia, GDI, SVG e PDF. Entre tecnologias diferentes, o teste usa tolerâncias geométricas e critérios de conteúdo.

O [benchmark de 100 mil pedidos formatados](benchmarks.md#repdoc-v3) atingiu as duas metas. A execução local da solução teve 3.114 testes aprovados e 36 testes de integração com bancos ignorados. Os resultados se referem ao Windows local. A execução remota do GitHub Actions fica para o PR.

## Entregas e estimativas originais

| Incremento | Entrega | Condição de aceite | Estimativa |
|---|---|---|---:|
| G.3A | Especificação, exemplos de referência, medidor reproduzível e testes de contrato | Comparar entradas únicas, páginas e blocos, com texto, imagens, páginas pequenas e tamanhos variados. Confirmar orçamentos e rejeitar v1/v2. | 2–3 dias |
| G.3B | Escrita v3 e leitor indexado em Reporting.Document, validação e controle de ciclo de vida | Abrir a última página sem ler o conteúdo das anteriores, confirmar por contadores de leitura. Rejeitar dados inválidos e testar concorrência, limites, cancelamento e descarte. | 4–6 dias |
| G.3C | Viewer, CanvasViewer, busca, mapa, miniaturas, seleção de impressão e exportação | Validar no Chromium, abrir 1, 1.137 e 2.273, buscar e navegar, imprimir seleção e comparar PDF sem executar o desenho. Busca global pode percorrer todas as páginas em lotes. Explicitar operações que materializam a seleção. | 3–5 dias |
| G.3D | Testes de distribuição e desempenho, documentação, exemplos e homologação do formato único | Confirmar consumo independente sem Core, comparar pixels e trechos, executar CI. Meta no caso misto de 100 mil: arquivo abaixo de 10 MiB e abertura de uma página com menos de 16 MiB de alocações gerenciadas, excluindo a renderização. Publicar resultados com mediana e p95 de múltiplas rodadas. | 2–3 dias |

Estimativa de engenharia para uma pessoa: 11 a 17 dias úteis. Inicialmente fora do escopo: deduplicação global de estilos ou imagens, criptografia, assinatura, leitura por rede, troca do cache temporário e reescrita dos exportadores completos. Revisitar compartilhamento de recursos após o ensaio com logotipos repetidos. Se um orçamento falhar, registrar a causa e submeter a mudança de contrato antes de alterar os limites padrão.
