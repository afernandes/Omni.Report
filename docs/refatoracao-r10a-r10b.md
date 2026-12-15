# R10A e R10B · Canvas independente do motor de bandas

[Roadmap](../ROADMAP.md) · [Canvas direto e fluente](low-level-canvas.md) · [Exemplo Minimal](../samples/Reporting.Samples.Minimal/README.md)

## Escolha do pacote

A partir desta revisão, o desenho do documento pode ser implementado em uma biblioteca portátil compartilhada pelo PDV e por outros aplicativos. Instale os pacotes da mesma versão. Para testar antes da publicação, use os pacotes locais produzidos por `dotnet pack OmniReport.slnx -c Release -o artifacts/packages` e aponte o consumidor para essa pasta como fonte adicional.

| Necessidade | Pacote a referenciar | O que ele traz do Omni.Report |
|---|---|---|
| Calcular medidas, escolher cores, fontes e papel | `AndersonN.Omni.Report.Drawing` | Nenhum outro pacote |
| Definir rotinas que recebem `IRenderingContext` | `AndersonN.Omni.Report.Canvas` | Drawing |
| Gerar PDF direto ou rasterizar | `AndersonN.Omni.Report.Rendering.Skia` | Canvas e Drawing |
| Usar uma superfície GDI no Windows | `AndersonN.Omni.Report.Rendering.Gdi` | Canvas e Drawing |
| Definir relatórios com bandas | `AndersonN.Omni.Report.Core` | Drawing |

Em um console Windows que cria o PDF e imprime com `PrintDocument`, bastam referências diretas aos dois renderizadores. Para gerar somente PDF, basta Skia. O processo continua dependendo dos binários nativos próprios do renderizador escolhido.

Ao testar compilações locais com a mesma versão, use uma pasta de pacotes vazia com `dotnet restore --packages` e configure `packageSourceMapping` no `NuGet.Config` para resolver `AndersonN.Omni.Report.*` exclusivamente na fonte da nova compilação. Na validação, misturar renderizadores antigos e novos trouxe `Reporting.Rendering` e `Reporting.Canvas` ao mesmo tempo, causando o erro CS0433 em `IRenderingContext`. Para distribuição, atribua uma versão distinta ao conjunto de pacotes.

## Exemplo de PDF sem bandas

Use `net10.0` com o pacote Skia. O contexto termina o PDF ao ser descartado. A página é encerrada por `DrawPage` e o acesso a `page.Context` vale durante o callback.

```csharp
using System.IO;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Rendering;
using Reporting.Rendering.Fluent;
using Reporting.Rendering.Skia;

using var stream = File.Create("stock-count.pdf");
using var context = new SkiaPdfRenderingContext(stream);
DrawStockCount(context);

static void DrawStockCount(IRenderingContext context)
{
    context.DrawPage(PhysicalPageSetup.A4Portrait, page =>
    {
        var title = new Rectangle(20.Mm(), 20.Mm(), 160.Mm(), 10.Mm());
        page.Context.DrawText("Stock count", title, TextStyle.Default);
    });
}
```

Para impressão nativa, passe a mesma rotina a um `GdiRenderingContext` criado para o `Graphics` recebido no evento `PrintPage`. O [exemplo Windows](../samples/Reporting.Samples.Minimal/WindowsPrinter.cs) seleciona uma impressora instalada, verifica o A4 e compensa as margens físicas. Ele imprime uma folha por chamada. Ao desenhar duas vezes, forneça os mesmos valores, a mesma cultura e os mesmos recursos para que a segunda saída use os mesmos dados.

## Migração

1. Substitua a referência direta ao pacote `AndersonN.Omni.Report.Rendering` por `AndersonN.Omni.Report.Canvas`. Os namespaces `Reporting.Rendering` e `Reporting.Rendering.Fluent` continuam iguais. Recompile a aplicação e as bibliotecas de integração juntas.
2. No Canvas independente, troque `PageSetup.A4Portrait` por `PhysicalPageSetup.A4Portrait`. Para bobina, use `new PhysicalPageSetup(PaperSize.Thermal80)`. Para marca-d’água, use a propriedade `Watermark`. A unidade continua sendo o milésimo de polegada, com conversões explícitas como `20.Mm()`.
3. Nos relatórios com fluxo, continue usando `PageSetup`. Ele herda de `PhysicalPageSetup` e acrescenta `Columns`, `ColumnSpacing`, `Labels` e `GetColumnWidth()`. É aceito diretamente pelos renderizadores. O gravador mantém os dados de fluxo quando os recebe e cria uma configuração de coluna única quando recebe apenas a página física.
4. Em contextos próprios implemente `void BeginPage(PhysicalPageSetup pageSetup)`. O parâmetro de `DrawPage`, `CanvasPage.Setup` e a propriedade `RenderedSurface.PageSetup` agora usam o tipo físico. A desestruturação de `RenderedSurface` também retorna o tipo físico. Código que usa esses valores para obter colunas deve consultar a definição de fluxo original.
5. Geometria, tipografia, paletas, bordas, posicionamento de imagens e marcas-d’água mantêm os namespaces anteriores. O Core encaminha 36 tipos para Drawing. Se uma extensão enumera apenas os tipos definidos na DLL do Core, inclua também o assembly de `Unit`. Para descobrir propriedades compostas use `ReportCompoundAttribute.For(type)`. O Core fornece os metadados dos tipos gráficos e o Designer associa os campos da fonte ao editor.

### Compatibilidade

A troca do assembly de Canvas e das assinaturas de página requer recompilação. O [registro histórico](evidencias/r10-rendering-0.1.1.xml) preserva as exceções da biblioteca Rendering anterior. O comparador de pacotes registrou sete diferenças específicas frente à versão 0.1.1 nas bibliotecas Skia, GDI e Layout. As verificações de compatibilidade continuam habilitadas. Drawing e Canvas são novos identificadores sem versão anterior de referência.

## Verificação

O [verificador arquitetural](../tools/quality/architecture.py) restringe as referências transitivas dos projetos de desenho, do Core e do Minimal. Os [testes de página física](../tests/Rendering/Reporting.Rendering.Tests/PhysicalPageSetupTests.cs) cobrem orientação, margens, marca-d’água, preservação do fluxo e equivalência do desenho padrão.

```powershell
python -B -m unittest discover -s tools/quality
python -B tools/quality/architecture.py --packages artifacts/packages
dotnet publish samples/Reporting.Samples.Minimal -c Release -r win-x64 --self-contained false -o artifacts/minimal
Get-ChildItem artifacts/minimal/Reporting*.dll
dotnet artifacts/minimal/Reporting.Samples.Minimal.dll pdf artifacts/dispatch.pdf
dotnet artifacts/minimal/Reporting.Samples.Minimal.dll direct pdf artifacts/stock.pdf
```

Na publicação Windows x64 de referência, as bibliotecas do Omni.Report, excluindo o executável do exemplo e dependências de terceiros, passaram de 364,5 KiB para 197,5 KiB. A seleção passou de Core e Rendering para Drawing e Canvas, mantendo Skia e GDI. Um consumidor independente, com os dois renderizadores via NuGet local, produziu a mesma seleção de bibliotecas.

Nos dois relatórios do Minimal com Skia e com GDI em Microsoft Print to PDF, as palavras e posições e a rasterização a 144 DPI coincidiram com as referências anteriores. No exemplo 05 o certificado e a fatura preservaram as duas páginas do PDF, as imagens PNG, SVG, JSON, HTML, CSV, Markdown e os arquivos internos de planilha em `xl/` do XLSX. A comparação foi feita entre as versões de cada destino no mesmo computador.

## Limites desta entrega

`RecordingRenderingContext`, `RenderedReport`, `.repdoc` e o Viewer continuam no fluxo de documentos preparados. O uso de `SkiaPdfExporter` ou `WindowsSpoolerPrinter` ainda instala Layout e Core. A R10C trata da representação de documento e a R10D trata dos adaptadores oficiais. Não misture esses pacotes ao consumidor mínimo se o objetivo for excluir o motor de bandas.
