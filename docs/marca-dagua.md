# Marca-d’água por página

Use uma marca-d’água para identificar uma fatura como **RASCUNHO**, aplicar um timbre ou combinar os dois. Sem regras ou marcas nomeadas, cada página física recebe a configuração de `PageSetup.Watermark`, inclusive as continuações de uma matriz alta ou larga. Texto e imagem têm camada e opacidade independentes. Na mesma camada, a imagem é desenhada primeiro.

## No Designer

1. Abra **Configuração de página → Marca-d’água → Aparência → Adicionar marca-d’água**. Em inglês, o caminho é **Page setup → Watermark → Appearance → Add watermark**.
2. Use as guias **Papel** e **Marca-d’água** para alternar entre os ajustes antes de aplicar. Com o foco em uma guia, use as setas para alternar, **Home** para ir à primeira e **End** à última. Em **Texto**, escolha a aparência do aviso. A diagonal acompanha a área disponível em retrato ou paisagem. Para manter a mesma inclinação, escolha **Ângulo personalizado** e digite os graus.
3. Em **Imagem**, selecione um PNG ou JPEG de até 4 MB. Para um logotipo com transparência, use PNG. Escolha a área da folha, o dimensionamento, o alinhamento e a escala. A miniatura exibe a configuração em edição. Para uma bobina, ela usa uma amostra quadrada até que o relatório tenha altura definitiva.
4. Clique em **Aplicar** e abra a prévia do relatório para conferir a sobreposição com os dados. **Cancelar** descarta as alterações do diálogo. Desmarcar **Ativar marca-d’água** conserva a configuração para uso posterior. **Remover marca-d’água** a exclui ao aplicar. Salve em `.omnireport` para editar o mesmo documento depois.

### Configurar uma marca por página

1. Em **Aparência**, clique em **Novo** e informe o nome `Cópia`. Defina o texto, a imagem ou ambos. **Duplicar** cria uma cópia independente. Ao renomear a marca, o Designer atualiza as regras, o padrão e os vínculos de grupo.
2. Desmarque **Usar como padrão** se a marca só deve aparecer nas páginas selecionadas. Verifique também se há uma marca fixa. Ela é usada quando nenhuma regra, grupo ou marca padrão se aplica.
3. Em **Regras**, clique em **Adicionar regra**. Selecione **Intervalo personalizado**, digite `1,3-5` e escolha `Cópia`. Para condicionar a regra, clique em **fx** ao lado de **Condição** e use, por exemplo, `Page.Number > 1`. Nesse caso, a regra será atendida nas páginas 3, 4 e 5.
4. Adicione uma segunda regra com **Última página** e **Ocultar marca-d’água**. Mova-a para cima para que vença na última folha. Os botões aceitam Enter e Espaço. Para remover uma marca referenciada, altere primeiro o padrão e os vínculos de regras e grupos.
5. Em **Prévia**, simule cinco folhas. Escolha a página 3 e depois a 5. A identificação da regra vencedora explica por que a marca aparece na terceira e é suprimida na quinta. O seletor de grupo simula o nível do primeiro detalhe visível. Os parâmetros de teste usam valores literais do relatório ou valores digitados nessa prévia. Confira os valores fornecidos pela aplicação na execução do relatório.
6. Clique em **Aplicar**. O papel e a política de marcas entram juntos no histórico. Use **Ctrl+Z** para desfazer e **Ctrl+Y** para refazer. **Cancelar** descarta a sessão inteira.

### Texto, ativação e imagem por expressão

Na marca nomeada, expanda **Conteúdo dinâmico**. Use **fx** para editar a ativação, o texto e a chave da imagem. Por exemplo, `IIf(Page.Number = 1, 'ORIGINAL', 'COPY')` diferencia a primeira via. Para restaurar o valor fixo, limpe a expressão.

Para alternar logotipos, carregue um PNG ou JPEG na seção de imagem. Em **Conteúdo dinâmico**, dê uma chave à imagem e clique em **Salvar imagem**. Repita para os outros recursos. Use `IIf(Page.Number = 1, 'Main', 'Branch')` após cadastrar as chaves `Main` e `Branch`. A prévia indica erros de resolução e a execução rejeita chaves desconhecidas. Antes de apagar uma imagem incorporada, revise as expressões que podem produzir sua chave.

## No Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Paper;
using Reporting.Styling;

var mark = new PageWatermark
{
    Area = WatermarkArea.Content,
    Image = new WatermarkImage(File.ReadAllBytes("logo.png"))
    {
        Mode = WatermarkImageMode.Center,
        Scale = 1.5,
        Opacity = 0.25
    },
    Text = new WatermarkText("DRAFT")
    {
        Font = new Font("Arial", 48, FontStyle.Bold),
        Rotation = WatermarkRotation.ForwardDiagonal,
        Layer = WatermarkLayer.Foreground,
        Opacity = 0.45
    }
};

var invoice = ReportBuilder.Create("Invoice")
    .Page(page => page.A4().Margins(15).Watermark(mark))
    .Detail(band => band.Height(20).Label("Invoice 1042").At(0, 0).Size(120, 12))
    .Build();
```

| Modo de imagem | Comportamento com escala de 100% |
| --- | --- |
| `Normal` | Tamanho original, no canto superior esquerdo. A referência física é de 96 pixels por polegada. |
| `Center` | Tamanho original, centralizado. |
| `Stretch` | Ocupa toda a área escolhida em ambas as dimensões. |
| `Zoom` | Usa o maior tamanho que cabe na área, preservando a proporção. |
| `Tile` | Repete a imagem nas duas direções e recorta as bordas na área escolhida. |

O alinhamento explícito substitui o posicionamento padrão do modo. A escala é aplicada depois do dimensionamento. Na API, opacidade varia de 0 a 1 e escala 1 equivale a 100%. A opacidade multiplica a transparência já presente na cor ou no PNG. As camadas `Background` e `Foreground` ficam respectivamente atrás e à frente do conteúdo do relatório.

## Regras por página no Code First

Use `Watermarks` para cadastrar as marcas do relatório e escolher uma por folha. No exemplo, a última página fica sem marca. As demais páginas ímpares exibem uma cópia identificada pelo parâmetro quando a condição está ativa. A primeira regra correspondente encerra a escolha, inclusive em um documento de uma única página.

```csharp
using Reporting.CodeFirst;
using Reporting.Paper;

var report = ReportBuilder.Create("Invoices")
    .Parameters(p => p.Add("ShowCopy", defaultValue: true)
        .Add("CopyLabel", defaultValue: "COPY"))
    .Watermarks(marks => marks
        .Add(new NamedWatermark("Copy", new PageWatermark
        {
            Text = new WatermarkText("COPY") { Opacity = 0.25 }
        })
        {
            TextExpression = "Parameters.CopyLabel"
        })
        .Suppress(WatermarkPages.Last)
        .Apply("Copy", WatermarkPages.Odd, "Parameters.ShowCopy"))
    .DataSource("Rows", Enumerable.Range(1, 100).Select(id => new { Id = id }).ToArray())
    .DetailDataSet("Rows")
    .Detail(b => b.Height(12).Label("Invoice").At(0, 0).Size(40, 8))
    .Build();

var document = await report.PaginateAsync();
```

Para intervalos personalizados use `new WatermarkPages("1,3-5,8")`. Os seletores também incluem `All`, `First`, `Last`, `Even` e `Odd`. A numeração começa em 1 no documento original. A seleção da impressão não renumera as páginas. `Last` usa o fechamento da folha e mantém a leitura incremental em relatórios sequenciais.

Sem regra correspondente, vale o grupo configurado mais interno do primeiro detalhe principal visível da folha, registrado com `ForGroup("Store", "Company")`. Em seguida vêm a marca de `Default("Company")` e a marca fixa de `PageSetup.Watermark`. Uma regra de supressão ou uma marca desativada encerra a escolha. Para separar lojas na troca de timbre, configure quebra de página por grupo. A associação é feita pelo nome do nível de agrupamento.

Use `EnabledExpression` para ativação, `TextExpression` para o conteúdo e `ImageKeyExpression` para selecionar uma imagem cadastrada com `Image("Logo", image)`. A chave não abre arquivos nem URLs. A condição precisa retornar um booleano. As expressões aceitam constantes, parâmetros declarados, número e total de páginas e funções como `IIf`, `Concat` e `Upper`. Campos, agregados, variáveis, chamadas de scripts e outros elementos não estão disponíveis.

Omni JSON, Omni Package, REPX e REPJSON preservam as regras. O Designer compartilha as regras e a resolução de expressões com o Code First.

## Total de páginas e memória

Quando o texto da marca usa `Page.Total`, a primeira página só pode ser entregue após o último registro. Por padrão, o motor conta as páginas e usa os registros em memória. Para uma listagem sequencial em que apenas a marca exige o total, o aplicativo pode habilitar páginas temporárias comprimidas com Brotli.

```csharp
var request = new Reporting.Layout.PaginationRequest
{
    Definition = report.Definition,
    DataSources = report.DataSources,
    WatermarkStorage = new Reporting.Layout.PreparedReportOptions
    {
        MaxStorageBytes = 256L * 1024 * 1024
    }
};

await foreach (var page in new Reporting.Layout.ReportPaginator()
    .StreamPagesAsync(request, CancellationToken.None))
{
    Console.WriteLine(page.PageNumber);
}
```

A opção requer um diretório gravável no host. Use `TemporaryDirectory` para escolher o local. O arquivo contém o conteúdo do relatório e o sistema o exclui ao fechar o fluxo. Se o limite for excedido, a operação falha com `PaginationLimitExceededException`. A fonte é lida uma vez. O motor recupera as folhas, aplica a marca definitiva e entrega cada uma ao consumidor. Se outros elementos exigirem o total ou o relatório exigir uma cópia integral dos registros, a estratégia normal permanece. Consulte as [medições](benchmarks.md#marcas-por-página).

## No Canvas Low Level

O seletor também funciona diretamente no Canvas. Use `WatermarkPages.Odd.Matches(pageNumber)` ou `WatermarkPages.Last.Matches(pageNumber, totalPages)` antes de criar a configuração da folha. O segundo caso exige o total definitivo.

Use a mesma variável `mark` com um contexto de gravação, Skia ou GDI. O Canvas direto e o fluente aceitam o mesmo `PageSetup`.

```csharp
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;

var setup = PageSetup.A4Portrait with { Watermark = mark };
var bounds = new Rectangle(20.Mm(), 25.Mm(), 160.Mm(), 12.Mm());
using var canvas = new RecordingRenderingContext(new AverageWidthTextMeasurer());

canvas.BeginPage(setup);
try
{
    canvas.DrawText("Invoice 1042", bounds, TextStyle.Default);
}
finally
{
    canvas.EndPage();
}

canvas.DrawPage(setup, page =>
{
    page.Context.DrawText("Invoice 1043", bounds, TextStyle.Default);
});

var document = canvas.ToRenderedReport("Invoices");
```

Passe `document` ao ReportViewer, à impressão gráfica ou ao exportador PDF. Eles podem reproduzir as páginas várias vezes em memória. Os formatos de definição `.repx` e `.repjson` preservam os bytes originais da imagem e os ajustes editáveis. O [exemplo 26](../samples/Reporting.Samples.CodeFirst/Reports/Sample26_WatermarkedInvoice.cs) mostra a mesma fatura nos três estilos de código.

### Resolver a marca ao encerrar a gravação

Se o número de páginas depender do desenho, conclua a gravação com uma função C# que receba o número físico e o total. O exemplo usa um `RecordingRenderingContext` já desenhado e uma marca `mark` criada anteriormente.

```csharp
var snapshot = canvas.ToRenderedReport("Invoices", (number, count) =>
    WatermarkPages.Last.Matches(number, count) ? mark : null);

RenderedReportFile.Save(snapshot, "invoices.repdoc");
using var package = RenderedReportFile.OpenPackage("invoices.repdoc");
var last = package.GetPage(package.PageCount - 1);
```

Cada chamada de `ToRenderedReport` avalia a função uma vez por folha. O retorno substitui a marca nessa cópia e `null` suprime a decoração. A gravação original continua disponível. O arquivo guarda o resultado. A leitura usa índices a partir de zero e dispensa o código de desenho e a função de seleção.

### Imagens compartilhadas no REPDOC v3

Cada imagem distinta da marca é identificada pelo SHA-256 dos bytes originais. O índice aponta para uma entrada `wm/<hash>` no ZIP. Posição, escala, camada e opacidade continuam locais a cada página. O leitor valida o recurso quando acessa a folha, compartilha os bytes entre páginas em uso e permite sua liberação pelo coletor de lixo. A imagem entra no orçamento de cada folha e apenas uma vez no orçamento de materialização da seleção.

Arquivos v3 anteriores com a imagem na própria página continuam legíveis. Para abrir novos pacotes com recursos compartilhados, atualize o leitor junto com o gravador. Quando o limite de entradas do ZIP clássico impede a inclusão de um recurso novo, o gravador mantém essa imagem na própria página.

## Exemplo 26 em cinco folhas

Abra **26 · Fatura com marca-d’água** no Designer de demonstração. Em **Configuração de página → Marca-d’água → Regras**, confira a ordem das três regras. Em **Prévia**, informe cinco páginas e mude a página de teste. A primeira regra que satisfaz a seleção e a condição vence.

| Folha original | Com `IsDraft = true` | Com `IsDraft = false` |
| --- | --- | --- |
| 1 | Timbre com imagem | Timbre com imagem |
| 2 | Sem marca | Sem marca |
| 3 e 4 | DRAFT | Sem marca |
| 5 | END OF INVOICE | END OF INVOICE |

O intervalo `1,3-5` inclui a primeira e a última folha. As regras de timbre e aviso têm prioridade sobre o rascunho. Para verificar com dados, clique em **Aplicar**, abra a prévia do relatório e altere o parâmetro **IsDraft** antes de executar. Os nomes e os textos das marcas pertencem ao relatório.

Na raiz do repositório, execute o exemplo isoladamente.

```powershell
dotnet run -c Release --project samples/Reporting.Samples.CodeFirst -- --sample 26 out
```

Abra o PDF com sufixo `-2-4.pdf`. A primeira folha do recorte corresponde à folha original 2 e permanece limpa. As duas seguintes mostram **DRAFT**. O arquivo completo, a definição `.omnireport`, os dois documentos preparados, a planilha e o CSV ficam na mesma pasta. A demonstração do Designer reconecta a fonte pública `InvoiceCopies` ao reabrir a definição.

```csharp
var invoice = Sample26_WatermarkedInvoice.BuildCopies(isDraft: true);
var pages = await invoice.PaginateAsync();

using var metrics = new SkiaRenderingContext();
var recorded = Sample26_WatermarkedInvoice.RecordCopies(metrics, isDraft: true);
RenderedReportFile.Save(recorded, "invoice-canvas.repdoc");
```

O Code First avalia `Parameters.IsDraft` durante a paginação. O Canvas recebe o booleano em C# e aplica os seletores ao concluir a gravação. Ambos preservam a aparência resolvida no REPDOC. Para alterar a condição, gere outro documento a partir da definição ou do código. Para estudar uma marca fixa em uma única folha, consulte `Build()`, `Draw()` e `DrawFluent()` no mesmo exemplo.

## Saídas

| Destino | Resultado |
| --- | --- |
| ReportViewer SVG e PNG, SVG, HTML paginado, PDF, PNG/TIFF e impressão gráfica | Texto e imagem são compostos na página. O SVG conserva o texto selecionável. O PDF produzido com Skia conserva o texto vetorial. O driver de impressão pode converter o texto em contornos vetoriais ou rasterizar transparências. |
| CSV, Markdown e XLSX | A decoração fica fora da grade de dados. As células e os totais do relatório permanecem independentes da marca. |
| JSON de layout | A propriedade opcional `watermark` fica na página, separada de `primitives`. A opção `TextsOnly` retorna os textos de conteúdo. |
| RDL | O exportador informa a perda com `RDL_WATERMARK`. O modo estrito interrompe a exportação antes de escrever o arquivo. |
| DOCX, XML de primitivas e impressoras em modo texto | Esses caminhos consomem o conteúdo estruturado. Para distribuir a página com a marca visual, escolha uma saída gráfica. |

Veja o [plano da P3.3](plano-p33-marca-dagua.md) e os [formulários pré-impressos da etapa C](plano-marca-dagua-p5.md).
