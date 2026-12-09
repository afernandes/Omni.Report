# Canvas com Viewer e dependências mínimas

Este exemplo é uma aplicação Blazor Web App em .NET 10. Ela desenha duas notas de expedição no Canvas de baixo nível e abre o relatório na página inicial. No Viewer, avance até a segunda nota, selecione o texto ou use **PDF** para baixar o documento.

## Executar

Na raiz do repositório, execute:

```console
dotnet run --project samples/Reporting.Samples.Minimal
```

Abra no navegador o endereço exibido pelo comando.

## Dependências

O [projeto](Reporting.Samples.Minimal.csproj) tem uma única referência direta do OmniReport, `Reporting.Viewer.Blazor`. O Viewer traz como dependências transitivas o contrato de desenho, o gravador de páginas, os renderizadores e o exportador de PDF. O SDK Web fornece o ASP.NET Core e o Blazor interativo no servidor.

Para conferir a referência de projeto e os pacotes NuGet transitivos, execute na raiz do repositório:

```console
dotnet list samples/Reporting.Samples.Minimal reference
dotnet list samples/Reporting.Samples.Minimal package --include-transitive
```

## Do desenho à página

1. [PackingSlipReport.cs](PackingSlipReport.cs) abre uma página A5 para cada nota com `DrawPage`. O texto usa coordenadas explícitas e a linha divisória é desenhada diretamente em `page.Context`.
2. `RecordingRenderingContext.ToRenderedReport` reúne as páginas na ordem do desenho. Os dados estão no próprio exemplo.
3. [PackingSlipViewer.razor](Components/PackingSlipViewer.razor) entrega o documento ao `ReportViewer`. [Program.cs](Program.cs) registra os serviços, e [App.razor](Components/App.razor) carrega os estilos e os scripts necessários ao Viewer e à exportação pelo navegador.
