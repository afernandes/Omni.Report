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
6. Para testar outro formato de papel, abra o [comprovante de referência da versão 4](../../tests/Fixtures/Document/receipt-v4.repdoc). Ele contém uma operação gráfica em papel contínuo. A altura é calculada a partir do conteúdo.

O atributo `data-generation-count` do elemento `.canvas-host` mostra quantas vezes a fábrica do exemplo foi chamada nessa instância. Na etapa 3 começa em zero e continua assim após abrir, pesquisar, imprimir e exportar.

## Fluxo de dados

- [PackingSlipReport.cs](PackingSlipReport.cs) é chamado exclusivamente pelo botão de geração. Ele usa `DrawPage`, `page.Context` e `ToRenderedReport`.
- [PackingSlipViewer.razor.cs](Components/PackingSlipViewer.razor.cs) recebe o arquivo via `InputFile` e chama `RenderedReportFile.OpenUploadAsync`. O upload é integral e vai para um arquivo temporário privado no servidor. O pacote só substitui o anterior depois da validação dos metadados e da primeira página.
- [PackingSlipViewer.razor](Components/PackingSlipViewer.razor) passa o pacote em `PreparedReport` ao Viewer. Para um desenho novo, usa `Report`. A geração do exemplo, a troca de documento e o descarte do componente liberam o pacote anterior. Leitores já abertos mantêm o arquivo até terminarem.
- **Salvar .repdoc** grava todas as páginas em sequência, inclusive quando a seleção de saída é menor. O servidor usa um arquivo temporário exclusivo e entrega o resultado com `DotNetStreamReference`. Ao terminar ou cancelar, o servidor descarta o fluxo temporário. O navegador ainda precisa receber o arquivo completo. O documento aberto permanece disponível após o cancelamento. Para editar bandas ou obter dados atuais, use a definição original.

## Conferir etiquetas agrupadas no REPDOC v4

Gere o arquivo `labels-1000.repdoc` com o [exemplo 36D](../../docs/rotacao-de-conteineres.md#desempenho-do-exemplo-36d) e abra-o nesta página.

1. Confira que o seletor inicia em **Página atual** quando o documento ultrapassa o orçamento de materialização. Vá até a última página e escolha outra pelas miniaturas. O painel carrega as miniaturas próximas da região visível.
2. Busque `Shelf-2` e avance para a próxima ocorrência. A carga de referência contém o mesmo conjunto de quatro etiquetas nas mil páginas.
3. Escolha **Intervalo de páginas**. O intervalo `999-1001` é inválido. Use `999-1000` e exporte para PDF. O arquivo deve ter duas páginas com quatro Code 128 e quatro QR Codes em cada uma.
4. Clique em **Salvar .repdoc** e cancele durante a preparação. Salve de novo e reabra o documento. Verifique que ainda há mil páginas e que o contador de geração permanece em zero quando o exemplo local não foi gerado.

## Testar 100 mil registros

Execute na raiz do repositório com um nome de destino disponível. O medidor mantém o arquivo quando recebe o último argumento. Para evitar sobrescrita, ele recusa nomes existentes.

```console
dotnet run -c Release --project benchmarks/Reporting.Benchmarks -- --repdoc rich 100000 orders.repdoc
```

1. Abra `orders.repdoc`. No ensaio local, o arquivo tinha 2.273 páginas. A primeira começou no pedido 1, a página 1.137 no pedido 49.985 e a última no pedido 99.969.
2. Confira as miniaturas. Pesquise `Order 100000` para ir à última página. Uma consulta global pode ler todas as páginas em lotes.
3. Selecione **Intervalo de páginas**, digite `2272-2273` e exporte o PDF. Confira as duas páginas na prévia de impressão. O intervalo é inclusivo e começa em 1. Também é possível informar apenas uma página.
4. Para testar o mapa de seções, abra o [contrato do exemplo 33](../../docs/exemplos-texto-formatado.md), vá à segunda página e selecione `parties` no mapa para retornar à primeira. O relatório gerado pelo medidor não possui seções.

## Tamanho, cancelamento e memória

O limite padrão é de 32 MiB (33.554.432 bytes). Para definir um limite de 8 MiB no host, adicione esta configuração a `appsettings.json` ou use a variável de ambiente `CanvasViewer__MaxBytes`.

```json
{
  "CanvasViewer": {
    "MaxBytes": 8388608
  }
}
```

O limite de entrada considera o pacote compactado. O [leitor indexado](../../docs/plano-documento-canvas.md#leitura-por-página) confere cada página quando acessada. Uma página danificada pode ser detectada somente durante a navegação. **Cancelar** interrompe a transferência. O documento anterior permanece disponível se a abertura falhar.

O seletor começa em **Página atual** quando o JSON das páginas ultrapassa o orçamento de materialização de 32 MiB. O [exportador PDF incremental](../../docs/benchmarks.md#pdf-incremental-por-página) aceita **Todas as páginas** e intervalos maiores sem carregar toda a seleção de uma vez. Drivers e exportadores convencionais continuam sujeitos ao orçamento. No servidor, o [Viewer transfere o PDF por fluxo](../../docs/saida-reportviewer.md) a partir de um arquivo temporário. O navegador monta um `Blob` para baixar ou imprimir. O tamanho do JSON não limita a memória das imagens decodificadas ou do arquivo final.

## Dependências e testes

O [projeto](Reporting.Samples.CanvasViewer.csproj) mantém uma única referência direta do OmniReport, `Reporting.Viewer.Blazor`. O Viewer traz o contrato de desenho, o gravador, os renderizadores e o exportador de PDF. [Program.cs](Program.cs) registra os serviços e [App.razor](Components/App.razor) carrega os recursos do Viewer.

Os [testes do CanvasViewer](../../tests/Blazor/Reporting.Viewer.Blazor.Tests/CanvasViewerTests.cs) comparam as instruções gráficas e as dimensões, verificam a exportação com leitura do PDF e capturam o documento enviado a um driver de impressão de teste.

```console
dotnet test tests/Blazor/Reporting.Viewer.Blazor.Tests --filter FullyQualifiedName~CanvasViewerTests
```
