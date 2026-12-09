# Canvas mínimo com impressão e PDF

O console desenha uma nota de expedição A4. [DispatchNote.cs](DispatchNote.cs) recebe um `IRenderingContext` e contém todo o desenho. Para exportar, o programa passa um `SkiaPdfRenderingContext` ligado a um arquivo. Para imprimir no Windows, passa um `GdiRenderingContext` ligado à superfície fornecida pela impressora.

## Gerar o PDF

Na raiz do repositório, com o SDK .NET 10 instalado, execute:

```console
dotnet run --project samples/Reporting.Samples.Minimal -- pdf dispatch-note.pdf
```

A execução sem argumentos gera `dispatch-note.pdf` no diretório atual. O arquivo contém texto selecionável e pode ser aberto ou impresso depois por um leitor de PDF.

O `ReportViewer` do Omni.Report recebe páginas do motor (`RenderedReport` ou `PreparedReport`). Para apresentar o mesmo desenho nele durante a execução, use um `RecordingRenderingContext`, como no [exemplo com Viewer](../Reporting.Samples.CanvasViewer/PackingSlipReport.cs). Hoje o motor oferece armazenamento temporário para páginas preparadas. Uma API pública para salvar essas páginas em arquivo e reabri-las em outra execução ainda está pendente.

## Imprimir pelo Windows

Liste as filas instaladas e passe o nome da impressora desejada. Para testar com uma impressora virtual, informe também o nome do arquivo que o driver deve gravar.

```console
dotnet run --project samples/Reporting.Samples.Minimal -- printers
dotnet run --project samples/Reporting.Samples.Minimal -- print "Microsoft Print to PDF" printed-note.pdf
```

Para uma impressora física, use `print "Nome da impressora"`. A área do relatório é A4.

## Dependências

| Operação | Referência direta | Destino |
|---|---|---|
| Exportação de PDF | `Reporting.Rendering.Skia` | Arquivo PDF vetorial |
| Impressão nativa | `Reporting.Rendering.Gdi`, incluído no build para Windows | Fila do Windows por meio de `PrintDocument` |

O [projeto](Reporting.Samples.Minimal.csproj) usa o SDK de console. Os dois renderizadores trazem `Reporting.Rendering` e `Reporting.Core` transitivamente. Em outros sistemas, o projeto oferece a exportação de PDF com a referência de Skia. Para exibir o relatório dentro da aplicação, consulte o [exemplo CanvasViewer](../Reporting.Samples.CanvasViewer/README.md).
