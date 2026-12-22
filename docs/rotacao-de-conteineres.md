# Rotação de contêineres

Um retângulo com filhos define um espaço local. A propriedade `Angle` gira o conteúdo no sentido horário, mantendo a posição, o fundo, a borda e o tamanho externo do contêiner. São aceitos 0°, 90°, 180° e 270°. Em 90° e 270°, um quadro externo de 30 × 60 mm oferece 60 × 30 mm para o desenho local.

O giro do pai desloca os filhos e soma a orientação deles à sua. Por exemplo, um filho a 270° dentro de um quadro a 90° aparece a 0°. As coordenadas e as expressões originais permanecem na definição. A paginação calcula as coordenadas da página para a reprodução.

## Code First

Com `Reporting.CodeFirst`, crie a hierarquia usando a sobrecarga de `Rectangle` que recebe os filhos.

```csharp
var report = ReportBuilder.Create("Product")
    .Detail(detail => detail.Height(70)
        .Rectangle(group => group
            .Label("Coffee").Bounds(2, 2, 40, 6)
            .Barcode("'BOX'").Bounds(2, 10, 50, 16))
        .Bounds(5, 5, 30, 60)
        .Angle(90))
    .Build();

var document = await report.PaginateAsync();
```

Em um detalhe vinculado a uma fonte, substitua `.Angle(90)` por `.Bind("Angle", "Fields.Turn")`. Cada registro deve fornecer um quarto de volta válido. Se a expressão variar entre 0° e 90°, reserve espaço para as duas orientações ou vincule também as dimensões. Uma chamada posterior a `.Angle(...)` remove o vínculo do ângulo.

## Designer

### Criar e editar um grupo

1. Selecione dois ou mais componentes da mesma banda ou do mesmo contêiner com **Shift+clique** ou **Ctrl+clique**. Use **Organizar → Agrupar componentes**, o menu de contexto ou **Ctrl+G**.
2. O Designer cria um retângulo transparente que envolve a seleção. A origem local fica no canto superior esquerdo desse retângulo antes do giro. A ordem entre os filhos é preservada. Se havia outros itens intercalados, o grupo ocupa a posição do primeiro componente selecionado na ordem de desenho.
3. Selecione o grupo e ajuste **Ângulo** pelo manipulador ou pelas propriedades. Use **fx** para informar, por exemplo, `Fields.Turn`. O Designer usa o ângulo literal para edição. Confira o resultado por registro na prévia.
4. Dê dois cliques no retângulo ou pressione **Enter** com ele selecionado. O restante do relatório fica esmaecido. O caminho acima da régua permite voltar a qualquer nível. **Esc** ou **Sair do grupo** sobe um nível e seleciona o contêiner.
5. Dentro do grupo, clique na ferramenta ou arraste um novo componente para a área destacada. Mova e redimensione os filhos usando as alças. A grade, as guias e as coordenadas usam os eixos locais. A 90°, mover para a direita na tela diminui o Y local. **Ctrl+A** seleciona os filhos do nível em edição.
6. Para transferir um componente existente, arraste-o sobre um retângulo irmão e solte mantendo **Alt** pressionado. Na guia **Estrutura**, arraste uma linha para um retângulo ou para o cabeçalho da banda. A posição é ajustada aos limites do destino. A operação é recusada se o componente não couber ou se a mudança criar um ciclo.
7. Na **Estrutura**, selecione um filho para abrir o nível correspondente e editar suas propriedades. Use **Alt+↑** e **Alt+↓** para alterar a ordem. **Ctrl+Z** desfaz uma operação inteira, inclusive um agrupamento. Salvar e reabrir mantém as posições relativas.

### Desagrupar sem perder conteúdo

Selecione o contêiner e use **Ctrl+Shift+G** ou **Desagrupar**. O Designer converte as posições para o nível superior e soma o ângulo do pai ao de cada filho. Um texto a 270° dentro de um grupo a 90° volta à banda a 0°.

O comando fica indisponível se remover o contêiner descartaria aparência, ação, marcador, vínculo ou recorte, ou se um filho não aceitar a orientação resultante. Nesse caso, edite dentro do grupo. Para agrupar ou transferir, desbloqueie os itens e confira se a geometria depende de expressões antes de alterar o sistema de coordenadas.

## Canvas Low Level

Use `Reporting.Geometry`, `Reporting.Paper`, `Reporting.Rendering` e `Reporting.Rendering.Fluent`. O exemplo recebe um `IRenderingContext` com suporte a recortes aninhados. Cada operação desenha em coordenadas locais. As duas caixas a seguir mostram as APIs fluente e direta.

```csharp
context.DrawPage(PhysicalPageSetup.A4Portrait, page =>
{
    var label = new Rectangle(2.Mm(), 2.Mm(), 40.Mm(), 6.Mm());
    var frame = new Rectangle(5.Mm(), 5.Mm(), 30.Mm(), 60.Mm());
    page.Container(frame, 90, group =>
        group.Text("Coffee", label, TextStyle.Default));

    page.Context.DrawContainer(frame with { X = 45.Mm() }, 90, local =>
        local.DrawText("Coffee", label, TextStyle.Default));
});
```

A página externa continua aberta. O contexto local vale somente durante a chamada. Ao sair, os recortes são restaurados mesmo em caso de exceção. O contexto de destino deve implementar `IClippingRenderingContext`. Para obter o espaço de desenho local, consulte `new ContainerTransform(frame, 90).LocalBounds`.

## Limites

- Filhos de um quadro girado podem crescer dentro do espaço local. O excedente fica recortado e não aumenta a altura da banda. O comportamento anterior de crescimento dos contêineres a 0° foi preservado.
- O motor aceita texto, inclusive formatado, imagens, códigos, linhas, retângulos e elipses. Componentes externos dependem do elemento nativo que produzem. Tablix, sub-relatórios, gráficos, mapas e indicadores visíveis em um quadro girado geram diagnóstico durante a paginação.
- A orientação do quadro permanece em quartos de volta mesmo quando um texto simples usa um ângulo livre. Verifique na prévia a quebra de linhas e o recorte em caixas estreitas.
- O formato nativo, o pacote, REPX e REPJSON preservam a hierarquia e o ângulo. O RDL não representa o giro do contêiner. A exportação informa `RDL_GRAPHIC_ANGLE` e o modo estrito interrompe a gravação.

## Reabertura no REPDOC v4

O pacote armazena as operações já projetadas na página. O Viewer e o PDF usam essas operações sem carregar a definição, avaliar as expressões ou executar o desenho original. A versão 4 agrupa retângulos compatíveis e preserva a sequência de desenho. A edição da hierarquia de filhos requer a definição original.

Com `Reporting.Layout`, `Reporting.Output` e `Reporting.Output.Pdf`, grave o documento paginado do primeiro exemplo. Para um Canvas gravado, use o resultado de `recorder.ToRenderedReport()` como `document`.

```csharp
RenderedReportFile.Save(document, "product.repdoc");

using var source = RenderedReportFile.OpenPackage("product.repdoc",
    new RepDocLimits { MaxMaterializedBytes = 1 });
var first = source.GetPage(0);
IReportExporter exporter = new SkiaPdfExporter();
using var output = File.Create("product.pdf");
await exporter.ExportAsync(source, output, PageRange.Single(1));
```

O limite de um byte é deliberado para demonstrar o uso indexado. Ele impede a materialização integral e não restringe a memória total do processo. A leitura usa índices a partir de zero e o intervalo do PDF começa em um. No Blazor, passe a fonte a `ReportViewer` por `PreparedReport` e mantenha-a aberta enquanto o componente a utilizar.

### Verificação no navegador

Gere o arquivo com o primeiro comando da seção seguinte. Abra o projeto `Reporting.Samples.CanvasViewer` e escolha `inventory.repdoc`. Vá à última página, exporte a página atual e confira a identificação `Package 1000`. O link `Back to stock` e a seção `Stock` levam à primeira página. Pesquise `Catalog` para conferir a região do hiperlink vertical.

A busca de texto formatado usa o primeiro fragmento visível da ocorrência. Um trecho inteiramente fora dos recortes retangulares não gera resultado. As áreas de interação usam envelopes retangulares. Os cantos arredondados são máscaras visuais.

### Medições reproduzíveis

Execute a partir da raiz, usando nomes de saída ainda inexistentes.

```powershell
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --repdoc container 1000 inventory.repdoc
dotnet run -c Release --no-build --project benchmarks/Reporting.Benchmarks -- --pdf-pages indexed inventory.repdoc indexed.pdf
dotnet run -c Release --no-build --project benchmarks/Reporting.Benchmarks -- --pdf-pages materialized inventory.repdoc materialized.pdf
```

O cenário combina texto formatado e ações do Code First com imagens, caminhos, gradientes e recortes do Canvas. A geração reutiliza um modelo de página e varia a identificação de cada pacote. As medidas de abertura incluem o índice e o acesso à última página. São medianas de 20 execuções após aquecimento.

| Páginas | REPDOC em bytes | Abertura e última página | Alocação mediana |
|---:|---:|---:|---:|
| 10 | 19.378 | 1,06 ms | 72.504 bytes |
| 1.000 | 1.863.007 | 5,49 ms | 1.560.720 bytes |

O PDF foi medido em processos separados, uma execução por combinação, com amostras a cada 25 ms. Os picos referem-se ao processo de exportação. Os números representam uma execução local em Windows, sem metas de desempenho garantidas.

| Páginas | Modo | Tempo | Pico gerenciado | Pico privado |
|---:|---|---:|---:|---:|
| 10 | Indexado | 381 ms | 4,07 MiB | 25,53 MiB |
| 10 | Materializado | 353 ms | 3,57 MiB | 24,78 MiB |
| 1.000 | Indexado | 1.798 ms | 15,12 MiB | 38,48 MiB |
| 1.000 | Materializado | 1.370 ms | 18,25 MiB | 40,91 MiB |

Com 1.000 páginas, os dois PDFs foram idênticos byte a byte. O modo indexado reduziu o pico gerenciado, mas levou mais tempo e alocou mais ao longo da exportação (109.310.040 contra 62.942.216 bytes). O índice e as estruturas do PDF também consomem memória à medida que o documento cresce.

## Exemplo 36D — Etiquetas agrupadas

O [exemplo 36D](../samples/Reporting.Samples.CodeFirst/Reports/Sample36D_GroupedLabels.cs) desenha quatro etiquetas de depósito em uma folha A4. Cada etiqueta usa um quadro de 88,9 mm e um segundo quadro de 83,82 mm com recuo de 2,54 mm. O quadro interno gira 90°. A tabela mostra como o motor soma os ângulos, mantendo o quadro externo no mesmo lugar.

| Posição | Quadro externo | Resultado | Code 128 | QR Code |
|---|---:|---:|---|---|
| Superior esquerda | 270° | 0° | OMNI0 | Shelf-0 |
| Superior direita | 0° | 90° | OMNI1 | Shelf-1 |
| Inferior esquerda | 90° | 180° | OMNI2 | Shelf-2 |
| Inferior direita | 180° | 270° | OMNI3 | Shelf-3 |

### Conferir no Designer e no Viewer

1. Execute `dotnet run --project samples/Reporting.Samples.BlazorServer`, abra `/designer` e escolha **36D · Etiquetas agrupadas**.
2. Dê dois cliques na primeira etiqueta e depois no quadro interno. Em **Estrutura**, selecione o logotipo ou o código. Confira as coordenadas locais em **Propriedades**.
3. Pressione **Esc** duas vezes e abra **Prévia**. Use o zoom para conferir a faixa verde, a orientação do logotipo, o texto selecionável e a área branca ao redor de cada código.
4. Para testar a composição, altere o ângulo externo da primeira etiqueta de 270° para 0°. A orientação final passa a 90°. Desfaça antes de comparar com a tabela.

### Gerar pela linha de comando

Na raiz do repositório, execute em uma pasta de saída própria para o exemplo.

```powershell
dotnet run -c Release --project samples/Reporting.Samples.CodeFirst -- --sample 36d out/36d
dotnet run --project samples/Reporting.Samples.CanvasViewer
```

Abra `labels.omnireport` ou `labels.omnireport.json` no Designer para editar a definição. No CanvasViewer, escolha **Abrir .repdoc** e compare `code-first.repdoc` com `canvas.repdoc`. Exporte o PDF de cada um. A pasta também contém os SVGs e PDFs originais para comparação. A reabertura do documento preparado dispensa a execução do código de desenho.

- **Code First** usa `Sample36D_GroupedLabels.Build()`. Os retângulos aninhados são a mesma definição carregada pelo Designer.
- **Canvas Low Level** usa `Sample36D_GroupedLabels.Draw(context)` para desenhar em um contexto ou `Record(measurer)` para gravar a página. As posições físicas incluem as margens. O exemplo usa os codificadores de `Reporting.Barcode` e envia módulos vetoriais ao Canvas. Não é necessário adicionar um motor de bandas ao Canvas.
- **Word e Excel** têm limites próprios. O teste DOCX confere as transformações das quatro imagens no arquivo. O teste XLSX verifica os nomes das prateleiras e as orientações verticais. O texto a 180° fica horizontal com o diagnóstico `TextRotationNotRepresentable`. Use o PDF para imprimir as etiquetas.

### Verificação de fidelidade

Em Windows com Edge e as dependências de [fidelity-requirements.txt](../tools/quality/fidelity-requirements.txt), use uma pasta vazia para evitar reaproveitar impressões de outra execução.

```powershell
$env:OMNIREPORT_FIDELITY_DIR = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
dotnet test tests/Rendering/Reporting.Rendering.Gdi.Tests -c Release
dotnet test tests/Printing/Reporting.Printing.WindowsSpooler.Tests -c Release
python -B tools/quality/fidelity.py $env:OMNIREPORT_FIDELITY_DIR
```

Os testes comparam as posições dos módulos, textos e imagens e reabrem as páginas do REPDOC v4 em modo indexado. O verificador rasteriza SVG e PDF a 254 dpi e compara com as saídas de Skia e GDI. Para cada autoria, exige oito códigos legíveis com tipo, valor e orientação corretos, além da faixa e do logotipo nos quatro quadrantes.

A validação do spooler usa **Microsoft Print to PDF** quando instalado. Confira se o log inclui `GroupedLabels.print.pdf` e `GroupedCanvas.print.pdf`. A impressão virtual não mede contraste, resolução ou tolerância de uma impressora física. Para homologar o equipamento, imprima em tamanho real e leia a folha com o leitor utilizado na operação.

### Desempenho do exemplo 36D

A carga repete a mesma página preparada, com quatro etiquetas e oito códigos por folha. Ela mede a gravação do pacote, o acesso à última página e a exportação. Não mede consultas a uma fonte de dados nem a criação de mil layouts distintos. Use caminhos novos para os arquivos de destino.

```powershell
$project = "benchmarks/Reporting.Benchmarks"
dotnet build $project -c Release
foreach ($n in 10, 1000) {
    $prefix = "out/36d/labels-$n"
    dotnet run -c Release --no-build --project $project -- --repeat-page out/36d/code-first.repdoc $n "$prefix.repdoc"
    foreach ($mode in "indexed", "materialized") {
        dotnet run -c Release --no-build --project $project -- --pdf-pages $mode "$prefix.repdoc" "$prefix-$mode.pdf"
    }
    Get-FileHash "$prefix-*.pdf"
}
```

No REPDOC v4, uma execução local em Release do 36D com mil cópias numeradas da mesma página gerou **6.267.720 bytes** em disco e **41.546.150 bytes** expandidos (39,62 MiB). Cada página usou 44 entradas, incluindo oito lotes que representam 1.014 retângulos. A gravação levou 3.698 ms. A abertura indexada com os limites padrão e a comparação das 1.000 páginas com os retângulos originais passaram. O carregamento integral permaneceu acima do orçamento de 32 MiB. A medição é pontual, sem comparação controlada de tempos, e não cobre produtos diferentes por etiqueta. Os modos de PDF do benchmark têm orçamentos próprios.

#### Referência histórica do v3

Com mil páginas, o arquivo v3 ocupa 10.928.628 bytes e expande para 535.437.160 bytes. Isso excede o orçamento padrão de 256 MiB. A opção `--large-fixture` aumenta apenas o limite expandido do benchmark para 640 MiB e deve ser usada exclusivamente com cargas locais conhecidas. Os limites da biblioteca e dos visualizadores permanecem inalterados.

| Páginas | REPDOC em bytes | Gravação | Mediana da última página | P95 da última página |
|---:|---:|---:|---:|---:|
| 10 | 109.917 | 117 ms | 33,20 ms | 37,13 ms |
| 1.000 | 10.928.628 | 8.046 ms | 33,77 ms | 64,27 ms |

| Páginas | PDF | Tempo | Pico gerenciado | Pico privado | Total alocado |
|---:|---|---:|---:|---:|---:|
| 10 | Indexado | 1.339 ms | 17,11 MiB | 46,72 MiB | 52.492.672 bytes |
| 10 | Materializado | 870 ms | 16,06 MiB | 44,29 MiB | 28.192.080 bytes |
| 1.000 | Indexado | 15.982 ms | 17,10 MiB | 39,03 MiB | 4.977.073.304 bytes |
| 1.000 | Materializado | 14.325 ms | 459,59 MiB | 480,99 MiB | 2.571.578.960 bytes |

Medições locais em Windows, com 20 leituras após aquecimento e uma execução por combinação para PDF em processos separados. A amostragem de memória ocorre a cada 25 ms. Os dois modos geraram PDFs idênticos byte a byte nos dois volumes. Em mil páginas, o modo indexado reduziu o pico gerenciado em aproximadamente 96%, com tempo 12% maior e mais alocações acumuladas. Para documentos pequenos, a materialização foi mais rápida nessa execução.
