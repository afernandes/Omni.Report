# Download e impressão no ReportViewer

O Viewer pode abrir um REPDOC e exportar ou imprimir as páginas selecionadas sem executar a definição do relatório. O [CanvasViewer](../samples/Reporting.Samples.CanvasViewer/README.md) demonstra esse fluxo.

## Comportamento padrão

O [PDF incremental](benchmarks.md#pdf-incremental-por-página) faz duas leituras da seleção. O progresso conta as páginas lidas para preparar fontes e destinos e depois para desenhar. O percentual mede trabalho por página, não tempo restante. A barra muda para um indicador indeterminado durante a transferência ou a abertura da prévia. Outros exportadores podem mostrar apenas a etapa atual.

No servidor, o Viewer grava o resultado em um arquivo temporário exclusivo, com nome aleatório e remoção ao fechar. O processo precisa de permissão de escrita e espaço no diretório temporário. Reserve capacidade para exportações simultâneas e aplique as cotas do ambiente. Em execução dentro do navegador, o armazenamento alternativo é um `MemoryStream`. A geração termina antes de começar a transferência. O Viewer envia um `DotNetStreamReference` e o navegador produz um `Blob` para o download ou para o leitor de PDF. Ainda há consumo de memória no cliente.

**Cancelar** interrompe a geração cooperativa entre páginas e sinaliza o cancelamento durante a entrega. Após o navegador iniciar o download ou abrir a impressão, use os controles dele. O Viewer fecha o arquivo após a operação, inclusive em falha ou cancelamento. A URL de download expira em um minuto. A última prévia permanece disponível até a próxima impressão ou por até cinco minutos, pois alguns leitores continuam acessando o PDF após a chamada de impressão.

As cotas do REPDOC continuam valendo. Exportadores e drivers convencionais precisam de uma seleção que caiba no orçamento de materialização. A impressora configurada pelo host mantém precedência sobre `OnPrintRequestedWithoutDriver` e sobre a prévia de impressão do navegador.

## Entrega pelo aplicativo

Para salvar em armazenamento próprio, use `OnExportStream`. O exemplo abaixo grava em um diretório controlado no servidor com nome gerado pela aplicação. O código do componente fica separado do arquivo Razor.

```razor
@using Reporting.Viewer.Blazor

<ReportViewer PreparedReport="Document" OnExportStream="SaveAsync" />
```

```csharp
using Microsoft.AspNetCore.Components;
using Reporting.Layout;
using Reporting.Viewer.Blazor;

public partial class OrderViewer
{
    [Parameter, EditorRequired]
    public IPreparedPageSource Document { get; set; } = default!;

    [Parameter, EditorRequired]
    public string ExportDirectory { get; set; } = default!;

    private async Task SaveAsync(ReportExportStreamEventArgs args)
    {
        Directory.CreateDirectory(ExportDirectory);
        var id = Guid.NewGuid().ToString("N");
        var path = Path.Combine(ExportDirectory, id + "." + args.Extension);
        var temp = path + ".partial";
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                await args.Content.CopyToAsync(file, args.CancellationToken);
            }
            args.CancellationToken.ThrowIfCancellationRequested();
            File.Move(temp, path);
            args.HandledByHost = true;
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
```

O aplicativo define `ExportDirectory` fora da raiz pública e controla acesso e retenção. O fluxo pertence ao Viewer. Consuma-o dentro do callback, sem fechá-lo ou guardar a referência. Só marque `HandledByHost` depois de concluir a entrega. Isso evita o download padrão e a criação do vetor de bytes para `OnExported`.

Se o aplicativo apenas inspecionar o conteúdo, deixe `HandledByHost` falso. O Viewer reposiciona o fluxo, tenta o download e, caso exista um assinante de `OnExported`, fornece o arquivo completo em `Bytes`. Esse contrato exige memória proporcional ao tamanho do arquivo. Use `BrowserDownloadStarted` para detectar uma falha na tentativa e marque `HandledByHost` após concluir uma entrega alternativa. A confirmação do navegador indica o início do download, sem garantir a gravação no dispositivo.

## Validação com 100 mil registros

Windows, Release, Blazor Server, Chrome e Playwright, painel de 390 px. Foi aberto o mesmo [arquivo de 2.273 páginas](benchmarks.md#ensaio-de-100-mil-pedidos) nos dois fluxos. O teste cancelou uma geração no início e repetiu a operação sem recarregar a página.

A versão anterior entregou um `Uint8Array` com 4.216.381 bytes após 26,45 s desde o clique. A versão por fluxo levou 16,35 s até a chamada JavaScript e 147 ms dessa chamada até o `Blob`. Na impressão, foram 15,21 s até o `Blob` e 12 ms até o evento de carga do quadro. O evento indica a abertura do quadro, sem medir a renderização de todas as páginas. Na repetição com marcação separada do início e fim da leitura do fluxo, a duração variou com a carga da máquina. O tempo até o início da transferência inclui geração e agendamento da chamada. As medições não demonstram ganho garantido de velocidade.

| Operação | Clique até início da transferência | Leitura do fluxo no navegador | Blob até carga do quadro |
|---|---:|---:|---:|
| Download | 48,56 s | 348 ms | Não se aplica |
| Impressão | 24,67 s | 118 ms | 26 ms |

| Pico de memória privada amostrado | Servidor | Conjunto de processos do Chrome |
|---|---:|---:|
| Download anterior | 83,9 MiB | 285,9 MiB |
| Download por fluxo | 81,5 MiB | 314,5 MiB |
| Prévia por fluxo | 77,9 MiB | 433,6 MiB |

Picos da primeira rodada, com amostras a cada 100 ms, incluindo o processo inteiro. A medição da prévia inclui instrumentação de captura. O pico do Chrome cresceu no ensaio. A retirada da cópia integral no servidor não limita o uso de memória do leitor de PDF.

Foram comparados texto, valores, dimensões e links em todas as páginas, além dos pixels da primeira, central e última. O download e o documento entregue para impressão preservaram os 100 mil pedidos. O intervalo 1.136–1.138 preservou 132 pedidos. No Chrome sem interface, a chamada nativa de impressão encerrou o renderizador, inclusive para três páginas. Para capturar o arquivo, o ensaio interceptou somente a chamada final a `print()`. Em outra execução com interface gráfica, o Chrome abriu `chrome://print/` para o relatório completo sem interceptação. Nenhuma folha foi enviada à impressora.

Os [testes de entrega](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.BrowserOutput.cs) verificam o fluxo emprestado, o contrato de bytes, o cancelamento e o descarte.
