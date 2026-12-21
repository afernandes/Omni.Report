# Diagnóstico de contêineres e imagens no PDF

## Conferir uma composição no Designer

Abra **Problemas** pela barra de status. Cada aviso identifica a banda, os contêineres e o componente. Selecione o aviso para entrar no grupo e editar o filho. Para um componente deslocado que cabe no quadro, use a ação de mover para dentro, confirme e confira o resultado. A alteração pode ser desfeita. Para um componente maior que o quadro, ajuste o tamanho ou o contêiner.

- `AREA001` verifica as coordenadas locais conhecidas durante a autoria. Um quadro de 30 × 60 mm a 90° ou 270° oferece 60 × 30 mm aos filhos. O filho de 45 × 5 mm na origem cabe. Em 0° ou 180° ele ultrapassa a largura. Cada nível usa o próprio ângulo. A altura da banda de fluxo não é tratada como recorte fixo.
- `AREA002` registra durante a paginação o excesso efetivo no quadro imediato, inclusive após expressões e medição do texto. A lista contém no máximo um aviso por identificador do filho, mesmo que o detalhe se repita. Na prévia, o painel evita duplicar o aviso estático. Confira com dados representativos, pois uma expressão pode mudar a cada registro.
- A verificação considera os retângulos de layout. Ela não mede a tinta de cada glifo nem os cantos arredondados. O recorte continua ativo. No Canvas Low Level o desenho é explícito e não há árvore de elementos para o analisador. Use as coordenadas locais do mesmo quadro em `page.Container`.

No Code First, examine os dois momentos separadamente.

```csharp
var report = ReportBuilder.Create("Label")
    .Detail(b => b.Height(70)
        .Rectangle(c => c.Label("Product").Bounds(0, 0, 45, 5))
        .Bounds(0, 0, 30, 60).Angle(90))
    .Build();

var designIssues = new ReportAnalyzer().Analyze(report.Definition);
var rendered = await report.PaginateAsync();
var clipping = rendered.Diagnostics.Where(d => d.Code == "AREA002");
```

## Escolher a política de imagens

```csharp
var options = new PdfExportOptions
{
    CompressImages = true,
    ImageQuality = 90,
    MaxImageDpi = 150
};
var exporter = new SkiaPdfExporter(options);
exporter.Export(rendered, output);
```

O mesmo exportador aceita o relatório gravado pelo Canvas com `recorder.ToRenderedReport()` e a leitura por página com `await exporter.ExportAsync(package, output)`. Use `builder.UsePdfOutput(options)` para registrar o exportador no host. Para configurar o adaptador padrão do Viewer e do Designer, registre `services.AddSingleton(options)`. Uma fábrica `IPdfExporterFactory` fornecida pela aplicação tem precedência.

| Opção | Padrão e efeito |
|---|---|
| `CompressImages` | Desativada. Preserva a fidelidade sem solicitar nova codificação com perdas. O PDF ainda pode comprimir dados sem perdas. Ative para permitir JPEG em imagens opacas. O Skia pode incorporar um JPEG existente diretamente. |
| `ImageQuality` | 90, de 1 a 100. Atua ao codificar JPEG. O canal alfa é preservado nas imagens transparentes. |
| `MaxImageDpi` | Nulo. Um inteiro positivo limita a resolução conforme o tamanho de impressão, inclusive em marcas-d’água. Funciona independentemente da qualidade. Nunca amplia a imagem. |
| `SubsetFonts` | Ativada. Incorpora o subconjunto de glifos quando a fonte permite. |
| `Title`, `Author`, `Subject`, `Keywords`, `Creator`, `Producer`, `CreationDate` | Metadados do documento. O produtor padrão é OmniReport. Sem data explícita, usa o instante UTC da exportação. |

Para etiquetas, logotipos com traços finos ou códigos enviados como imagem, prefira os padrões. Texto e geometria vetorial continuam vetoriais. A redução é feita na saída e não altera a fonte nem o REPDOC.

## Medição local

Uma página com imagem de 1.200 × 600 pixels em 101,6 × 50,8 mm, cores sintéticas com ruído, JPEG de entrada com qualidade 95. Execução Release no Windows, uma rodada de aquecimento e mediana de cinco exportações em memória, com o relatório e o pacote já preparados. Os tempos variam com a máquina e a carga. Os tamanhos coincidiram nas duas rotas.

| Origem | Política | Bytes | Integral (ms) | Indexado (ms) |
|---|---|---:|---:|---:|
| PNG | Padrão | 1.889.323 | 144 | 258 |
| PNG | Qualidade 90 | 505.170 | 90 | 112 |
| PNG | Qualidade 50 | 200.739 | 74 | 110 |
| PNG | Qualidade 90, 150 dpi | 99.304 | 40 | 70 |
| JPEG | Padrão | 644.858 | 4 | 17 |
| JPEG | Qualidade 90 | 644.858 | 4 | 24 |
| JPEG | Qualidade 50 | 644.858 | 5 | 19 |
| JPEG | Qualidade 90, 150 dpi | 95.986 | 42 | 53 |

O JPEG já codificado dispensou nova codificação nas três primeiras políticas. O limite de 150 dpi reduz a amostra para 600 × 300 pixels e exige reprocessamento. As medições não representam uma garantia de economia para imagens pequenas ou outros documentos.
