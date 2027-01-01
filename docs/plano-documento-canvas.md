# Documento físico do Canvas e arquivo .repdoc

O leitor aceita REPDOC v4 e v5. A escrita usa v5 somente quando ao menos uma página contém [formulário para reprodução](plano-p3-3c-formularios.md). Os demais documentos, inclusive aqueles com guia exclusiva de autoria, continuam em v4. As versões 1, 2 e 3 são rejeitadas. Gere o documento novamente a partir do relatório ou do desenho original. Cada linha guarda posição, altura e intervalo no texto lógico. Cada fragmento identifica seu intervalo, retângulo relativo, estilo e fundo opcional. A validação rejeita intervalos ausentes, sobrepostos ou fora do texto e versões incompatíveis com o conteúdo. Para reproduzir, o leitor usa as posições gravadas e o recorte da caixa. A disponibilidade das fontes ainda influencia o desenho dos glifos. Consulte [texto formatado](plano-p1-3-texto-formatado.md).

A R10C permite gravar o resultado do desenho uma vez e gerar a segunda via em outra execução. O arquivo contém as páginas prontas. Para editar bandas, expressões ou fontes de dados, guarde a definição `.omnireport` separadamente.

## Dependências e migração

Instale `AndersonN.Omni.Report.Document`. Ele traz apenas Canvas e Drawing do Omni.Report. Para gerar PDF diretamente, adicione `AndersonN.Omni.Report.Rendering.Skia`. Mantenha todos os pacotes na mesma versão e recompile a aplicação. O [guia do Canvas](refatoracao-r10a-r10b.md) explica como evitar a mistura de versões locais.

Os tipos mantêm o namespace `Reporting.Layout`. A DLL `Reporting.Layout` encaminha os tipos movidos para `Reporting.Document`. O construtor, a leitura de `RenderedPage.PageSetup` e a desestruturação de `RenderedPage` passaram a usar `PhysicalPageSetup`. Essas três mudanças estão registradas na comparação com 0.1.1. Consulte colunas e etiquetas na definição original. O cache temporário de `PreparedReport` preserva os dados de fluxo. No arquivo portátil, as posições já estão resolvidas.

## Desenhar e salvar

```csharp
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering;

using var recorder = new RecordingRenderingContext(new AverageWidthTextMeasurer());
recorder.BeginPage(PhysicalPageSetup.A4Portrait);
recorder.DrawText("Receipt 1042", new Rectangle(20.Mm(), 20.Mm(), 100.Mm(), 10.Mm()), TextStyle.Default);
recorder.EndPage();
RenderedReportFile.Save(recorder.ToRenderedReport("Receipt"), "receipt.repdoc");
```

Use o medidor do renderizador de destino quando o desenho depender de medidas precisas. O exemplo usa um medidor aproximado para dispensar dependências gráficas durante a gravação.

## Reabrir em outro processo e gerar o PDF

```csharp
using System.IO;
using Reporting.Layout;
using Reporting.Rendering.Skia;

var report = RenderedReportFile.Load("receipt.repdoc");
using var output = File.Create("receipt-copy.pdf");
using var pdf = new SkiaPdfRenderingContext(output);
RenderedReportPlayer.Play(report, pdf);
```

Para imprimir uma página em um contexto GDI, chame `RenderedReportPlayer.PlayPage(report.Pages[index], context)` no evento de impressão da página. Para exibir no Viewer, atribua o documento carregado ao parâmetro `Report`. Os [adaptadores de impressão e exportação](refatoracao-r10d.md) podem ser instalados sem o motor de bandas. O Viewer continua dependendo dele.

## Leitura por página

Use o pacote diretamente para relatórios grandes. Este exemplo grava uma fonte preparada e verifica uma seleção antes de percorrê-la. A posição inicial é zero, independentemente do número impresso.

```csharp
using Reporting.Layout;

static void CheckPages(IPreparedPageSource prepared, string path, CancellationToken token)
{
    RenderedReportFile.SavePackage(prepared, path, cancellationToken: token);
    using var package = RenderedReportFile.OpenPackage(path, cancellationToken: token);
    if (package.PageCount == 0) return;

    int[] selection = [package.PageCount - 1, 0];
    package.Validate(selection, token);
    using var pages = package.OpenPages(selection, token);
    foreach (var page in pages)
    {
        Console.WriteLine(page.PageNumber);
    }
}
```

`GetPage(i)` carrega uma página. `OpenPages` respeita ordem e repetições. Cada acesso decodifica a página novamente. `Sections` fornece o mapa sem percorrer todas as páginas. `Validate()` confere as páginas em sequência e compara o mapa reconstruído. `Validate(selection)` verifica apenas as páginas pedidas. Para imprimir um lote, mantenha a mesma origem imutável durante a validação e a impressão. A abertura isolada não detecta corrupção em páginas ainda não lidas.

Descarte o pacote e cada seleção com `using`. Seleções já abertas continuam funcionando após o descarte do pacote. O último leitor libera o arquivo. O acesso concorrente ao ZIP é serializado. Um fluxo fornecido pelo chamador permanece aberto. Se permitir busca e estiver no início, mantenha-o aberto, sem reposicioná-lo ou alterá-lo durante o uso. Nos demais casos, o leitor copia da posição atual até o fim para um arquivo temporário privado, removido no descarte ou falha. Essa cópia lê toda a entrada.

## Contrato e limites

- ZIP clássico de um volume, sem senha ou comentário de arquivo. Use entradas armazenadas ou Deflate, com nomes exatos e únicos. O diretório central tem orçamento total de 128 bytes multiplicados pela quantidade de entradas. O leitor não extrai arquivos para o disco.
- JSON UTF-8 com propriedades em camelCase. `manifest.json` guarda `format` igual a `Omni.Report.Document`, `version` 4 ou 5, `name`, `pageCount`, `diagnostics`, `indexHash` e `sectionsHash`. Os dois últimos são SHA-256 dos bytes expandidos de `index.json` e `sections.json`, em hexadecimal maiúsculo.
- `index.json` contém um vetor ordenado com `length` em bytes expandidos, `width`, `height` e `sha256` de cada página. A posição determina o nome, a partir de `pages/000000.json`. A altura zero identifica papel contínuo em retrato. `sections.json` contém o vetor de destinos e a hierarquia. Consulte o [comprovante de referência](../tests/Fixtures/Document/receipt-v4.repdoc) e os [testes do pacote](../tests/Reporting.Document.Tests/RepDocPageSourceTests.cs).
- A referência opcional `formImageHash` do índice requer v5. O pacote v5 precisa de ao menos uma referência desse tipo e admite páginas sem formulário. Os bytes ficam em `wm/<SHA-256>` com o mesmo esquema da imagem de marca-d’água. O objeto `pageSetup.form` da página guarda as configurações com `data` vazio. Na leitura, o recurso verificado restitui os bytes. Uma imagem compartilhada por formulário e marca conta uma vez no limite da página. Consulte os [testes de deduplicação e limites](../tests/Reporting.Document.Tests/PageFormPackageTests.cs).
- No vetor `primitives`, cada entrada é uma operação individual ou um lote. Um lote é um vetor cujo primeiro item representa o primeiro retângulo completo (`$type` 2). Cada grupo de quatro inteiros seguintes fornece X, Y, largura e altura de outro retângulo em milésimos de polegada. Por exemplo, depois do cabeçalho, `10,20,5,5,15,20,5,5` acrescenta dois quadrados de lado 5. O cabeçalho também é desenhado.
- Somente retângulos consecutivos idênticos em todas as propriedades exceto `Bounds` podem compartilhar o cabeçalho. Mudanças de origem do componente, ação, preenchimento, contorno ou recorte encerram o lote. O gravador divide sequências longas e mantém os itens isolados na representação individual. A geometria continua vetorial. O leitor não precisa do codificador de símbolos, de uma fonte de dados ou de executar o desenho.
- O escopo do lote é uma página. A API de `RenderedPage`, o cache temporário e os formatos de autoria não mudam. A leitura usa o primeiro retângulo como modelo para os seguintes. O leitor não aceita lote com apenas o cabeçalho, lote aninhado ou operação de outro tipo no cabeçalho.
- O índice registra em `additionalRectangles` quantos retângulos da página são reconstruídos a partir de coordenadas, sem contar os cabeçalhos. Ausência significa zero. O leitor confere esse valor ao abrir cada página, sem reservar memória com base na contagem declarada. São rejeitados lotes incompletos, dimensões negativas e somas de coordenadas que extrapolam o intervalo de inteiros de 32 bits. Origens negativas continuam válidas para conteúdo recortado.
- Para `CanMaterialize` e `Materialize`, cada retângulo adicional consome uma reserva de 256 bytes além dos dados expandidos. É um critério de orçamento, não uma medida exata de memória. `ExpandedBytes` continua indicando os bytes das entradas ZIP descompactadas. A leitura indexada valida os limites de cada página sem exigir que todas caibam na memória ao mesmo tempo.
- Medidas em milésimos de polegada. Cada página registra número, papel, orientação, margens, marca-d’água e operações ordenadas. Os identificadores `$type` de 0 a 6 representam texto, linha, retângulo, elipse, imagem, polígono e caminho. As imagens usam Base64. Instale as mesmas fontes no destino para preservar a tipografia.
- `Save(report, stream)` e `Load(stream)` deixam o fluxo aberto. A leitura começa na posição atual e segue até o fim. `Save(report, path)` escreve um temporário na mesma pasta e substitui o destino depois de concluir a escrita.
- Use um fluxo de saída novo ou vazio. Descarte seu conteúdo em caso de falha. Para personalizar limites e cancelamento use `SavePackage` e `OpenPackage`.
- Os limites de `RepDocLimits` são independentes. `Load(path, maxBytes)` ajusta apenas a entrada física e chama `Materialize()`. Se o pacote exceder o limite de materialização, use leitura por página. Os tamanhos de JSON não medem a memória dos objetos ou das imagens decodificadas.

| Propriedade | Padrão | Escopo |
|---|---:|---|
| MaxBytes | 32 MiB | Pacote completo |
| MaxExpandedBytes | 256 MiB | Soma de todas as entradas expandidas |
| MaxMetadataBytes | 4 MiB | Manifesto, índice e mapa juntos |
| MaxPageBytes | 8 MiB | Cada página expandida |
| MaxPages | 10.000 | Páginas ou posições na seleção, máximo configurável de 65.531 |
| MaxMaterializedBytes | 32 MiB | Tamanho expandido mais a reserva lógica dos retângulos reconstruídos |
| MaxRectanglesPerBatch | 4.096 | Retângulos por sequência, incluindo o primeiro. Mínimo de dois |
| MaxPrimitivesPerPage | 65.536 | Total de operações após a reconstrução, incluindo as avulsas |

- Formato ou versão desconhecidos, conteúdo truncado, contagem inconsistente e operações desconhecidas geram `InvalidDataException`. A versão 4 rejeita fórmulas explícitas de planilha. Grave o valor já calculado. A aplicação é responsável por autorizar links e ações de detalhamento.
- O arquivo contém os dados impressos e pode incluir valores originais e metadados de navegação. Os hashes detectam inconsistências, sem autenticar a origem. Não há criptografia ou assinatura embutida.

## Exemplos existentes

O [Minimal](../samples/Reporting.Samples.Minimal/README.md) desenha diretamente no PDF ou na impressora. O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/README.md) permite gerar, salvar e reabrir as páginas de um arquivo `.repdoc`, inclusive em outro processo, para imprimir ou exportar em PDF sem repetir a rotina de desenho.

## Validação integrada do v4

O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/README.md) usa o ReportViewer com o pacote aberto por índice. A seleção limita impressão e exportação. O botão de salvar regrava todas as páginas em sequência, sem repetir a autoria. O arquivo temporário de saída é independente do arquivo aberto.

No [teste de seleção](../tests/Blazor/Reporting.Viewer.Blazor.Tests/CanvasViewerTests.cs), três páginas com lotes em posições diferentes permitem distinguir um intervalo correto de uma repetição da mesma folha. A impressão recebe as páginas 2 e 3. O pacote salvo permite ler as páginas 3, 1 e 3 nessa ordem com materialização bloqueada.

O [teste de autoria](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Groups/GroupedDocumentTests.cs) usa o exemplo 36D no modelo do Designer, no Code First e no Canvas. Compara o SVG original e o reaberto, além do PDF integral e do indexado com data fixa. Os [testes de impressão](../tests/Printing/Reporting.Printing.WindowsSpooler.Tests/GroupedLabelTests.cs) comparam as imagens Skia e GDI antes e depois da gravação. Para validar símbolos a 254 dpi, siga o [guia de fidelidade](fidelidade-visual-p0-2.md). Para verificar as dependências sem referências aos projetos, siga o [guia de distribuição](refatoracao-r10f.md).

### Resultado da P2.1D.3

No Edge, a página 1.000 apresentou seis miniaturas na janela visível do teste. A escolha da página 995 e a pesquisa de `Shelf-2` permitiram navegar pelas mil ocorrências. O seletor bloqueou `999-1001` e o PDF do intervalo `999-1000` teve os 16 símbolos decodificados. Após cancelar uma gravação e salvar novamente, o arquivo reaberto manteve os mesmos 6.267.720 bytes e o mesmo SHA-256 da entrada. Essa identidade foi observada na amostra e não é requisito do contrato ZIP.

Na comparação de SVG, os nomes internos dos recursos gerados pelo Skia variam entre renderizações. O teste renomeia definições e referências em conjunto e compara a marcação restante, incluindo os recortes. No PDF a data de criação é fixa no teste para comparar os bytes. A comparação visual independente decodifica os símbolos no arquivo final.

Os consumidores externos utilizaram 48 pacotes locais 0.2.0, inclusive o driver Android compilado para o destino real. O teste Android confirma compilação e dependências. A impressão no Windows usou a fila virtual Microsoft Print to PDF. Não houve publicação no NuGet nem teste em equipamento físico.

### PDF indexado na P2.1D.4

O PDF faz duas passagens pela seleção. Na primeira, o exportador valida as páginas, reúne os caracteres para os subconjuntos de fontes e resolve marcadores, inclusive destinos posteriores. Na segunda, desenha a seleção na ordem solicitada. Uma página inválida na primeira passagem impede a escrita do PDF. A navegação ignora primitivas gráficas sem marcador antes de calcular os recortes. O texto continua participando da navegação por trecho.

Cada leitor obtido com `OpenPages` pode compartilhar conteúdo imutável dentro da seleção. Cada acesso ainda abre, descompacta e verifica a entrada. A reutilização exige igualdade byte a byte depois do número de página canônico, incluindo papel, margens e todas as operações, além da mesma contagem adicional de retângulos. A página recebe o próprio número. O leitor confere as dimensões e resolve a imagem da marca-d’água pelo descritor da entrada atual. Outros formatos válidos de JSON seguem o decodificador completo.

O orçamento lógico padrão de `RepDocLimits.MaxPageCacheBytes` é 1 MiB por leitor. A conta usa duas vezes o tamanho JSON descompactado mais 256 bytes por primitiva reconstruída. Esse valor limita a admissão e não representa uma medição do heap. Para seleções de até oito páginas o leitor mantém até oito conteúdos dentro do orçamento, descartando o mais antigo primeiro. Para seleções maiores guarda apenas o último conteúdo elegível, evitando reter uma janela que seria descartada no início da segunda passagem. O descarte do leitor libera as referências. O acesso avulso por `GetPage` continua independente. Para desabilitar a reutilização, use `new RepDocLimits { MaxPageCacheBytes = 0 }` ao abrir o pacote.

A regra fica no leitor de páginas físicas e atende Designer, Code First e Canvas Low Level. O contrato do v4, as dependências e o limite de materialização permanecem iguais.

#### Como comparar

Use uma pasta de saída nova e o [exemplo 36D](rotacao-de-conteineres.md). Cada exportação deve rodar em um processo separado.

```powershell
$project = "benchmarks/Reporting.Benchmarks"
dotnet build $project -c Release
$inputFile = "labels.repdoc"
dotnet run -c Release --no-build --project $project -- --repeat-page out/36d/code-first.repdoc 1000 $inputFile
dotnet run -c Release --no-build --project $project -- --pdf-projection $inputFile "$inputFile.projection"
foreach ($mode in "uncached", "indexed", "projected") {
    dotnet run -c Release --no-build --project $project -- --pdf-pages $mode $inputFile "$mode.pdf"
    Get-FileHash "$mode.pdf"
}
```

O modo experimental `projected` usa um segundo pacote local com papel, textos e primitivas com marcador, pré-calculado fora do cronômetro. Serve somente para comparar arquivos de teste confiáveis. O custo de geração fica fora do resultado. Com a projeção, uma página original inválida poderia ser descoberta apenas durante a escrita. Por isso o produto não aceita um arquivo auxiliar como substituto da primeira passagem.

Os histogramas do medidor `OmniReport` usam apenas a etiqueta `phase`. Em `omnireport.repdoc.page.duration`, cada evento `readAndInflate` representa a leitura de uma entrada de página com verificação de integridade, incluindo a descompressão quando aplicável. Os eventos `decode` e `reuse` distinguem reconstrução e reutilização. Em `omnireport.pdf.duration`, `prepareRead` e `renderRead` já incluem os tempos do leitor. Não some os dois histogramas. O campo `fonts` inclui a iteração residual da preparação com subconjuntos ativados. A coleta de marcadores aparece em `navigation`, a anotação de links faz parte de `render` e a finalização aparece em `close`. O benchmark coleta contagens e tempos em milissegundos sem nomes, textos ou identificadores de página.

#### Resultados locais

Medianas de três processos Release por combinação no Windows, alternando a ordem dos modos. Os tempos incluem a abertura e a inicialização a frio. A memória de pico foi amostrada a cada 25 ms. As alocações são acumuladas durante a operação. A amostra de 1.000 páginas repete a folha 36D e varia o número da página. No controle, o texto `NORTH DEPOT` foi substituído por `DEPOT 00000` até `DEPOT 00999`, com recálculo dos hashes e sem mudar os módulos dos códigos. Esse controle testa a ausência de reutilização e não substitui a D.5.

| Conteúdo | Modo | Tempo | Alocado | Pico gerenciado | Pico privado | Desserializações |
|---|---|---:|---:|---:|---:|---:|
| Repetido | Sem cache | 7.803 ms | 765,97 MiB | 15,63 MiB | 50,62 MiB | 2.000 |
| Repetido | Projeção | 7.473 ms | 518,38 MiB | 15,51 MiB | 49,59 MiB | 2.000 |
| Repetido | Cache limitado | 5.529 ms | 201,06 MiB | 14,80 MiB | 43,99 MiB | 1 |
| Texto variável | Sem cache | 8.416 ms | 766,17 MiB | 15,22 MiB | 50,98 MiB | 2.000 |
| Texto variável | Projeção | 7.557 ms | 518,35 MiB | 15,54 MiB | 46,32 MiB | 2.000 |
| Texto variável | Cache limitado | 8.169 ms | 766,06 MiB | 15,05 MiB | 49,09 MiB | 2.000 |

Nas páginas repetidas, as medianas de leitura na preparação e no desenho passaram de 2.292 e 808 ms para 417 e 187 ms. Com o cache, fontes consumiram 350 ms, navegação 70 ms, desenho 4.328 ms e fechamento 21 ms. Cada modo leu 2.000 entradas. A projeção acrescentou 1.547.041 bytes aos 6.267.720 bytes da amostra original. A redução de 29% no tempo e de 74% nas alocações com o cache vale para a repetição exata. Sem repetição, o cache não teve acertos no controle longo. Não se atribui a pequena diferença de tempo desse controle ao cache.

Os nove PDFs de cada cenário tiveram o mesmo SHA-256 entre si com data fixa. No intervalo 999–1.000, os PDFs com e sem cache também foram idênticos. A rasterização a 254 dpi confirmou os oito Code 128 e oito QR Codes, incluindo seus ângulos. A seleção curta reutilizou o conteúdo três vezes em quatro leituras. Nessa execução, os tempos foram 766 ms com cache e 753 ms sem cache. Não se presume ganho de latência em intervalos pequenos.

### Cargas realistas da P2.1D.5

A D.5 usa dados sintéticos determinísticos. A carga `labels` recebe a quantidade de folhas A4. Cada folha usa o Canvas do exemplo 36D com quatro etiquetas em contêineres rotacionados. O identificador sequencial começa em 1. Cada etiqueta imprime o Code 128 `OMNI{id}` e o QR Code `Shelf-{id}`. A chamada original do exemplo sem argumentos continua iniciando em zero.

As cargas `sales` e `sales-rich` recebem a quantidade de pedidos. Cada loja contém até 25 pedidos, começa em uma nova página e apresenta um subtotal. Os dois modos usam os mesmos produtos e valores em reais, com quantidades de 1 a 7 e preços de duas casas decimais. O texto formatado aplica negrito ao identificador e cor ao valor. Todos os cálculos monetários usam `decimal`. A autoria da carga grande usa Code First. Os testes complementares verificam o mesmo conjunto de 51 pedidos no modelo do Designer, no Code First e no Canvas, incluindo a loja final com apenas um pedido. O Canvas define as posições explicitamente.

#### Referência de desempenho

Medições locais em Windows, .NET 10, Release, quatro processadores lógicos expostos ao runtime. Cada linha traz medianas de três processos. A gravação começa com as páginas prontas e inclui a descarga do arquivo temporário. A abertura é medida isoladamente em 20 repetições após um aquecimento. A leitura aleatória mede 100 acessos avulsos com semente 42 em um pacote aberto. A comparação com o original ocorre fora do cronômetro. O teste considera a configuração física e exclui somente propriedades de fluxo e as dicas temporárias de planilha `RowRole`, `ValueFormat` e `ValueCultureName`, ausentes do contrato v4.

| Carga | Páginas | REPDOC em bytes | Gravação | Alocado na gravação | Abertura | Leitura aleatória mediana / p95 |
|---|---:|---:|---:|---:|---:|---:|
| 4.000 etiquetas | 1.000 | 5.350.074 | 2.480 ms | 366,01 MiB | 8,83 ms | 1,19 / 1,76 ms |
| 10.000 pedidos simples | 400 | 470.651 | 618 ms | 28,13 MiB | 3,40 ms | 1,29 / 2,69 ms |
| 10.000 pedidos formatados | 400 | 709.194 | 1.069 ms | 114,46 MiB | 2,73 ms | 4,42 / 5,58 ms |

| Carga | PDF sem cache | PDF com cache | Alocado com cache | Pico gerenciado / privado com cache | PDF em bytes |
|---|---:|---:|---:|---:|---:|
| Etiquetas | 10.639 ms | 9.498 ms | 833,64 MiB | 15,49 / 46,21 MiB | 8.306.826 |
| Pedidos simples | 2.811 ms | 2.827 ms | 87,15 MiB | 14,44 / 40,36 MiB | 456.392 |
| Pedidos formatados | 5.136 ms | 6.482 ms | 345,60 MiB | 14,50 / 43,36 MiB | 662.924 |

A exportação usa data fixa e `MaxMaterializedBytes = 1`. O pico é amostrado a cada 25 ms e não inclui a autoria. O total alocado soma objetos ao longo da execução e pode superar o pico. A primeira série coincidiu parcialmente com validações locais e teve variação de tempos. Os seis PDFs de cada carga tiveram o mesmo SHA-256. Não houve acerto do cache nas cargas longas com conteúdo distinto. Cada página foi reconstruída duas vezes. Os tempos servem como referência local, sem garantia de latência.

Como a primeira série de Rich Text apresentou variação, repetimos a exportação do mesmo arquivo em oito processos adicionais, alternando a ordem e sem executar os demais testes em paralelo. Com cache, os quatro tempos foram 7.354, 10.411, 6.749 e 5.839 ms, com mediana de 7.051,5 ms. Sem cache, foram 7.449, 11.494, 6.111 e 6.685 ms, com mediana de 7.067 ms. Os oito arquivos mantiveram o hash original. A dispersão supera a diferença entre as medianas e não permite afirmar ganho ou perda consistente.

#### Validação de conteúdo e distribuição

A extração de texto dos dois PDFs comerciais conferiu cada pedido e cada subtotal por loja com uma referência independente em centavos. No PDF de etiquetas, a rasterização das 1.000 páginas a 254 dpi e a leitura com ZXing confirmaram os 4.000 Code 128 e os 4.000 QR Codes, incluindo valor, formato e ângulo. A validação foi feita sobre um PDF de cada carga após comparar os hashes dos arquivos.

Os [testes de etiquetas](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Groups/GroupedDocumentTests.cs) comparam a geometria dos módulos entre as três formas de autoria, o SVG de cada origem após reabertura e a igualdade binária do respectivo PDF com data fixa. Os [testes comerciais](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Groups/CommercialDocumentTests.cs) comparam o texto, os agrupamentos e a presença de trechos formatados, além do PDF original e do reaberto de cada origem. Não se exige que autores diferentes emitam os mesmos bytes.

A [distribuição local](refatoracao-r10f.md) validou 48 pacotes 0.2.0, os templates e os consumidores independentes, inclusive o driver Android compilado para o destino real. Não houve publicação, impressão física ou execução em aparelho Android.

#### Reutilização parcial

A análise conta estruturas completas do JSON, preservando valores, coordenadas e recortes. Nas etiquetas houve 8.000 lotes de retângulos e todos eram distintos. Entre 28.000 operações fora dos lotes havia 8.020 distintas. As 4.000 imagens repetem um único logotipo pequeno. Os 20.000 textos usam 20 estilos de base. Em cada relatório de vendas, as 10.800 operações de texto são distintas e usam dois estilos de base. A contagem de estilos não inclui as variações internas dos trechos.

Mantemos o acesso independente por página e o contrato v4. Guardar lotes inteiros de símbolos em cache traria custo de retenção sem reaproveitamento nesta amostra. Um estudo futuro pode medir a deduplicação de imagens maiores e a reutilização de estilos durante a leitura de Rich Text. O ZIP já comprime repetições dentro da página. A frequência de um recurso isoladamente não prevê o ganho líquido.

#### Como reproduzir a D.5

Use o ambiente Python do [guia de fidelidade](fidelidade-visual-p0-2.md). Execute na raiz com uma pasta de saída nova. Para repetir as medições, alterne a ordem dos dois modos de PDF.

```powershell
$project = "benchmarks/Reporting.Benchmarks"
dotnet build $project -c Release
$dll = "$project/bin/Release/net10.0/Reporting.Benchmarks.dll"
$root = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $root
foreach ($mode in "labels", "sales", "sales-rich") {
    $size = if ($mode -eq "labels") { 1000 } else { 10000 }
    $prefix = Join-Path $root $mode
    dotnet $dll --repdoc $mode $size "$prefix.repdoc"
    if ($LASTEXITCODE) { throw "Falha na gravação" }
    foreach ($strategy in "indexed", "uncached") {
        dotnet $dll --pdf-pages $strategy "$prefix.repdoc" "$prefix-$strategy.pdf"
        if ($LASTEXITCODE) { throw "Falha na exportação" }
    }
    if ((Get-FileHash "$prefix-indexed.pdf").Hash -ne (Get-FileHash "$prefix-uncached.pdf").Hash) {
        throw "PDFs divergentes"
    }
    $kind = if ($mode -eq "labels") { "labels" } else { "sales" }
    artifacts/fidelity-env/Scripts/python.exe -B tools/quality/repdoc_workloads.py $kind $size "$prefix-indexed.pdf" --package "$prefix.repdoc"
    if ($LASTEXITCODE) { throw "Falha na validação" }
}
```
