# Exibição de páginas em SVG no ReportViewer

O Viewer usa o exportador de SVG para exibir a página atual com texto selecionável. O aplicativo também pode escolher PNG. O paginador continua definindo os tamanhos de papel, as quebras e as coordenadas. A impressão e os exportadores recebem o documento preparado.

```mermaid
flowchart LR
    A[Relatório paginado ou preparado] --> B[Página solicitada]
    B --> C{Formato do Viewer}
    C -->|SVG padrão| D[SVG com texto no DOM]
    C -->|PNG| E[Imagem rasterizada]
    D --> F[Zoom e navegação]
    E --> F
    A --> G[Impressão e exportação]
```

## Configuração

O registro habitual com `AddOmniReportViewer()` habilita o SVG. Para escolher PNG em uma instância:

```razor
<ReportViewer Report="@report"
              Options="@(new ReportViewerOptions { PageFormat = ReportViewerPageFormat.Png })" />
```

Para definir o padrão da aplicação, associe a seção de configuração às opções no registro dos serviços:

```csharp
builder.Services.Configure<ReportViewerOptions>(builder.Configuration.GetSection("ReportViewer"));
builder.Services.AddOmniReportViewer();
```

```json
{ "ReportViewer": { "PageFormat": "Png" } }
```

## Leitura e navegação

No modo SVG, arrastar sobre o texto permite selecioná-lo e copiá-lo. Nas células com detalhe, um clique abre o relatório vinculado. Pelo teclado, use Tab para focar a célula e Enter ou Espaço para abrir. O navegador pode localizar o texto da página exibida. O Viewer carrega uma página por vez e retém até três páginas para navegação de retorno.

O ajuste à largura e à página usa a área de leitura disponível. O zoom manual amplia o SVG sobre as mesmas coordenadas. No modo PNG, a densidade acompanha o zoom manual até o limite de pixels. Fontes instaladas no navegador influenciam a aparência do texto SVG.

## Critérios de validação

- Conferir a seleção, a cópia e a abertura de detalhes com mouse e teclado no mesmo valor de uma matriz.
- Alternar zoom manual, ajuste à página e ajuste à largura em um painel de 390 px e após redimensionar.
- Comparar a primeira página e a troca de página em SVG e PNG com a mesma carga de texto e gráficos.
- Conferir a navegação em documentos preparados, os recortes, o texto multilinha e os destinos de seção em páginas de tamanhos diferentes.

## Resultados no aplicativo de exemplo

No relatório `/report/interactive-sales?preset=store`, Chromium, Firefox e WebKit permitiram selecionar o valor `802.23` por arraste e abrir o detalhe de Manaus, produto P01, período M01, com clique, Enter e Espaço. No Chromium também foi conferido o conteúdo da área de transferência depois de Ctrl+C. Em um painel de 390 px, a página ocupou os 372 px úteis no ajuste à largura. Ao aumentar o painel para 690 px, a folha passou a ocupar 660,5 px. O ajuste à página respeitou a altura disponível, e o zoom manual de 200% reutilizou o SVG.

Em um documento de teste com texto multilinha em Georgia e texto recortado em Consolas, o Chromium manteve as duas linhas separadas e respeitou a área de recorte em 100% e 175%.

A tabela apresenta a mediana de cinco execuções locais no Chromium com Blazor Server em Release. Os formatos foram alternados depois de uma execução de aquecimento de cada um. O relatório `/report/matriz` contém 50 clientes e quatro produtos. A abertura inclui a navegação até a primeira página visível. A troca mede do clique em **Next page** até a apresentação da segunda página.

| Operação | SVG | PNG |
|---|---:|---:|
| Abrir a matriz | 159 ms | 180 ms |
| Exibir a segunda página | 22 ms | 78 ms |

Esses tempos dependem do relatório, do navegador e da conexão com o servidor.
