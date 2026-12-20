# Rotação de texto

A propriedade `Angle` gira o conteúdo de rótulos e caixas de texto simples em graus no sentido horário. A posição, a largura, a altura declarada, a borda e o fundo pertencem à caixa física. A rotação troca os eixos internos usados para distribuir e alinhar o texto.

| Ângulo | Direção da leitura | Largura disponível para compor uma linha | Dimensionamento |
| --- | --- | --- | --- |
| 0° | Esquerda para direita | Largura da caixa | Normal |
| 90° | Cima para baixo | Altura da caixa | Caixa fixa |
| 180° | Direita para esquerda, texto invertido | Largura da caixa | Preserva crescimento e redução |
| 270° | Baixo para cima | Altura da caixa | Caixa fixa |

## Designer

1. Insira um **Rótulo** e defina largura de 15 mm e altura de 60 mm.
2. Em **Propriedades → Aparência → Ângulo**, escolha **90°** ou **270°**. Em inglês, procure **Appearance → Angle**.
3. Em uma **Caixa de texto**, desative **Pode crescer** e **Pode encolher** para usar texto vertical. Aumente a altura para acomodar linhas mais compridas ou a largura para acomodar mais linhas.
4. Para variar conforme o registro, use o botão **fx**. Por exemplo, com um campo booleano `Vertical`, use `IIf(Fields.Vertical, 270, 0)`. A área de desenho usa o valor literal e a prévia resolve a expressão com os dados.

O conteúdo que ultrapassa a área é recortado. O alinhamento é relativo ao texto antes do giro. Por exemplo, com 90°, o início da linha fica no alto da caixa. Para ler de baixo para cima, escolha 270°.

### Atalhos na barra de formatação

Selecione um rótulo ou uma caixa de texto na banda. O botão **Girar texto 90° no sentido horário** avança de 0° para 90°, 180°, 270° e volta a 0°. A lista **Rotação do texto** exibe a direção da leitura ao lado de cada ângulo. Com o teclado, use Tab para chegar ao botão, Espaço para girar ou as setas na lista para escolher o ângulo.

Para editar vários itens, segure Ctrl e clique nos textos. Quando a lista indicar **Valores mistos**, o botão gira cada texto a partir da própria orientação. A lista aplica um único ângulo a todos. Ctrl+Z desfaz a operação inteira e Ctrl+Y a refaz.

- Se algum ângulo depender de uma expressão, a lista mostra **fx**. Edite a expressão de **Ângulo** em Propriedades.
- A barra desabilita as direções incompatíveis com qualquer item selecionado e explica a restrição. Os ajustes de crescimento, redução e quebra de página são preservados. Para corrigir uma combinação inválida, selecione 0° ou ajuste o comportamento da caixa.
- Se o texto vertical quebrar em várias linhas, aumente a altura da caixa. O botão mantém as dimensões e a posição originais.

## Code First

```csharp
using Reporting.CodeFirst;

var report = ReportBuilder.Create("Sales")
    .DataSource("Regions", new[] { new { Name = "North", Vertical = true } })
    .DetailDataSet("Regions")
    .Detail(band => band.Height(65)
        .Label("Sales").Bounds(0, 0, 15, 60).Angle(90)
        .Text("Fields.Name").Bounds(20, 0, 15, 60)
            .Bind("Angle", "IIf(Fields.Vertical, 270, 0)"))
    .Build();

var pages = await report.PaginateAsync();
```

Use `Angle(0)` para voltar ao valor horizontal e remover uma expressão anterior nessa propriedade. Para manter um valor literal de reserva, defina o ângulo antes de `Bind`.

## Canvas Low Level

O mesmo estilo serve para desenho direto e gravação. O exemplo usa `canvas` do tipo `IRenderingContext` e os namespaces `Reporting.Geometry`, `Reporting.Paper`, `Reporting.Rendering` e `Reporting.Rendering.Fluent`.

```csharp
canvas.DrawPage(PageSetup.A4Portrait, page =>
{
    page.Text("Sales", text => text.At(10.Mm(), 10.Mm())
        .Size(15.Mm(), 60.Mm()).Angle(90));

    var box = new Rectangle(30.Mm(), 10.Mm(), 15.Mm(), 60.Mm());
    var style = TextStyle.Default with { Angle = 270 };
    var size = page.Context.MeasureText("North", style, box.Height);
    page.Context.DrawText("North", box, style);
});
```

A largura máxima de medição é relativa à linha antes do giro. Por isso o exemplo passa `box.Height`. O tamanho devolvido já está nos eixos físicos da página. No Canvas, o aplicativo calcula o ângulo em C# antes de desenhar.

## Validação e arquivos

- Os valores permitidos são 0, 90, 180 e 270. O motor rejeita valores intermediários sem arredondar. A pré-validação confere combinações fixas. Valores dependentes de dados são conferidos quando o registro é processado.
- Texto formatado e caixas com quebra entre páginas (`CanBreak`) exigem 0°. A restrição também se aplica ao texto formatado do Canvas.
- Omni JSON, Omni Package, REPX e REPJSON preservam a autoria. O REPDOC guarda o ângulo já resolvido para cada ocorrência.
- A orientação em formatos editáveis depende dos recursos do destino. Consulte a tabela a seguir.

## Exemplo 36 · Etiquetas rotacionadas

No Designer do aplicativo de exemplos, abra **36 · Etiquetas rotacionadas** e execute a prévia. O [mesmo relatório em Code First](../samples/Reporting.Samples.CodeFirst/Reports/Sample36_RotatedLabels.cs) usa duas colunas, 24 produtos e 12 etiquetas por folha. O título **Inventory** tem 90°, o código varia por registro e o link **Catalog** tem 270°.

```csharp
var report = Sample36_RotatedLabels.Build();
var document = await report.PaginateAsync();
```

1. Pesquise `SKU-000002` e `SKU-000004`. A leitura do primeiro código ocorre de cima para baixo e a do segundo, de baixo para cima.
2. No SVG, selecione o texto. O destaque usa os limites dos caracteres transformados para as coordenadas da tela quando existe um único trecho identificável. Em PNG ou quando a identificação é ambígua, a pesquisa usa a caixa visível.
3. Clique em **Catalog** para abrir o endereço de demonstração. O botão de detalhe de um relatório com `Drillthrough` exige que o aplicativo forneça `OpenDetailAsync`. A área de interação de um texto simples é a caixa física limitada pelos recortes retangulares.
4. No Designer, selecione o código e abra **Ângulo → fx**. O campo `Fields.Degrees` fornece o giro. No Canvas, use o valor numérico já resolvido em `.Angle(...)`.

## Exportação e interoperabilidade

| Destino | 90° | 270° | 180° |
| --- | --- | --- | --- |
| SVG e PDF | Texto girado | Texto girado | Texto invertido |
| Excel, modo relatório | −90° no ClosedXML | +90° no ClosedXML | Texto horizontal com aviso |
| Word | Célula de cima para baixo | Célula de baixo para cima | Texto horizontal com aviso |
| RDL, texto simples | `WritingMode=Vertical` | `WritingMode=Rotate270` | Texto horizontal com diagnóstico |

Word e Excel preservam a orientação de leitura nas células editáveis. As dimensões podem variar em relação à página impressa. O modo de análise do Excel exporta dados. Para receber o aviso agregado `text-rotation-not-representable`, configure `OnWarning` em cada exportador.

```csharp
var warnings = new List<ExportWarning>();
var excel = new ExcelExporter(new ExcelExportOptions { OnWarning = warnings.Add });
var word = new DocxExporter(new DocxExportOptions { OnWarning = warnings.Add });
excel.Export(document, excelStream);
word.Export(document, wordStream);
```

O RDL usa [WritingMode](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/set-text-box-orientation-report-builder-and-ssrs?view=sql-server-ver17). A exportação de 180° ou de uma expressão em `Angle` gera `RDL_TEXT_ANGLE`. O modo estrito bloqueia a gravação antes de escrever. Na importação, um modo desconhecido, dinâmico ou incompatível com a caixa produz o mesmo diagnóstico e mantém a orientação horizontal no modo permissivo. O modo estrito rejeita o relatório.

Consulte as [medições do exemplo 36](benchmarks.md#rotação-de-etiquetas).

## Verificação de fidelidade

| Etapa | O que os testes verificam |
| --- | --- |
| R.3.1 | O Skia e o GDI respeitam a direção de leitura, o alinhamento e o recorte. O texto seguinte volta a usar os eixos da página. |
| R.3.2 | O SVG mantém elementos `text` com a transformação correspondente. No PDF de uma página selecionada do REPDOC, a direção da linha de base de cada caractere corresponde ao ângulo original. |
| R.3.3 | Em bobina de 80 mm, a altura acompanha a tinta visível. Em etiquetas, os 12 registros ocupam três folhas de duas colunas, de cima para baixo. A impressão parcial envia as páginas 2 e 3 de quatro ao Microsoft Print to PDF quando instalado. |
| R.3.4 | O consumidor de Document grava um REPDOC. O Viewer o reabre e o consumidor de Output.Pdf exporta só a segunda página. Cada aplicativo referencia seu pacote diretamente, fora do repositório. |
| R.3.5 | A matriz cruza quatro ângulos com nove alinhamentos. A comparação a 200 dpi admite até cinco pixels de diferença entre os centros da tinta no Skia e no GDI. |

Para reproduzir a matriz no Windows com Arial, execute na raiz do projeto em PowerShell.

```powershell
$env:OMNIREPORT_FIDELITY_DIR = Join-Path $env:TEMP 'OmniReport-Fidelity'
dotnet test tests/Rendering/Reporting.Rendering.Gdi.Tests -c Release --filter FullyQualifiedName~TextRotationMatrixTests
```

Compare `Rotation.skia.png`, `Rotation.gdi.png`, `Rotation.svg` e `Rotation.pdf` na pasta indicada. As colunas representam 0°, 90°, 180° e 270°. Em cada bloco de três linhas, o alinhamento horizontal varia da esquerda à direita. Os blocos usam topo, meio e base. A integração contínua reúne esses arquivos no artefato `rendering-fidelity`.

O PDF gerado pelo exportador mantém texto selecionável nesse cenário. O driver de impressão do Windows pode converter caracteres em contornos. A prova virtual verifica o intervalo e a presença do conteúdo. Para homologar uma impressora física, confira também as margens e o corte no equipamento de destino.

Consulte as [próximas etapas](plano-p33-marca-dagua.md#rotação-de-controles).
