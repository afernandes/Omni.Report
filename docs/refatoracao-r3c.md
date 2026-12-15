# R3C · Linhas no Designer

## Geometria

A posição e o tamanho pertencem a `Bounds`. A orientação pertence a `Direction`. O [cálculo dos pontos](../src/Reporting.Core/Elements/Shapes/LineGeometry.cs) usa os limites disponíveis no momento do desenho. O paginador fornece os limites avaliados após as expressões. O Designer usa porcentagens para acompanhar o redimensionamento.

| Orientação | Início | Fim |
|---|---|---|
| Horizontal | Centro da esquerda | Centro da direita |
| Vertical | Centro do topo | Centro da base |
| TopLeftToBottomRight | Superior esquerdo | Inferior direito |
| BottomLeftToTopRight | Inferior esquerdo | Superior direito |

Para inverter a inclinação, altere a orientação mantendo o mesmo retângulo. Os pontos são derivados e dispensam quatro propriedades adicionais de posição. Em Code First, `From` e `To` definem o retângulo. Selecione a orientação explicitamente para as diagonais. A R3C mantém o comportamento de dimensões negativas e não acrescenta alças independentes para as extremidades.

## Traçado

O [estado de linha](../src/Blazor/Reporting.Designer.Blazor/Features/Elements/Lines) reúne orientação e traçado. A conversão entre o Designer e o modelo agora preserva `Pen` também na clonagem. Antes o Designer reconstruía a linha com a caneta padrão. O painel permite expandir **Linha → Traço** e editar estilo, espessura e cor. Cada campo usa o editor de propriedade e o botão de expressão existentes.

O exemplo abaixo cria uma diagonal ascendente com largura em milímetros definida por expressão.

```csharp
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Styling;

var line = new LineElement
{
    Bounds = new(2.Mm(), 3.Mm(), 30.Mm(), 10.Mm()),
    Direction = LineDirection.BottomLeftToTopRight,
    Pen = new BorderSide(BorderLineStyle.Dashed, 1.Mm(), Color.FromHex("#2674AD"))
};

var report = ReportBuilder.Create("Stroke")
    .Detail(b => b.Height(25).Element(line).Bind("Bounds.Width", "42"))
    .Build();
```

O desenho em SVG usa os valores de autoria. A prévia paginada aplica as expressões. O SVG mantém uma área visível para linhas com largura ou altura zero sem alterar as dimensões gravadas. O estilo `Double` usa um traço contínuo no desenho, sem simulação de duas linhas paralelas.

## Verificação

Os [testes de linha](../tests/Blazor/Reporting.Designer.Blazor.Tests/ElementLineTests.cs) verificam os pontos nas quatro direções, movimento, tamanho, desfazer e refazer, eixos colapsados, edição de traço, clonagem e reabertura em REPX e REPJSON. O teste de saída verifica a geometria e a caneta na primitiva paginada e reabre o PDF para conferir a quantidade de páginas. Não há comparação visual pixel a pixel do PDF.

No Edge, abra o exemplo 01, selecione uma linha horizontal de altura zero e confirme que o traço está visível. Altere a altura para 10 mm, escolha a diagonal ascendente, aplique o estilo tracejado e use Ctrl+Z. A linha deve voltar ao estilo contínuo mantendo a diagonal.
