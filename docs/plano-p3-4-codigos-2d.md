# P3.4 · Códigos 2D

## A · Contrato e desenho

O pacote Reporting.Barcode gera retângulos em unidades de módulo. O Canvas recebe as coordenadas normalizadas e as dimensões totais, com a margem livre incluída. Continua possível usar o Canvas sem instalar o pacote de códigos.

O contrato `IBarcodeEncoder` identifica o formato por nome e família. Símbolos lineares podem ocupar a largura e a altura disponíveis com uma legenda opcional. Matrizes e símbolos empilhados preservam as proporções fornecidas pelo codificador. A família empilhada é usada pelo PDF417.

`BarcodeEncoderRegistry.Default` reúne nove simbologias lineares, QR Code e Data Matrix. Use `With` para configurar uma instância separada. A alteração vale apenas para quem utiliza essa instância. O motor de bandas usa o registro padrão com o nível de correção do QR configurado no controle.

```csharp
using Reporting.Barcode;

var registry = BarcodeEncoderRegistry.Default.With(
    new DataMatrixBarcodeEncoder(new DataMatrixOptions { Columns = 18, Rows = 8 }));

var result = registry.Encode("DataMatrix", "A12");
if (result.Geometry is null)
{
    Console.Error.WriteLine($"{result.ErrorCode} {result.ErrorMessage}");
}
```

| Código | Significado |
|---|---|
| BAR001 | Valor vazio |
| BAR002 | Valor ou configuração inválida |
| BAR003 | Capacidade excedida |
| BAR004 | A projeção do motor de bandas produziu um retângulo sem área |
| BAR008 | Codificador indisponível |

A paginação registra em `RenderedReport.Diagnostics` no máximo um aviso por código e identificador de controle, sem copiar o dado da etiqueta. O símbolo inválido é omitido e os demais registros continuam. A resolução interna do documento não garante legibilidade na impressora. Valide o tamanho físico dos módulos e o contraste na mídia de destino.

## B · Data Matrix ECC200

No callback de desenho do Canvas, com `Reporting.Barcode` importado, use o seguinte exemplo. A área de 40 × 20 mm é suficiente para uma matriz de 18 × 8 módulos com um módulo livre em cada lado. Mantenha o fundo claro e sem elementos na margem.

```csharp
var symbol = DataMatrixEncoder.Encode("A12", new DataMatrixOptions
{
    Shape = DataMatrixShape.Rectangle,
    Columns = 18,
    Rows = 8,
    QuietZoneModules = 1
});

page.MatrixCode(symbol.NormalizedBars(), symbol.ViewBoxWidth, symbol.ViewBoxHeight,
    box => box.At(10, 10).Size(40, 20).Angle(0));
```

- Para dimensionamento automático, omita as duas dimensões. A seleção usa a menor capacidade suficiente dentro de `Auto`, `Square` ou `Rectangle`. O conjunto clássico inclui 24 quadrados de 10 × 10 a 144 × 144 e seis retângulos de 18 × 8 a 48 × 16. As medidas excluem a margem. A rotação aceita 0°, 90°, 180° e 270°.
- O padrão é UTF-8 com ECI 26 quando há caracteres fora de ASCII. Também é possível selecionar `DataMatrixTextEncoding.Ascii` ou `Latin1`. Caracteres incompatíveis são rejeitados. Para conteúdo binário use `DataMatrixEncoder.EncodeBytes(new byte[] { 0, 255, 42 })`.
- O codificador usa pares numéricos, ASCII, extensão de caracteres e Base 256. Os limites máximos são 3.116 dígitos ou 1.556 bytes brutos. A capacidade de um texto depende da codificação. A API direta lança `ArgumentException` para entradas inválidas e `BarcodeCapacityException` para excesso de dados. Não há truncamento.
- Fora desta entrega ficam DMRE, otimizações C40, Text, X12 e EDIFACT. Para dados estruturados, selecione explicitamente [Elementos GS1](gs1-validacao.md).

A tabela de símbolos e a disposição dos módulos foram adaptadas do [ZXing](https://github.com/zxing/zxing/tree/master/core/src/main/java/com/google/zxing/datamatrix/encoder). O pacote inclui a [atribuição](../src/Reporting.Barcode/ATTRIBUTION.md) e a licença Apache 2.0.

## C · Autoria e interoperabilidade

### Designer

Insira **Código de barras** na banda. Abra o editor com dois cliques e selecione **Data Matrix** em **Simbologia**. Informe `Fields.Code` como conteúdo para usar o valor de cada registro. Para um literal com zeros à esquerda, use `'0012'`. Mantenha as duas dimensões em zero para a seleção automática. Para fixar o tamanho, informe as colunas e as linhas em módulos, por exemplo 18 e 8. A largura e a altura do controle continuam em milímetros.

As opções de formato, dimensões, margem livre e codificação aceitam expressões pelo botão **fx**. O texto legível abaixo do código se aplica aos formatos lineares. A superfície de desenho usa uma amostra. Confira o conteúdo real na prévia.

### Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Elements;

var report = ReportBuilder.Create("Labels")
    .DataSource("Items", new[] { new { Code = "0012", Turn = 90, Columns = 18 } })
    .DetailDataSet("Items")
    .Detail(d => d.Height(45)
        .DataMatrix("Fields.Code", BarcodeMatrixShape.Rectangle, columns: 18, rows: 8,
            quietZoneModules: 1, textEncoding: BarcodeTextEncoding.Utf8)
        .Bounds(0, 0, 40, 40)
        .Bind("Angle", "Fields.Turn")
        .Bind("MatrixColumns", "Fields.Columns"))
    .Build();

var document = await report.PaginateAsync();
```

O atalho cria o mesmo `BarcodeElement` de `.Barcode("Fields.Code", BarcodeSymbology.DataMatrix)`. Os caminhos de expressão são `Expression`, `Symbology`, `MatrixShape`, `MatrixColumns`, `MatrixRows`, `QuietZoneModules`, `TextEncoding` e `Angle`. O resultado de uma expressão vinculada ao conteúdo é tratado como dado, inclusive quando contém zeros iniciais.

### Canvas

Se a aplicação já referencia `Reporting.Layout`, importe `Reporting.Rendering.Fluent` e `Reporting.Barcode` para usar o atalho. Ele aceita texto ou bytes e usa o mesmo desenho proporcional.

```csharp
page.DataMatrix("0012", box => box.At(10, 10).Size(40, 40).Angle(90),
    new DataMatrixOptions { Columns = 18, Rows = 8 });
```

Para uma aplicação mínima que usa somente o Canvas e o codificador, mantenha a chamada a `MatrixCode` da etapa B. O Canvas recebe os valores já calculados pela aplicação. Não é preciso instalar o motor de bandas para desenhar a matriz.

### Arquivos e saídas

Os formatos nativos JSON e pacote, REPX e REPJSON guardam as opções e expressões. O REPDOC v4 guarda os retângulos já posicionados. A reabertura dispensa o codificador e a fonte original.

No RDL, o exportador emite um Textbox e a propriedade personalizada `omni:DataMatrix`. O OmniReport usa essa propriedade para reconstruir o símbolo. Um leitor que a ignore recebe apenas a representação textual e pode remover os metadados ao salvar. O aviso `RDL_DATAMATRIX` permite detectar essa limitação e o modo estrito recusa a gravação antes de escrever no fluxo. Em tabelas simples, o Data Matrix volta no detalhe com a fonte de dados e os vínculos de expressão. Itens livres do Body voltam no cabeçalho do relatório. O aviso `RDL_DETAIL_SCOPE` sinaliza a perda da repetição de detalhes vinculados fora de tabelas simples. Para intercâmbio com fidelidade de desenho, prefira o PDF ou REPDOC.

## D · Editor de códigos e análise de impressão

### Teste no Designer

1. Abra o exemplo **27 · Inventory labels** e dê dois cliques no código de barras da banda de detalhe. O mesmo editor atende os formatos lineares, QR Code e Data Matrix.
2. Escolha **Data Matrix** em **Simbologia** e mantenha `Fields.Sku` no conteúdo. Clique em **Testar com dados do relatório**. O teste usa o rascunho, as fontes, os parâmetros, as funções e os limites da prévia. A lista contém até 100 ocorrências visíveis, na ordem de emissão da banda. O registro 1 deve retornar `ST-1001` e o registro 20, `ST-1020`.
3. Compare os formatos quadrado e retangular. **Tamanho do símbolo** preenche as duas dimensões de uma vez. **Automático** zera as duas. A lista respeita o formato escolhido e informa a capacidade em palavras-código. A capacidade inclui indicadores de codificação e não equivale à quantidade de caracteres. Quando as dimensões são vinculadas por expressão, edite o vínculo pelo botão **fx**.
4. Compare 203, 300 e 600 DPI. O seletor serve apenas à análise. Não altera o relatório, o arquivo salvo ou o driver da impressora. A análise considera o tamanho em milímetros, a rotação em quartos de volta e os módulos de margem. A prévia mostra as barras ou módulos em preto sobre branco, sem reproduzir cores e legendas do documento final.
5. **Limpar teste** retorna à prévia literal. **Cancelar** descarta as alterações. **Aplicar** registra uma edição no histórico. A prévia interativa limita o valor a 4.096 caracteres. O teste de dados requer uma fonte disponível e não inventa registros. Ao alterar a expressão, teste novamente.

O editor avisa quando há menos de dois pontos por módulo. É um critério preventivo do produto. Abaixo desse valor, experimente aumentar a área física ou a resolução. Nas matrizes, a escala respeita o menor eixo disponível. Quando mais de 25% de um dos eixos fica livre, a interface explica a centralização. A margem livre é parte do símbolo e precisa permanecer sem tinta. Verifique também contraste, papel e qualidade de impressão com o leitor de destino.

### Mesma análise no Code First

Com o relatório da etapa C, use os tipos de `Reporting.Layout`, `Reporting.Barcode` e `Reporting.Elements`. O índice de ocorrência começa em zero. O teste captura o conteúdo e as opções após as expressões da banda.

```csharp
var item = (BarcodeElement)report.Definition.Detail.Elements.Single();
var request = new PaginationRequest
{
    Definition = report.Definition,
    DataSources = report.DataSources
};
var test = await new ReportPaginator().TestBarcodeAsync(request, item.Id, recordIndex: 0);
if (test.Barcode is { } code && test.Value is { } value)
{
    var encoded = BarcodeInspector.Encode(code, value);
    if (encoded.Geometry is { } geometry && encoded.Family is { } family)
    {
        var analysis = BarcodePrintAnalysis.Measure(geometry, family,
            code.Bounds.Width.ToMm(), code.Bounds.Height.ToMm(), 203, code.Angle);
        Console.WriteLine(analysis.DotsPerModule);
    }
    else
    {
        Console.Error.WriteLine(encoded.ErrorCode);
    }
}
```

### Mesmo cálculo no Canvas Low Level

A análise está em `Reporting.Barcode` e usa a geometria antes do desenho. O exemplo abaixo dispensa `Reporting.Layout`, Designer e fontes de dados.

```csharp
var matrix = DataMatrixEncoder.Encode("ST-1001");
var analysis = BarcodePrintAnalysis.Measure(matrix, BarcodeFamily.Matrix, 54, 17, 300);
Console.WriteLine($"{matrix.DataCodewords}/{matrix.Capacity}");
Console.WriteLine(analysis.DotsPerModule);
page.MatrixCode(matrix.NormalizedBars(), matrix.ViewBoxWidth, matrix.ViewBoxHeight,
    box => box.At(4, 21).Size(54, 17));
```

Use `DataMatrixSize.All` para consultar as dimensões e capacidades aceitas. Para códigos lineares, passe `BarcodeFamily.Linear`. Para QR Code, passe `BarcodeFamily.Matrix`. O cálculo usa a orientação da caixa final e a largura física do módulo no eixo de leitura.

## Como validar

No Windows, com o Microsoft Edge e o ambiente Python de fidelidade ativo e as dependências de `tools/quality/fidelity-requirements.txt`, execute na raiz do repositório.

```powershell
$env:OMNIREPORT_DATAMATRIX_DIR = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
dotnet test tests/Reporting.Barcode.Tests -c Release
dotnet test tests/Rendering/Reporting.Rendering.Gdi.Tests -c Release
python -B tools/quality/datamatrix.py $env:OMNIREPORT_DATAMATRIX_DIR
```

O ZXing-C++ confere os bytes e a orientação de 38 imagens em quatro ângulos. Outras oito leituras verificam uma matriz retangular desenhada com quatro rotações no Canvas, salva em REPDOC e reproduzida no Skia e no GDI. Mais oito leituras usam o SVG no Edge e o PDF rasterizado pelo PDFium, preservando o valor 0012. Para conferir o Viewer, abra o arquivo Matrix.repdoc da pasta de validação no exemplo CanvasViewer. O leitor é utilizado somente na validação.

## Etapas seguintes

- **E · Concluída** · [GS1, identificadores de aplicação e Digital Link](plano-p3-4e-gs1.md). E.1 a E.5 incluem [exemplos e medições](gs1-etiquetas.md), catálogo, validação, GS1 DataMatrix, GS1-128 e Digital Link em QR e Data Matrix. Consulte o [guia GS1](gs1-validacao.md).
- **F · F.1 a F.5 implementadas** · [PDF417, comparação e plano de implementação](plano-p3-4f-pdf417.md).
- **G** · Aztec em etapa independente.
- **H** · Exemplos e validação integrada nas quatro orientações, incluindo SVG, PDF e impressão.
