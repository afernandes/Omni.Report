# R7 · Fronteiras do motor e extensões do host

[Roadmap](../ROADMAP.md) · [Inventário da R7](inventario-arquitetural-r7.md) · [Auditoria original](auditoria-arquitetural-r0.md)

## R7A e R7B · Onde implementar uma mudança

- A posição, o tamanho, a visibilidade, as expressões, as ações e o estilo continuam em [ReportElement](../src/Reporting.Core/Elements/ReportElement.cs). Uma linha usa as extremidades calculadas por `LineGeometry` a partir de `Bounds` e da direção. A geometria tem uma única representação persistida.
- [IElementContainer](../src/Reporting.Core/Elements/IElementContainer.cs) expõe filhos na ordem de desenho. A análise de limites e a procura de matrizes mestre/detalhe usam essa capacidade. O desenho do retângulo continua responsável pelo recorte e pelas coordenadas relativas. A interface sozinha não registra um componente externo.
- [TablixElement.IsMatrix()](../src/Reporting.Core/Elements/Tablix/TablixElement.cs) exige ao menos um agrupamento dinâmico em cada eixo. A decisão de dividir a matriz entre páginas permanece no Layout. O método não cria uma propriedade serializável ou editável.
- [BandRenderer](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs) coordena a ordem, o crescimento da banda e a projeção de componentes. O [renderizador de texto](../src/Reporting.Layout/Internal/Text/TextElementRenderer.cs) usa a mesma regra de altura para medir e emitir texto com `CanGrow` e `CanShrink`. [Formas e bordas](../src/Reporting.Layout/Internal/Shapes/ShapeRenderer.cs), [imagens](../src/Reporting.Layout/Internal/Images/ImageDataResolver.cs) e [navegação](../src/Reporting.Layout/Internal/Actions/ElementNavigation.cs) têm responsabilidades próprias. Os links do contêiner só atingem as primitivas dele.
- Os arquivos foram organizados fisicamente por família. Os namespaces continuam `Reporting.Elements` e `Reporting.Layout.Internal`. A extensão pública por componente continua usando `ReportComponentElement.CreateVisual`. Não há mudança de formato de arquivo.

## R7C · Mapas isolados

O [catálogo](../src/Reporting.Core/Maps/MapShapeCatalog.cs) é imutável. Cada chamada a `With` devolve outro catálogo. Os nomes ignoram diferenças entre maiúsculas e minúsculas.

```csharp
using Reporting.Hosting;
using Reporting.Maps;

var catalog = MapShapeCatalog.Empty.With("regions", File.ReadAllText("regions.geojson"));
services.AddReporting(builder => builder.UseMapShapes(catalog));
```

Para incluir os mapas do pacote opcional `Reporting.Maps`, parta de `MapShapes.BuiltIns` no lugar de `MapShapeCatalog.Empty`. O Code First aceita o mesmo objeto.

```csharp
var report = ReportBuilder.Create("Delivery")
    .UseMapShapes(catalog)
    .DataSource("Stores", stores)
    .ReportHeader(header => header.Height(80)
        .Map("Fields.Lat", "Fields.Lon").ShapeSet("regions").At(0, 0).Size(120, 70))
    .Build();

var pages = await report.PaginateAsync();
```

Uma definição com GeoJSON embutido usa esse conteúdo primeiro. Para mapas por nome, o paginador usa o primeiro catálogo disponível em `PaginationRequest.MapShapes`, `ReportPaginator.MapShapes` ou na captura de `MapShapeRegistry` feita no início da sessão. Um nome ausente em um catálogo explícito não consulta o global. Use `MapShapeCatalog.Empty` para impedir o acesso ao registro global. Em aplicações com vários clientes, escolha o catálogo autorizado ao construir a solicitação no servidor. Não grave mapas privados no registro global.

A contagem, a passagem final, os sub-relatórios e a simulação de grupos usam a mesma captura. A resolução de imagens de mosaico continua independente em `MapTileResolver`. Um host que monta a prévia manualmente deve usar o paginador da aplicação ou preencher o catálogo na solicitação.

## R7D · Registrar um provedor no Designer

O pacote opcional `Reporting.Designer.Blazor.DataConnect` concentra os drivers. O Designer base consome apenas o contrato de serviço e a lista de descritores. O diálogo e a barra de estado consultam a mesma lista.

1. Implemente [DesignerDatabaseProvider](../src/Blazor/Reporting.Designer.Blazor.DataConnect/Providers/DesignerDatabaseProvider.cs). Escolha um identificador inteiro estável a partir de 1.000 com `DesignerProviderInfo.External`. Ele identifica o provedor ao reabrir a fonte. IDs duplicados são rejeitados.
2. Em `CreateConnection`, devolva uma conexão fechada. Implemente `ReadSchemaAsync` sobre a conexão já aberta. Para procedimentos, habilite `SupportsProcedures` e implemente `DeriveParameters` ou substitua o método assíncrono de descoberta.
3. Registre a implementação no servidor. O exemplo abaixo usa o nome da classe do [teste completo com SQLite](../tests/Blazor/Reporting.Designer.Blazor.DataConnect.Tests/ExternalDatabaseProvider.cs).

```csharp
using Reporting.Designer.Blazor.DataConnect;

services.AddScoped<DesignerDatabaseProvider, ExternalDatabaseProvider>();
services.AddOmniReportDesignerDataConnect();
```

O [serviço](../src/Blazor/Reporting.Designer.Blazor.DataConnect/DesignerDataConnect.cs) expande segredos autorizados, abre a conexão, vincula parâmetros, limita a prévia e descarta os recursos mesmo em caso de falha ou cancelamento. Os erros de banco são apresentados sem a consulta ou detalhes internos. A descoberta de procedimentos dos drivers integrados usa APIs síncronas e verifica o cancelamento antes e depois da chamada. O cancelamento não interrompe uma chamada síncrona em curso.

Mantenha credenciais e autorização no servidor. Use uma conta de leitura com acesso restrito. O descritor contém dicas públicas, nunca segredos. O registro no Designer atende à autoria. A execução do relatório continua recebendo as fontes de dados do host.

## R7E · Prévia, impressão e Canvas

O [adaptador padrão](../src/Blazor/Reporting.Viewer.Blazor/Output/BrowserReportOutput.cs) mantém SVG selecionável, PNG via Skia e PDF para download e impressão. Para substituir apenas uma capacidade, registre o respectivo serviço no host Blazor.

```csharp
services.AddScoped<IPagePreviewRenderer, ApplicationPreviewRenderer>();
services.AddScoped<IPdfExporterFactory, ApplicationPdfFactory>();
```

As classes do exemplo representam implementações do host. [IPagePreviewRenderer](../src/Blazor/Reporting.Viewer.Blazor/Output/IPagePreviewRenderer.cs) recebe a página pronta e devolve conteúdo e proporção largura/altura. O SVG é inserido no documento e precisa ser confiável. A marca-d’água usa o mesmo renderizador. [IPdfExporterFactory](../src/Blazor/Reporting.Viewer.Blazor/Output/IPdfExporterFactory.cs) cria um exportador por operação. A impressão no navegador usa a fábrica quando não houver serviço de impressão próprio. Os demais formatos continuam registrados separadamente.

Em um contexto de Canvas externo, implemente [IClippingRenderingContext](../src/Rendering/Reporting.Rendering/IClippingRenderingContext.cs) para declarar suporte a recortes aninhados. Cada abertura intersecta a região atual e o fechamento restaura a anterior. `CanvasPage.Clip` restaura o estado mesmo quando a função lança uma exceção. O acesso direto por `page.Context` permanece disponível. Contextos antigos que sobrescrevem os métodos continuam recebendo as chamadas. Quem usa as implementações vazias de `IRenderingContext` desenha sem recorte. Quando o recorte for obrigatório, verifique a capacidade antes de desenhar.

A exportação incremental continua condicionada a `IPageReportExporter`. O caminho geral de documentos preparados materializa a seleção. A R7 não muda os limites de memória desse caminho nem transforma PDF, XLSX ou DOCX em exportadores incrementais.
