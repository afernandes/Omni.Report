# Fontes no Designer e na geração do relatório

Na barra de formatação, escolha a família e o tamanho da seleção. Em **Propriedades → Aparência → Fonte**, expanda a linha para editar família, tamanho e estilo separadamente. O botão **fx** mantém a expressão na propriedade correspondente. Ao selecionar vários elementos, confira os valores mistos antes de aplicar uma alteração.

- Abra a lista para ver as fontes recentes, as usadas no relatório e o catálogo completo. A busca inclui trechos do nome. Para indicar uma família externa, digite o nome completo e escolha **Usar fonte**.
- Use as setas para examinar as opções, Enter para aplicar e Esc para cancelar. A amostra é exibida pelo navegador. Na barra e no painel, a seleção também mostra a fonte temporariamente.
- Informe o tamanho em pontos, de 1 a 999, com vírgula ou ponto decimal. Por exemplo, `10,25` e `10.25` representam o mesmo tamanho.
- Negrito, itálico, sublinhado e tachado podem ser combinados. As duas últimas opções são decorações e dispensam arquivos adicionais.
- A marca-d’água de texto compartilha o seletor. As fontes recentes são preferências do espaço de trabalho.

## Configurar a aplicação

Exemplo em `Program.cs` com arquivos confiáveis fornecidos pela aplicação. Publique os arquivos junto com o host. Use o nome interno da família.

```csharp
using Reporting.Designer.Blazor.Features.Formatting;
using Reporting.Hosting;

var directory = Path.Combine(builder.Environment.ContentRootPath, "Fonts");
builder.Services.AddReporting(reporting => reporting.AddFonts(fonts => fonts
    .AddFile(Path.Combine(directory, "Inter-Regular.ttf"), allowWebEmbedding: true)
    .AddFile(Path.Combine(directory, "Inter-Bold.ttf"), allowWebEmbedding: true)
    .AddFile(Path.Combine(directory, "Inter-Italic.ttf"), allowWebEmbedding: true)
    .AddFile(Path.Combine(directory, "Inter-BoldItalic.ttf"), allowWebEmbedding: true)
    .UseFallback("Inter")));

builder.Services.Configure<DesignerFontOptions>(options =>
{
    options.SetDefault("Inter", 10).SetSuggestedSizes(8, 9, 10, 10.5, 12, 14, 18, 24);
    options.Families = ["Inter", "Arial", "Georgia"];
    options.IncludeSystemFonts = false;
    options.RecentLimit = 5;
});
```

O padrão vale para novos elementos com estilo de texto criados pelo Designer. As famílias sugeridas e os nomes de `IReportResourceProvider.Fonts` alimentam a lista. Para disponibilizar os arquivos de fato, registre-os com `AddFonts`. A opção `IncludeSystemFonts` inclui nomes do ambiente que executa o Designer, que pode ser o servidor. A lista é virtualizada. O limite de recentes pode ser zero e são armazenados até 50 nomes.

`AddFonts` configura o padrão do processo. Use uma vez na inicialização. Em aplicações com vários clientes, mantenha arquivos privados fora de um catálogo global compartilhado.

## Code First e Canvas

Sem ASP.NET Core, crie o catálogo explicitamente. Mantenha o escopo durante a medição, paginação, gravação e saída. Ao reabrir um documento em outro processo, configure ali as mesmas famílias e variantes. REPX e REPJSON preservam a referência à fonte.

```csharp
using Reporting.CodeFirst;
using Reporting.Fonts;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Styling;

var catalog = new ReportFontBuilder()
    .AddFile("Fonts/Inter-Regular.ttf")
    .UseStrictMode()
    .Build();

using var scope = ReportFonts.Use(catalog);
var report = ReportBuilder.Create("Sales")
    .Detail(d => d.Height(10).Label("Total").At(1, 1).Size(45, 8).Font("Inter", 12))
    .Build();

using var canvas = new SkiaRenderingContext();
canvas.BeginPage(PageSetup.A4Portrait);
canvas.DrawText("Total",
    new Rectangle(Unit.FromMm(1), Unit.FromMm(1), Unit.FromMm(45), Unit.FromMm(8)),
    new TextStyle(new Font("Inter", 12), Color.Black));
canvas.EndPage();
File.WriteAllBytes("total.png", canvas.GetPagePng(0));
```

`ReportFonts.Use` afeta o fluxo assíncrono atual e restaura o catálogo anterior ao sair do escopo. O mesmo mecanismo atende a `page.Context`. Crie o catálogo uma vez e reutilize-o.

| Origem | Registro |
|---|---|
| Arquivo TTF ou OTF | `AddFile(path)` |
| Fluxo aberto | `AddStream(stream)` lê da posição atual e deixa o fluxo aberto. |
| Recurso incorporado | `AddResource(typeof(Program).Assembly, "MyApp.Fonts.Inter-Regular.ttf")` |
| Provedor da aplicação | `AddProvider(provider)` fecha cada fluxo retornado por `IReportFontProvider.OpenFonts()`. |

Registre uma face por combinação de família, negrito e itálico. Duplicatas são rejeitadas. Uma família privada tem precedência sobre uma instalada com o mesmo nome.

## Diagnóstico e fidelidade

- **FONT001** indica família ausente. Configure uma substituta disponível com `UseFallback` ou instale e registre a família correta.
- **FONT002** indica variante ausente. Registre o arquivo correspondente. Para famílias privadas, a substituição prefere a variante regular e depois a primeira cadastrada.
- **UseStrictMode()** promove esses diagnósticos a erros e bloqueia substituições durante a renderização. O Skia também verifica a cobertura dos caracteres durante o desenho. Valores vindos de expressões podem depender do registro e exigem teste com dados reais.
- O Designer e o SVG só recebem os bytes das faces com `allowWebEmbedding: true`. O Designer pode transmitir todas as faces autorizadas e o SVG inclui as usadas na página. Habilite apenas para arquivos confiáveis cuja licença permita essa distribuição. O PDF segue sua própria política de incorporação. A opção de distribuição web não restringe o PDF.
- Quando os bytes não são enviados, o navegador depende das fontes locais. Confira a prévia e o PDF no ambiente de destino. Skia, navegador e GDI podem rasterizar o mesmo texto de maneiras diferentes. GDI requer Windows e fontes compatíveis com GDI+.

Para validar uma implantação, teste texto acentuado, símbolos monetários, números, variantes e uma linha próxima da quebra de página. Compare as medidas e o número de páginas no ambiente que gera os documentos.
