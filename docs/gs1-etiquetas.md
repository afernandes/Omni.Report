# Etiquetas GS1 nos exemplos 37 a 39

Os [exemplos](../samples/Reporting.Samples.CodeFirst/Reports/Gs1) usam dados fictícios. Substitua os identificadores pelos atribuídos à sua operação e configure o domínio do Digital Link no host. O endereço `example.org` demonstra a sintaxe. Nenhuma consulta ao endereço é necessária para gerar ou validar a etiqueta.

| Exemplo | Papel | Conteúdo do primeiro registro |
| --- | --- | --- |
| 37 · Logística | 140 × 70 mm | GS1-128 com SSCC `(00)106141400000000010` |
| 38 · Rastreabilidade | 90 × 42 mm | GS1 DataMatrix com `(01)09520123456788(11)260101(17)271231(10)L000001(21)000001` |
| 39 · Varejo | 90 × 42 mm | EAN-13 `9520123456788` e QR `https://example.org/01/09520123456788/10/L000001/21/000001` |

O exemplo 27 distribui etiquetas de 90 × 42 mm em duas colunas A4. Os exemplos 38 e 39 usam a mesma área em páginas individuais. O 37 reserva 111,76 mm de largura para o símbolo, além do espaço para o título e a referência. Evite reduzi-lo para caber em uma coluna do exemplo 27.

## Experimentar no navegador

Execute `dotnet run --project samples/Reporting.Samples.BlazorServer`. Abra `/designer`, escolha o número do exemplo na barra superior e abra **Prévia**. Confira as três páginas, de REF 000001 a REF 000003. No layout, abra o editor do símbolo e compare os campos com o [guia de validação](gs1-validacao.md).

A galeria apresenta as versões Code First e Canvas. Acesse `/report/gs1-logistics`, `/report/gs1-traceability` ou `/report/gs1-retail`. Acrescente `-canvas` ao final da rota para ver o desenho de baixo nível. O Designer carrega a mesma definição criada por `Build()`. O método `Record()` desenha diretamente no Canvas com os mesmos registros.

```csharp
using Reporting.Rendering.Skia;
using Reporting.Samples.CodeFirst.Reports;

var example = new Sample38_Traceability();
var report = await example.Build(3).PaginateAsync();
using var metrics = new SkiaRenderingContext();
var drawing = example.Record(metrics, 3);
```

## Gerar arquivos

```powershell
dotnet run -c Release --project samples/Reporting.Samples.CodeFirst -- --sample gs1 out
```

Troque `gs1` por `37`, `38` ou `39` para selecionar um modelo. Cada pasta contém a definição em pacote e JSON, os documentos preparados REPDOC, os PDFs de três páginas e o SVG da primeira página de cada versão. Ao reutilizar a definição, forneça a fonte `Labels` e a configuração de Digital Link do host.

## Medições de paginação incremental

```powershell
dotnet build benchmarks/Reporting.Benchmarks -c Release
foreach ($size in 10000, 100000) {
    foreach ($sample in 37, 38, 39) {
        dotnet benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll --gs1 $sample $size
        if ($LASTEXITCODE) { throw "Falha no exemplo $sample" }
    }
}
```

Uma execução por combinação em Windows, .NET 10 Release, com `DOTNET_PROCESSOR_COUNT=6`. Cada processo aqueceu com 100 registros e executou coleta de lixo antes de iniciar a medição. O cronômetro inclui a construção do relatório, a paginação e a conferência de ordem e presença de retângulos por página. A primeira página é o instante de entrega ao consumidor. O pico corresponde à memória residente máxima do processo, incluindo aquecimento. As alocações gerenciadas acumuladas por etiqueta incluem memória que o coletor pode recuperar.

| Exemplo | Etiquetas | Primeira página (ms) | Total (s) | Pico (MiB) | Bytes alocados por etiqueta |
| --- | ---: | ---: | ---: | ---: | ---: |
| 37 | 10.000 | 19,22 | 1,464 | 61,5 | 29.690 |
| 37 | 100.000 | 10,94 | 3,111 | 67,6 | 29.501 |
| 38 | 10.000 | 9,16 | 1,933 | 67,8 | 106.598 |
| 38 | 100.000 | 10,16 | 8,660 | 65,6 | 106.557 |
| 39 | 10.000 | 9,48 | 7,221 | 73,2 | 303.786 |
| 39 | 100.000 | 13,42 | 70,096 | 70,4 | 305.217 |

As seis execuções entregaram todas as páginas sem diagnósticos. `StreamPagesWithDiagnosticsAsync` informa os diagnósticos ao consumir a sequência até o fim. O teste falha se a conclusão faltar. O cenário 39 gerou 58.612.820 retângulos com 100 mil registros. Vale medir separadamente o custo da codificação QR e da construção das primitivas antes de otimizar. Os tempos excluem exportação, impressão e leitura por scanner. A comparação de leitura usa amostras separadas.

## Reproduzir a verificação digital

Em Windows x64 com Edge, instale os pacotes de `tools/quality/fidelity-requirements.txt`. Use uma pasta nova de evidências. Para a etapa de impressão, habilite Microsoft Print to PDF. A [CI](../.github/workflows/ci.yml) usa o [GS1 Syntax Engine 1.4.1](https://github.com/gs1/gs1-syntax-engine/releases/tag/1.4.1) apenas nos testes e confere o SHA-256 do ZIP antes de extrair. Aponte `$sdk` para essa pasta extraída.

```powershell
$env:OMNIREPORT_DATAMATRIX_DIR = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
dotnet test tests/Reporting.Barcode.Tests -c Release --filter FullyQualifiedName~DataMatrixEncoderTests
dotnet test tests/Rendering/Reporting.Rendering.Gdi.Tests -c Release --filter "FullyQualifiedName~DataMatrixRotationTests|FullyQualifiedName~Gs1RotationTests"
dotnet test tests/Printing/Reporting.Printing.WindowsSpooler.Tests -c Release --filter FullyQualifiedName~Gs1LabelTests
python -B tools/quality/datamatrix.py $env:OMNIREPORT_DATAMATRIX_DIR
python -B tools/quality/gs1_labels.py "$env:OMNIREPORT_DATAMATRIX_DIR/labels" "$sdk/gs1encoders.dll"
```

- No Edge, as capturas da primeira página dos três exemplos no Designer e no Viewer de Code First e Canvas permitiram recuperar os 12 símbolos. A leitura das três páginas de cada par de PDFs também coincidiu.
- Após reabrir o REPDOC, o ZXing-C++ confirmou os identificadores AIM e os bytes da primeira etiqueta em SVG, PDF, Skia e GDI, totalizando 96 leituras em 203, 300 e 600 DPI. O separador ASCII 29 entre lote e série do exemplo 38 foi preservado.
- A regressão das quatro orientações verifica 64 leituras. O motor oficial recuperou os campos dos três exemplos e das 32 leituras de Digital Link, inclusive caracteres escapados.
- A impressora virtual gerou seis PDFs de três páginas em A4. As 24 leituras da primeira etiqueta passaram. O verificador recorta o papel excedente sem redimensionar e compara a largura detectada com a do PDF direto, com tolerância de 2% ou três pixels, o que for maior. Sem o driver, a contagem de leituras virtuais fica em zero.

## Homologação física pendente

Para cada impressora, configure a mídia real, escala de 100% e ajuste automático desativado. Confira as áreas livres e a dimensão de módulo em pontos com `mm × DPI / 25,4`. Prefira módulos inteiros e repita a análise do perfil após mudar dimensões. Registre modelo, resolução, mídia, temperatura e velocidade. Leia a primeira e a última etiqueta, confira o SSCC, o separador, os zeros à esquerda e a equivalência do GTIN dos dois símbolos de varejo. Registre o resultado de um verificador de qualidade adequado. A decodificação digital não certifica a qualidade física.
