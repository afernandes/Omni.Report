# Rotação de imagens e códigos

A propriedade `Angle` aceita 0°, 90°, 180° e 270° no sentido horário. A posição, as dimensões externas, o fundo e a borda permanecem fixos. Um giro de 90° ou 270° troca os eixos locais. Para desenhar um código de 78 × 22 mm na vertical, reserve **22 mm de largura e 78 mm de altura**.

## Designer

1. Abra **36C · Imagens e códigos girados**.
2. Selecione a imagem, o código linear ou o QR Code. Escolha o ângulo na barra de formatação ou em **Aparência → Ângulo**. O botão de giro avança 90° e **Ctrl+Z** desfaz a edição.
3. Para variar por registro, use **fx** com `IIf(Fields.Vertical, 90, 0)`. Ajuste também as dimensões se o espaço disponível variar. Um valor inválido interrompe a paginação com diagnóstico.
4. Abra **Prévia**. A superfície de edição usa símbolos ilustrativos. Na prévia, confira os valores reais de `OMNI0` a `OMNI3` e de `Shelf-0` a `Shelf-3`.

## Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Elements;

var report = ReportBuilder.Create("Warehouse")
    .Detail(d => d.Height(90)
        .Image(bytes: logo).Bounds(35, 5, 30, 20).ImageSizing(ImageSizing.Fit).Angle(90)
        .Barcode("'OMNI1'").Bounds(5, 5, 22, 78).Font("Arial", 7).Angle(90)
        .Barcode("'Shelf-1'", BarcodeSymbology.QrCode).Bounds(35, 30, 44, 38).Angle(90))
    .Build();
```

`logo` contém os bytes da imagem. Use `.Bind("Angle", "Fields.Turn")` para obter a orientação da fonte de dados. Definir um ângulo literal depois de `Bind` remove essa expressão.

## Canvas Low Level

Para codificar os valores, referencie também `Reporting.Barcode`. O Canvas recebe a geometria normalizada e continua independente do Core e do codificador. Dentro de `DrawPage`, use o parâmetro `page` do callback.

```csharp
using Reporting.Barcode;
using Reporting.Rendering.Fluent;

var linear = Barcode1DEncoder.Encode(BarcodeSymbology.Code128, "OMNI1");
var qr = QrEncoder.ToGeometry(QrEncoder.EncodeUtf8("Shelf-1"));

page.Image(logo, i => i.At(35, 5).Size(30, 20).Angle(90));
page.Barcode(linear.NormalizedBars(), b => b.At(5, 5).Size(22, 78)
    .Angle(90).Caption("OMNI1"));
page.QrCode(qr.NormalizedBars(), q => q.At(35, 30).Size(44, 38).Angle(90));
```

Para desenho direto, use `page.Context.DrawImage(logo, bounds, Reporting.Elements.ImageSizing.Fit, 90)`. Renderizadores externos precisam implementar a sobrecarga de quatro argumentos para aceitar o giro. A implementação padrão rejeita ângulos diferentes de zero se o renderizador não oferecer suporte.

## Geometria e persistência

- **R.6D.1** — A projeção usa coordenadas inteiras para preservar os limites compartilhados entre módulos.
- **R.6D.2** — A imagem é ajustada antes do giro. `Fit` preserva a proporção, `Fill` recorta a origem, `Stretch` ocupa a caixa e `Native` mantém o tamanho intrínseco a 96 dpi com recorte.
- **R.6D.3** — O código linear reserva dez módulos de margem lateral no exemplo e gira a legenda junto com as barras. A legenda opcional do Canvas recebe o texto já resolvido.
- **R.6D.4** — O QR Code usa o menor lado da caixa, permanece quadrado e centralizado e mantém quatro módulos de margem no exemplo. Use fundo claro e não sobreponha objetos à margem.
- **R.6D.5** — Omni JSON, Omni Package, REPX e REPJSON preservam a autoria. O REPDOC grava a orientação da imagem e os vetores já projetados dos códigos. Use um leitor atualizado. O RDL emite `RDL_GRAPHIC_ANGLE` e o modo estrito impede a perda silenciosa. O Word usa a transformação da imagem incorporada. A fidelidade de leitura deve ser conferida nas saídas gráficas.

## Como reproduzir a validação no Windows

Com o Edge instalado, use uma pasta nova para as evidências. O teste de impressão usa o Microsoft Print to PDF quando disponível.

```powershell
$env:OMNIREPORT_FIDELITY_DIR = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
dotnet test tests/Rendering/Reporting.Rendering.Gdi.Tests -c Release
dotnet test tests/Printing/Reporting.Printing.WindowsSpooler.Tests -c Release --filter FullyQualifiedName~RotatedSymbols
python -m pip install -r tools/quality/fidelity-requirements.txt
python -B tools/quality/fidelity.py $env:OMNIREPORT_FIDELITY_DIR
```

O verificador compara formato, conteúdo e orientação com ZXing em PNG do Skia, GDI, SVG no Edge e PDF rasterizado a 254 dpi. Também verifica `Symbols.print.pdf` quando gerado pela impressora virtual. A matriz cobre Code 128 e QR Code nas quatro orientações. Para homologar uma etiqueta física, valide novamente na impressora e no leitor de destino, com o papel e a resolução reais.
