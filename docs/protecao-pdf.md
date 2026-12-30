# Proteção de PDF por arquivo · P2.3D.5

O projeto opcional `Reporting.Output.Pdf.Protection` é uma prova de integração para servidor .NET 10. Use referência de projeto. A distribuição NuGet ainda não foi aprovada. O projeto comum de PDF, o Canvas, o Designer e o Viewer continuam sem dependência direta do provedor.

## Quando usar

Use esta saída quando o destinatário precisar de uma senha para abrir uma cópia. O servidor também define quais ações o leitor deve permitir. Permissões de impressão, edição e cópia dependem do leitor. Mantenha os controles de acesso da aplicação. A senha de proprietário dá acesso integral e fica sob controle do host.

O provedor produz PDF 2.0, AES-256, revisão 6, com metadados criptografados. Não aceite esta saída como PDF/A. A [PDF Association](https://pdfa.org/pdfa-faq/) proíbe criptografia do arquivo para arquivamento PDF/A. Também não há combinação com assinatura digital nesta etapa. Se necessário, gere vias independentes com autorização própria.

## Configuração do host

Importe `Reporting.Output.Pdf` e `Reporting.Output.Pdf.Protection`. Registre a política da aplicação no servidor. O provedor compartilha um limite de concorrência entre os escopos do mesmo registro. A política e o exportador têm duração de escopo.

```csharp
services.AddPdfProtection<InvoiceProtectionPolicy>(new PdfProtectionOptions
{
    Defaults = new PdfPermissions
    {
        Printing = PdfPrintingPermission.HighQuality,
        AllowModify = false
    },
    MaxDocumentBytes = 32 * 1024 * 1024,
    MaxConcurrentJobs = 2
});
```

Implemente `IPdfProtectionPolicy.AuthorizeAsync` no host. O exemplo recebe uma autorização já resolvida para o documento corrente via escopo. Em uma aplicação multiusuário, valide o acesso e busque os segredos no servidor para cada operação. Não use nome, título ou nome de download como identificador de autorização. Para Blazor Server, considere que um circuito pode abrir vários relatórios ao longo da sessão.

```csharp
public sealed class InvoiceProtectionPolicy(
    Func<PdfProtectionRequest, CancellationToken, ValueTask<PdfProtectionDecision?>> resolve)
    : IPdfProtectionPolicy
{
    public ValueTask<PdfProtectionDecision?> AuthorizeAsync(
        PdfProtectionRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Purpose == PdfPurpose.Print || request.IsSigned)
            return ValueTask.FromResult<PdfProtectionDecision?>(null);

        return resolve(request, cancellationToken);
    }
}
```

Neste exemplo, registre também o delegado `resolve` no escopo da aplicação. Ele recebe as permissões efetivas, finalidade, identificador da operação, documento, quantidade original de páginas, seleção, perfil e indicação de assinatura. No Canvas direto, a contagem é desconhecida antes do desenho. Confira as restrições obrigatórias mesmo quando o pedido não tiver ajustes explícitos.

| Retorno da política | Efeito |
|---|---|
| `null` ou falha | Recusa a operação. |
| `PdfProtectionDecision.Disabled()` | Permite via comum e recusa proteção explícita. |
| `PdfProtectionDecision.Optional()` | Permite via comum sem carregar senhas. Uma solicitação protegida sem credenciais falha. |
| `PdfProtectionDecision.Protect(userPassword, ownerPassword, PdfProtectionMode.Optional)` | Protege se houver solicitação explícita. |
| `PdfProtectionDecision.Protect(userPassword, ownerPassword)` | Exige proteção, inclusive no download comum da interface. Recusa PDF/A, assinatura e impressão automática. |

As senhas devem ser distintas, não vazias, normalizadas em NFKC e ter até 127 bytes UTF-8 cada. Caracteres de controle e formatos invisíveis são recusados. Use segredos fortes e independentes e entregue a senha de abertura por canal apropriado. Nunca inclua senhas no relatório, REPDOC, URL, logs, argumentos de processo ou eventos do navegador. Não há garantia de remoção imediata de cópias de strings na memória gerenciada.

## Code First e REPDOC

Resolva `ProtectedPdfExporter` no escopo da aplicação. Essa API sempre solicita uma via protegida, inclusive quando o parâmetro de configuração é omitido.

```csharp
static void Configure(PdfOperationBuilder pdf) => pdf
    .Title("Invoice 1024")
    .Protection(p => p
        .Printing(PdfPrintingPermission.HighQuality)
        .AllowModify(true)
        .AllowCopy(false)
        .AllowAnnotations(false)
        .AllowFormFilling(false)
        .AllowAssembly(false));

await exporter.ExportAsync(report, reviewStream, Configure, cancellationToken);
await exporter.ExportAsync(report, originalStream, cancellationToken: cancellationToken);

using var package = RenderedReportFile.OpenPackage(input);
await exporter.ExportAsync(package, selectedStream, Configure, cancellationToken,
    selection: new PageRange(1, 1));
```

O ajuste `AllowModify(true)` é um pedido para a primeira via. A política pode recusá-lo. A segunda via usa o padrão. Os níveis de impressão são `None`, `LowResolution` e `HighQuality`. Sem configuração, todas as permissões reguláveis ficam desativadas. A leitura assistiva permanece habilitada.

## Integração operacional · D.3

No servidor com DI, encadeie os serviços. O registro normal de PDF continua disponível. A proteção utiliza o renderizador registrado pelo host, ou cria um a partir das opções cadastradas. A aplicação define a política e as credenciais do escopo. Use um escopo por trabalho de fila e compartilhe o provedor para respeitar o limite global daquele registro.

```csharp
services.AddReporting(reporting => reporting.UsePdfOutput(pdf => pdf.Author("Operations")))
    .AddPdfProtection<InvoiceProtectionPolicy>(
        new PdfProtectionOptions { MaxConcurrentJobs = 2 }
            .WithDefaults(p => p.Printing(PdfPrintingPermission.LowResolution).AllowCopy(false)));
```

Para a integração acima, importe também `Reporting.Hosting` e use uma implementação de `IPdfProtectionPolicy` registrada com as dependências do host. Em uma aplicação sem injeção de dependência, mantenha o provedor vivo até o encerramento de todos os trabalhos. O método `WithProtection` mantém as opções do exportador de origem.

```csharp
using var provider = new PdfProtectionProvider();
var renderer = new SkiaPdfExporter(new PdfExportOptions { Author = "Operations" });
var protectedOutput = renderer.WithProtection(provider, policy);
var progress = new Progress<PdfProtectionStage>(stage => Console.WriteLine(stage));

await protectedOutput.ExportAsync(report, output,
    pdf => pdf.Title("Selected pages")
        .Protection(p => p.AllowCopy(false))
        .ProtectionProgress(progress),
    cancellationToken, selection: new PageRange(2, 3));
```

O mesmo parâmetro `selection` aceita um intervalo contíguo inclusivo, a partir de 1, em `RenderedReport` e `IPreparedPageSource`. Passe a fonte original. A política recebe o total original e a seleção. Cada página é conferida pelo número físico durante a leitura. Uma troca de intervalo com igual quantidade de páginas é recusada. Esse controle não autentica o conteúdo do documento. Vincule autorização, cliente e origem confiável no host.

No Designer e Viewer, use `args.Options.ProtectionProgress(progress)` no evento `OnPdfExporting`. A prévia continua independente do download. Acompanhe a conclusão aguardando a tarefa de exportação. Os avisos de progresso são por operação e não carregam credenciais. `Progress<T>` pode despachar notificações de forma assíncrona.

| Etapa | Operação |
|---|---|
| Authorizing | Consulta à política do host. |
| Waiting | Espera pela vaga compartilhada. |
| Rendering | Desenho ou leitura das páginas autorizadas. |
| Protecting | Geração do arquivo protegido. |
| Verifying | Reabertura e validação. |
| Delivering | Cópia verificada para o destino. |

Em caso de falha ou cancelamento durante a cópia, o exportador tenta restaurar um destino vazio que aceite reposicionamento e truncamento. Não é possível recolher bytes já enviados pela rede. Publique arquivos de fila por renomeação de um temporário no mesmo volume, após concluir a tarefa. Descarte a saída de uma transferência interrompida.

### Prova de consumidor independente

Com o ambiente Python de fidelidade, execute na raiz em PowerShell. O diretório deve ser exclusivo para os dados sintéticos.

```powershell
$env:OMNI_PROTECTION_CORPUS = Join-Path $env:TEMP ([guid]::NewGuid().ToString("N"))
dotnet test tests/Output/Reporting.Output.Pdf.Protection.Tests -c Release
python -B tools/quality/pdf_protection.py $env:OMNI_PROTECTION_CORPUS
python -B tools/quality/check_protection_worker.py $env:OMNI_PROTECTION_CORPUS
```

O verificador cria um projeto temporário fora do repositório, referencia apenas o projeto de proteção do Omni.Report, confere o grafo e processa três REPDOCs em uma fila limitada. Compara as páginas finais com o PDF original e verifica a leitura do PDF417. No Windows, a segunda execução usa `ServiceBase` e chama `OnStart` e `OnStop` no processo de teste. Os pacotes MIT ServiceController e EventLog ficam restritos a essa prova. O teste não instala um serviço nem utiliza credenciais reais. A validação de inicialização pelo SCM, conta de serviço, fontes, pasta temporária e permissões de rede exige um ambiente de homologação. O exemplo é uma prova em memória, sem persistência de fila ou recuperação após interrupção do processo.

## Canvas Low Level

Use `DrawAsync` para autorizar antes do desenho. O exemplo reproduz uma página. Também é possível desenhar diretamente com os métodos do contexto entre `BeginPage` e `EndPage`.

```csharp
await exporter.DrawAsync("Receipt", output,
    canvas => RenderedReportPlayer.PlayPage(report.Pages[0], canvas),
    pdf => pdf.Title("Receipt 1024").Protection(p => p.AllowCopy(false)),
    cancellationToken);
```

## Designer, ReportViewer e CanvasViewer

Com o registro no servidor, o download PDF consulta a política mesmo sem evento. Para pedir proteção opcional, associe `OnPdfExporting` ao Designer ou Viewer, inclusive ao Viewer que abre REPDOC. O callback de entrega recebe o conteúdo já protegido.

```csharp
private static void BeforePdf(PdfExportingEventArgs args)
{
    args.FileName = "invoice-1024.pdf";
    args.Options.Title("Invoice 1024")
        .Protection(p => p.AllowModify(false).AllowCopy(false));
}
```

O caminho de impressão pelo navegador também consulta a política. No Designer, salvar em PDF pela janela de impressão conta como download. Com política ativa, seleções descontínuas nessa janela são recusadas porque a autorização representa um intervalo contíguo. A exportação comum permanece disponível para aplicações sem o módulo. Um pedido explícito de proteção sem suporte falha.

O registro não intercepta saídas implementadas pelo próprio host, chamadas diretas a `new SkiaPdfExporter()`, impressão nativa, prévias ou outros formatos. Proteja esses caminhos separadamente. O servidor mantém as senhas. O diálogo permite solicitar permissões e nunca coleta credenciais.

### Habilitar o diálogo

Implemente a propriedade abaixo na classe que implementa `IPdfProtectionPolicy`. O mesmo registro atende ao Designer, ReportViewer e CanvasViewer no servidor.

```csharp
public PdfProtectionPrompt? Prompt => new(Required: false, AllowPermissionChanges: true);
```

| Configuração de `Prompt` | Resultado |
|---|---|
| Omitida ou `null` | Mantém a exportação automática. A decisão do servidor pode exigir proteção mesmo sem diálogo. |
| `new(false)` | Acrescenta **PDF protegido** ao menu do Designer e ao seletor de perfis do Viewer. |
| `new(true)` | A ação principal exige proteção e deixa de oferecer as alternativas de PDF comum, PDF/A e assinatura. |
| `new(true, false)` | Mostra as permissões para consulta. O provedor recusa qualquer diferença em relação a `Defaults`, inclusive no Code First e no Canvas. |

Na opção facultativa, retorne `PdfProtectionDecision.Optional()` para um pedido comum autorizado e `PdfProtectionDecision.Protect(reader, owner)` para um pedido protegido autorizado. Retorne `null` para negar. Um pedido explícito nunca deve receber um PDF sem proteção. Para obrigatoriedade, exija a proteção também em `AuthorizeAsync`. A interface não substitui a autorização.

No Designer, abra a prévia e use a seta ao lado de **PDF**. No Viewer, escolha o perfil e acione o botão de exportação. Confira a impressão e as permissões de cópia, edição, anotações, formulários e reorganização. Pressione **Esc** para cancelar ou confirme com **Enter** no botão de exportação. O diálogo mostra o andamento até a entrega. A confirmação vale para aquele arquivo. O callback `OnPdfExporting` fornece valores iniciais. Valide as permissões finais em `AuthorizeAsync`.

A proteção requer PDF comum sem assinatura. Um perfil de arquivamento fixo impede a seleção. Code First e Canvas usam os mesmos contratos e continuam sem depender de interface gráfica.

Para testar nos exemplos compilados com `EnableProtectionTestHost=true`, defina `OMNI_TEST_PDF_PROMPT` como `optional`, `required` ou `locked` no processo de teste. Sem essa variável, o exemplo de teste protege automaticamente. As credenciais sintéticas não devem ser usadas fora dos testes.

## Operação e validação

Consulte o [aceite de 100 mil registros](aceite-protecao-pdf.md) para os tempos por etapa, limites de memória observados, prova de concorrência, leitores e instruções de reprodução.

A geração e a proteção usam dois arquivos temporários exclusivos, com exclusão ao fechar. Reserve um diretório temporário privado para a conta do serviço. O limite é por arquivo. O PDFsharp regrava o documento e usa memória adicional. A concorrência limita trabalhos simultâneos por provedor, sem garantir memória constante. O cancelamento é observado entre etapas. Uma gravação síncrona do PDFsharp já iniciada termina antes do descarte. A entrega só começa após reabertura e conferência do perfil e permissões. Se a entrega for interrompida, descarte qualquer destino parcial.

A versão exata [PDFsharp 6.2.4](https://www.nuget.org/packages/PDFsharp/6.2.4) é MIT. O projeto fixa a versão e a CI verifica dependências adicionais, versão e auditoria NuGet. Consulte a [documentação de criptografia do provedor](https://docs.pdfsharp.net/PDFsharp/Topics/PDF-Features/Encryption.html). Ferramentas de conferência independentes ficam fora dos pacotes do produto.

Para repetir a prova, execute os testes com `OMNI_PROTECTION_CORPUS` apontando para uma pasta de testes e passe a pasta para `python -B tools/quality/pdf_protection.py` com o ambiente de validação visual. As senhas da massa sintética são públicas. A propriedade MSBuild `EnableProtectionTestHost=true` habilita essa política exclusivamente para testes nos exemplos BlazorServer e CanvasViewer. Nunca a utilize em produção.
