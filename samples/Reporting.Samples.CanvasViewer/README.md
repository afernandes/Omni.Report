# CanvasViewer — reabrir, imprimir e exportar um relatório salvo

O CanvasViewer é uma aplicação Blazor Web App em .NET 10. A tela inicial oferece **Abrir .repdoc** e **Gerar exemplo**. O arquivo contém as páginas físicas gravadas, incluindo textos, posições e operações gráficas. Ele permite reproduzir o documento sem executar a rotina que o criou.

## Executar

Na raiz do repositório, execute o comando abaixo e acesse o endereço exibido no terminal.

```console
dotnet run --project samples/Reporting.Samples.CanvasViewer
```

A interface acompanha a cultura do navegador em inglês e pt-BR. Para usar português explicitamente, acrescente `?culture=pt-BR&ui-culture=pt-BR` ao endereço inicial.

## Testar a reabertura em outro processo

1. Escolha **Gerar exemplo**. O Canvas desenha as notas PS-1042 e PS-1043 em duas páginas A5.
2. Clique em **Salvar .repdoc** e guarde o arquivo `report.repdoc`. Use também **PDF** para obter uma referência.
3. Encerre a aplicação, inicie-a novamente e escolha **Abrir .repdoc**. Selecione o arquivo salvo.
4. Procure `West` pela lupa ou use [Páginas](../../docs/miniaturas-reportviewer.md) para conferir a segunda nota.
5. Clique em **PDF** para baixar as duas páginas. **Imprimir** envia o documento ao fluxo de impressão do navegador. O destino pode ser uma impressora ou a opção de salvar em PDF oferecida pelo sistema.
6. Para testar outro formato de papel, abra o [comprovante de referência da versão 1](../../tests/Fixtures/Document/receipt-v1.repdoc). Ele contém uma operação gráfica em papel contínuo. A altura é calculada a partir do conteúdo.

O atributo `data-generation-count` do elemento `.canvas-host` mostra quantas vezes a fábrica do exemplo foi chamada nessa instância. Na etapa 3 começa em zero e continua assim após abrir, pesquisar, imprimir e exportar.

## Fluxo de dados

- [PackingSlipReport.cs](PackingSlipReport.cs) é chamado exclusivamente pelo botão de geração. Ele usa `DrawPage`, `page.Context` e `ToRenderedReport`.
- [PackingSlipViewer.razor.cs](Components/PackingSlipViewer.razor.cs) recebe o arquivo selecionado via `InputFile` e abre o conteúdo com `RenderedReportFile.Load`. O documento só substitui o anterior depois da validação. A aplicação não grava o arquivo recebido no disco do servidor.
- [PackingSlipViewer.razor](Components/PackingSlipViewer.razor) passa o mesmo `RenderedReport` ao Viewer para visualização, impressão e PDF. A renderização das páginas usa as instruções gravadas. Não exige o código da nota, consultas de dados ou scripts.
- **Salvar .repdoc** serializa o documento atual com `RenderedReportFile.Save`. Para editar o modelo ou consultar dados atualizados é preciso usar a definição original do relatório.

## Tamanho, cancelamento e memória

O limite padrão é de 32 MiB (33.554.432 bytes). Para definir um limite de 8 MiB no host, adicione esta configuração a `appsettings.json` ou use a variável de ambiente `CanvasViewer__MaxBytes`.

```json
{
  "CanvasViewer": {
    "MaxBytes": 8388608
  }
}
```

O formato v1 é carregado integralmente em memória. O limite de bytes restringe o arquivo de entrada. A memória de processamento inclui os buffers, as páginas e os recursos gráficos. A exibição sob demanda não torna a leitura incremental. **Cancelar** interrompe o envio ou descarta o resultado de uma leitura síncrona já iniciada. Arquivos inválidos, vazios, acima do limite ou de versão incompatível mantêm o relatório anterior.

## Dependências e testes

O [projeto](Reporting.Samples.CanvasViewer.csproj) mantém uma única referência direta do OmniReport, `Reporting.Viewer.Blazor`. O Viewer traz o contrato de desenho, o gravador, os renderizadores e o exportador de PDF. [Program.cs](Program.cs) registra os serviços e [App.razor](Components/App.razor) carrega os recursos do Viewer.

Os [testes do CanvasViewer](../../tests/Blazor/Reporting.Viewer.Blazor.Tests/CanvasViewerTests.cs) comparam as instruções gráficas e as dimensões, verificam a exportação com leitura do PDF e capturam o documento enviado a um driver de impressão de teste.

```console
dotnet test tests/Blazor/Reporting.Viewer.Blazor.Tests --filter FullyQualifiedName~CanvasViewerTests
```
