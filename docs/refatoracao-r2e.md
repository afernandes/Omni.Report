# R2E — Exportação e impressão no Designer

A [DesignerOutputSession](../src/Blazor/Reporting.Designer.Blazor/Features/Output/DesignerOutputSession.cs) coordena a saída de uma instância do Designer. O [componente](../src/Blazor/Reporting.Designer.Blazor/Features/Output/ReportDesigner.Output.cs) conecta a sessão aos serviços do host, à interface, ao download e à análise de problemas. A [PreviewSession](refatoracao-r2a.md) continua responsável pela preparação e pelo descarte do documento.

## Escolha do documento

| Origem | Comportamento |
|---|---|
| Menu, paleta e Ctrl+P | Preparam a versão atual. Uma falha ou um cancelamento encerra a solicitação sem reutilizar a prévia anterior. |
| Barra da prévia | Usa o documento exibido, sem nova consulta à fonte. |
| Confirmação de impressão | Aceita somente a abertura atual do diálogo e o documento associado. Cancelar e reabrir a mesma prévia também invalida a confirmação antiga. |
| Exportação RDL | Serializa a definição e permanece independente da saída paginada. |

A sessão consulta os descritores de `IExporterRegistry` na inicialização. A lista fica vazia se o host não configurar exportadores. A impressão resolve `IDesignerPrintService` na confirmação e utiliza `BrowserPrintService` quando o host não fornece uma implementação.

## Concorrência, cancelamento e erros

- A sessão reserva a operação antes da preparação. Uma impressão aguardando confirmação também impede uma saída concorrente na mesma instância.
- Mudar de aba invalida o diálogo. Uma exportação que já abriu o leitor de páginas termina com o nome e as páginas originais. Uma falha tardia não é apresentada no novo documento.
- Descartar o Designer solicita o cancelamento ao exportador, ao serviço de impressão e ao download. Serviços externos precisam respeitar o token. O cancelamento não desfaz uma impressão já enviada ao sistema operacional.
- Falhas no download ou no exportador ficam visíveis ao autor. A falha do serviço de impressão mantém o diálogo para uma nova tentativa explícita. Não há reenvio automático.
- O download ainda utiliza um buffer em memória. Esta etapa preserva o contrato JavaScript existente.

## Validação

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [testes da sessão](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Output/DesignerOutputSessionTests.cs) controlam as esperas dos provedores e simulam confirmações antigas, erros, descarte e isolamento. Os [testes de integração](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Output/ExportConsistencyTests.cs) exercitam o registro do host, a preparação pela paleta e a troca de aba.

No Edge com o exemplo 01, use Ctrl+P, confirme os parâmetros e cancele a impressão. Exporte em PDF pela barra da prévia. Reabra a impressão, escolha baixar em PDF e confirme. Compare o tamanho das páginas, o texto extraído e os pixels renderizados. As datas dos arquivos podem variar. Reabra e cancele o diálogo para verificar a liberação da sessão. Esse procedimento não valida uma impressora física.

## Continuação

A [R3A](refatoracao-r3a.md) separou o estado comum e os contratos de edição dos elementos. A [R3B](refatoracao-r3b.md) e a [R3C](refatoracao-r3c.md) separaram as famílias de texto e linha. A [R4A](refatoracao-r4a.md) reuniu os arquivos de saída.
