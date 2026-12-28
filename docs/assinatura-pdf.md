# Assinatura de PDF · prova técnica C.1 a C.5

Base da prova na [opção B](plano-p2-3c-assinatura-pdf.md). O projeto opcional [Reporting.Output.Pdf.Signing](../src/Output/Reporting.Output.Pdf.Signing/) usa uma assinatura CMS destacada invisível, no formato `adbe.pkcs7.detached`. Está marcado como não empacotável. Não há declaração de conformidade PAdES, ICP-Brasil ou validade jurídica. A prova não usa credencial real.

## Quando assinar

A aplicação chama o serviço explicitamente para um download ou trabalho autorizado. A prévia, a impressão e o exportador comum não chamam o assinador. As opções de autorização não são gravadas no modelo nem no REPDOC. O host pode habilitar as [ações de download assinado](#downloads-assinados--c4) no servidor.

- O host do Designer pode passar o `PreparedReport` da prévia enquanto ele estiver aberto.
- Code First e Canvas gravado podem fornecer um `RenderedReport`.
- O REPDOC implementa `IPreparedPageSource`. A seleção opcional é informada antes da leitura das páginas.
- Em Canvas direto, `DrawAsync` abre e encerra o contexto Skia em um temporário privado. O chamador fornece a ação de desenho, sem acesso ao arquivo em construção.

Em um host .NET 10, referencie o projeto de assinatura e importe `Reporting.Output.Pdf` e `Reporting.Output.Pdf.Signing`. Para PDF/A-2b é obrigatório fornecer um `IPdfArchiveValidator` confiável. A implementação no [projeto de testes](../tests/Output/Reporting.Output.Pdf.Signing.Tests/VeraPdfValidator.cs) serve apenas para homologação local com o CLI.

```csharp
var options = new PdfSigningOptions
{
    Pdf = new PdfOptionsBuilder()
        .Profile(PdfProfile.PdfA2b)
        .VerifyArchives(validator)
        .Build(),
    MaxDocumentBytes = 32 * 1024 * 1024,
    SignatureCapacity = 16 * 1024
};

var exporter = options.WithDigitalSignature(authorizer);
await exporter.ExportAsync(report, destination, cancellationToken);
```

Para um documento preparado, use uma saída vazia por operação. A seleção parcial exige autorização explícita para o intervalo solicitado.

```csharp
using var package = RenderedReportFile.OpenPackage(path);
await exporter.ExportAsync(package, destination, new PageRange(2, 3), cancellationToken);
```

Em Canvas direto, o exemplo abaixo reproduz uma página gravada. A ação também pode executar o desenho diretamente com a API de Canvas.

```csharp
await exporter.DrawAsync("Shipping", destination, context =>
{
    RenderedReportPlayer.PlayPage(page, context);
}, cancellationToken);
```

O registro por escopo no servidor usa o tipo de autorizador fornecido pela aplicação. O exemplo usa o perfil comum. O serviço é resolvido como `SignedPdfExporter`, sem substituir o exportador registrado como `IReportExporter`.

```csharp
services.AddPdfSigning<CompanySigningAuthorizer>(_ => new PdfSigningOptions());
```

## Responsabilidades do host

1. Implementar `IPdfSigningAuthorizer` no servidor. Vincular o escopo autenticado à empresa, usuário, documento e finalidade autorizados. O nome do relatório é informativo. Não use o nome como prova de identidade. Um documento já filtrado pelo host é uma nova entrada. O serviço não tem como descobrir páginas removidas anteriormente.
2. Retornar `null` para negar. Em caso de aprovação, fornecer em `PdfSigningGrant` a identidade esperada e o `IPdfCmsSigner`. Exemplo local com credencial gerenciada pelo host: `new PdfSigningGrant(certificate, new LocalPdfCmsSigner(certificate))`. Manter o certificado disponível até o término da operação e descartá-lo no escopo adequado. O assinador local requer a chave privada. Para uma integração externa, o contrato devolve o CMS sem expor a chave ao motor.
3. Usar a política de cadeia do ambiente. Os testes geram uma identidade efêmera e confiam nela apenas em uma cadeia de testes isolada. Não copiar a configuração de revogação dos testes para produção. A verificação de assinatura e a verificação de confiança são distintas.
4. Não disponibilizar o método como endpoint de assinatura de conteúdo livre. Não registrar chave, PIN, senha, documento ou dados de certificado em logs. Não colocar credenciais no Designer ou no navegador. Usar o identificador de operação para correlação. Não repetir uma chamada externa com resultado incerto.
5. O provedor recebe os intervalos completos do documento em memória. Não autorize transmissão a serviços externos sem política de dados adequada. A simulação remota e o experimento de carimbo do tempo estão em C.3. A homologação de dispositivos físicos continua pendente.

## Garantias e limites

O motor admite apenas saída Skia gerada durante a chamada. Reconhece a tabela clássica de referências e o catálogo esperado. Estruturas inesperadas e revisões anteriores são recusadas. O original permanece intacto. A revisão anexa o campo invisível, o dicionário da assinatura e uma nova seção de referências. O motor confere os intervalos assinados, a identidade esperada e a cadeia. O verificador de PDF/A recebe os bytes já assinados e somente para leitura.

O tamanho máximo padrão é de 32 MiB por documento, incluindo a revisão e a reserva de 16 KiB para o CMS. Vale o menor limite entre a assinatura e o validador. A paginação pode permanecer incremental, mas a finalização com SignedCms faz cópias do conteúdo em memória. O limite do arquivo não é um teto de RAM. Dimensione a concorrência por processo e mantenha quotas de disco. A assinatura local síncrona é cancelável entre etapas. Um cancelamento não desfaz uma operação já realizada pelo certificado.

Recusa, assinatura inválida, excesso de tamanho ou falha de conformidade não entregam bytes. Uma interrupção de transporte após a liberação pode deixar uma cópia parcial. Para publicação atômica, escreva em arquivo privado no mesmo volume e promova-o somente no sucesso. O fluxo do chamador permanece aberto.

## Reprodução

Com .NET 10, Java e Python, a partir da raiz do projeto:

```sh
dotnet build OmniReport.slnx -c Release
python tools/quality/pdf_signing_licenses.py
dotnet test tests/Output/Reporting.Output.Pdf.Signing.Tests -c Release --no-build
python tools/quality/pdf_archive.py --signed
```

O último comando utiliza o [veraPDF](https://docs.verapdf.org/validation/) como ferramenta externa. Para usar o CLI local, inclua `--jar caminho/verify.jar`. Para testar também o documento de 100 mil registros, configure `OMNI_LARGE_DOCUMENT` com o caminho absoluto do arquivo gerado conforme o [benchmark](pdf-corporativo.md). Para manter as saídas de teste, defina `OMNI_SIGNED_CORPUS` e `OMNI_SIGNING_JAR` com caminhos absolutos para um diretório exclusivo e o CLI e execute diretamente a suíte .NET.

O verificador de licença compara os grafos restaurados do módulo e do exportador comum. Na prova, os únicos novos pacotes foram `System.Security.Cryptography.Pkcs` 10.0.15 e `Microsoft.Extensions.DependencyInjection.Abstractions` 11.0.0. Ambos declaram MIT. Licença ausente ou diferente e novos componentes nativos bloqueiam a verificação. Não há redistribuição de ferramentas externas de validação.

## Resultado da prova local de C.1 e C.2

| Verificação | Resultado |
|---|---|
| veraPDF 1.30.4, perfil 2b, após assinatura | 11 de 11 aprovados, incluindo o documento de 2.273 páginas |
| Poppler pdfsig no Ubuntu via WSL | Assinatura válida e cobertura integral nos 11 arquivos de arquivamento e no PDF comum |
| PDFium, comparação de texto e pixels com a revisão original | 29 páginas coincidentes em escala 2, incluindo primeira, central e última do documento grande |
| PDF417 nas etiquetas do exemplo 40 | Leitura por ZXing nas páginas do Designer, Code First, Canvas gravado, direto e seleção |
| Testes do módulo | 11 aprovados no Windows e repetidos no Ubuntu via WSL |

A validação externa usou arquivos gerados no Windows com identidade sintética. O pdfsig verificou a assinatura sem homologar a cadeia de confiança. Ao consultar a cadeia padrão, o emissor de teste é desconhecido. As ferramentas externas foram executadas separadamente do produto. A prova original de C.1 e C.2 não envolveu carimbo do tempo. Veja os ensaios de C.3 abaixo.

O conjunto usa os exemplos 01, 26, 32, 33, 34 e 40, a definição do exemplo 40 reaberta em .omnireport, duas saídas de Canvas, o intervalo de páginas 2–3 do REPDOC e o benchmark de 100 mil registros. O PDF/A grande assinado tem 4.254.586 bytes. A revisão adicionou 33.668 bytes ao PDF de referência. Nenhum temporário do exportador permaneceu após o teste.

## Provedores e confiança · C.3

As novas APIs pertencem a `Reporting.Output.Pdf.Signing`. A aplicação autentica e autoriza o pedido original com `IPdfSigningAuthorizer`. Ela mantém as credenciais vivas até o fim da operação, por exemplo, com um serviço descartável por escopo. Evite descartar a credencial dentro de `AuthorizeAsync` antes de o exportador usá-la. Não escolha a identidade com base no nome ou nos dados do relatório.

### PFX e repositório pessoal

A biblioteca abre o PKCS#12 com chave efêmera e exige uma única identidade com chave privada. O host deve receber os bytes e a senha de uma fonte de segredos. Exemplo de trecho síncrono na construção do serviço de credenciais do host, com campos `_credential` e `_policy` mantidos no escopo:

```csharp
_credential = PdfSigningCredential.FromPfx(pfxBytes, password);
```

Uma alternativa é usar o repositório pessoal da conta do serviço. Forneça o SHA-256 do certificado em hexadecimal, com 64 caracteres. Não use o nome comum ou a impressão SHA-1 exibida por algumas ferramentas.

```csharp
_credential = PdfSigningCredential.FromStore(
    StoreLocation.CurrentUser, expectedSha256);
```

Após autorizar o usuário e o documento, a aplicação pode devolver `_credential.CreateGrant(_policy)`. Descarte a credencial no encerramento do escopo. Os intermediários do PFX são acrescentados ao repositório auxiliar da cadeia. A confiança nas raízes continua sob controle da aplicação e do sistema. A validade da assinatura e a confiança na identidade são verificações independentes.

O assinador local usa `SignedCms` com SHA-256 e solicita operação silenciosa. O provedor de chave da plataforma precisa suportar essa modalidade. Não dependa de PIN interativo em um Windows Service. O serviço pode usar `StoreLocation.LocalMachine` no Windows quando autorizado a acessar a chave. Nenhum teste desta entrega usou chave de produção, cartão, token ou HSM.

### Serviço remoto, A3 e HSM

Um adaptador que implementa `IRemoteCmsService` recebe os intervalos a assinar e retorna o CMS destacado. A chave privada pode ficar inteiramente no provedor. O certificado público esperado deve ser resolvido por canal confiável pelo host. O exemplo pressupõe que o host já autorizou o pedido e que `service` aceita somente o escopo e a conta autorizados.

```csharp
var grant = new PdfSigningGrant(
    publicCertificate,
    new RemotePdfCmsSigner(service, TimeSpan.FromSeconds(30)))
{
    ChainPolicy = chainPolicy,
    StatusProvider = certificateStatus
};
```

- `SubmitAsync` recebe o identificador da operação e os bytes. Cabe ao transporte registrar a associação com a empresa e o conteúdo antes do envio e garantir idempotência inclusive sob concorrência.
- Em falha ambígua, como timeout, o adaptador consulta `FindAsync` uma única vez. Cada chamada tem seu próprio limite. Não há reenvio automático. Negação de acesso e cancelamento do cliente encerram a operação.
- Se o resultado continuar incerto, `PdfSigningOutcomeUnknownException.OperationId` permite a conciliação. Uma nova chamada de exportação cria outro identificador. Não inicie outra exportação para repetir uma assinatura ainda indeterminada. O cancelamento local não garante cancelamento no servidor.
- O contrato atual transmite o conteúdo completo dos intervalos. A aplicação precisa autorizar essa transmissão e proteger o transporte. Um dispositivo que só assina um resumo requer um adaptador CMS próprio. O projeto não inclui SDK de fabricante.

### Cadeia e revogação

O exportador verifica a identidade antes da preparação e novamente antes da entrega, com horário UTC da operação, uso de chave e política de cadeia sem ignorar erros. O provedor de estado é uma checagem adicional. Quando configurado, exige `Good` nas duas consultas. `Unknown`, `Revoked` e erros impedem a entrega. A política de revogação da cadeia continua aplicável. Certificados de teste usam raiz sintética isolada e revogação de teste simulada. Não se aferiu a disponibilidade de OCSP ou LCR de uma autoridade real.

### Experimento de carimbo do tempo

O transporte do host implementa `IPdfTimestampAuthority` e recebe uma solicitação binária RFC 3161. A política é opcional. Ao configurá-la, qualquer falha impede a entrega, sem retorno automático a um PDF apenas assinado.

```csharp
grant = grant with
{
    Timestamp = new PdfTimestampPolicy(authority, tsaCertificate)
    {
        ChainPolicy = tsaChainPolicy,
        Timeout = TimeSpan.FromSeconds(30)
    }
};
```

A requisição usa a assinatura CMS, SHA-256 e um valor aleatório por pedido. A resposta deve corresponder ao pedido e à assinatura. O motor verifica a identidade esperada da autoridade, a cadeia, o uso exclusivo de carimbo de tempo e o instante dentro da validade do certificado, com tolerância de cinco minutos em relação ao relógio do serviço. O token é anexado como atributo não assinado da assinatura CMS. O motor reverifica o CMS e o PDF/A final. A reserva de espaço deve comportar também o carimbo.

O resultado continua classificado como CMS destacado com carimbo experimental. O subfiltro atual é `adbe.pkcs7.detached`. Não declarar PAdES-B-B, PAdES-B-T ou ICP-Brasil. A próxima avaliação exige o perfil aplicável da [ETSI EN 319 142-1](https://www.etsi.org/deliver/etsi_en/319100_319199/31914201/01.03.01_60/en_31914201v010301p.pdf), atributos obrigatórios e verificação por ferramenta independente especializada.

### Evidência local e custo de memória

O caminho local reaproveita o vetor dos intervalos ao criar e conferir o CMS. O adaptador externo recebe uma cópia separada para não alterar o conteúdo de referência. O limite continua necessário, pois o documento, a revisão e o CMS podem coexistir em memória. Ainda não há garantia de memória constante ou benchmark de concorrência.

- O conjunto configurado por `OMNI_SIGNED_CORPUS` usa uma autoridade RFC 3161 sintética e simula perda da resposta remota com recuperação pela consulta de estado. Cada exportação realiza uma única assinatura.
- O veraPDF aprovou os 11 PDFs/A-2b após assinatura e carimbo, incluindo 2.273 páginas. O pdfsig confirmou assinatura válida e cobertura integral nesses arquivos e no controle PDF comum. O controle comum usa a assinatura local, sem carimbo. A autoridade do laboratório não é uma fonte pública de tempo confiável.
- Texto e pixels coincidiram em 29 páginas examinadas, incluindo três amostras do documento grande. Os códigos PDF417 foram lidos em todas as etiquetas comparadas.
- A seleção por SHA-256 funcionou com uma identidade sintética em repositório pessoal isolado no Ubuntu. O teste de PFX usa chave efêmera e senha gerada na execução.
- A entrega não introduziu pacotes. A rotina de auditoria continua exigindo MIT para novas dependências diretas e transitivas.

Referências técnicas: [RFC 3161](https://www.rfc-editor.org/rfc/rfc3161), [ProcessResponse](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.pkcs.rfc3161timestamprequest.processresponse), [VerifySignatureForSignerInfo](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.pkcs.rfc3161timestamptoken.verifysignatureforsignerinfo) e [X509CertificateLoader](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.x509certificates.x509certificateloader).

## Downloads assinados · C.4

### Habilitar no servidor

`AddPdfSigning` registra a operação de assinatura. Para oferecer a opção na interface, registre também `AddSignedPdfDownloads`. O exemplo pressupõe um autorizador da aplicação que implementa `IPdfSigningAuthorizer` e um validador de arquivo registrado pelo host.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Reporting.Output.Pdf;
using Reporting.Output.Pdf.Signing;

services.AddPdfSigning<InvoiceSigningAuthorizer>(provider => new PdfSigningOptions
{
    Pdf = new PdfOptionsBuilder()
        .Profile(PdfProfile.Standard, allowSelection: true)
        .VerifyArchives(provider.GetRequiredService<IPdfArchiveValidator>())
        .Build()
}).AddSignedPdfDownloads();
```

O registro disponibiliza a ação. O autorizador ainda precisa conferir usuário, organização, documento, perfil e intervalo a cada pedido. O nome que veio do relatório não comprova identidade nem permissão. Registre o `OperationId` no servidor para conciliar respostas remotas incertas. Nunca inclua a chave ou a senha nos parâmetros do relatório.

- **Designer** — na prévia, abra a seta do botão PDF e escolha **PDF assinado** ou **PDF/A-2b assinado**. O botão principal continua exportando sem assinatura.
- **ReportViewer e CanvasViewer** — selecione o perfil assinado na seta e acione o botão que mostra o perfil. A escolha de assinatura vale para uma operação. Ao trocar de documento ou solicitar a assinatura, o Viewer restaura o perfil normal do host.
- **Seleção** — o pedido preserva o total original e o intervalo base 1. Por padrão, a concessão não permite assinar parte do relatório. Use `AllowPartialDocument` somente depois de conferir o intervalo. O Designer envia o documento completo.
- **Cancelamento** — interrompe o processamento local e evita a entrega quando solicitado antes do envio. Uma assinatura remota já submetida pode ter sido realizada. Confira o pedido original antes de solicitar outra.
- **Perfis** — omita `VerifyArchives` para disponibilizar somente PDF comum assinado. Para permitir apenas o arquivo assinado, use `.Profile(PdfProfile.PdfA2b)` e mantenha o validador. Essas opções regem as ações assinadas. Configure a saída comum separadamente.

O decorador `ISignedPdfExporter` implementa `IProfiledPdfExporter` e `IPageReportExporter`. Use apenas a via assíncrona. O Viewer mantém o leitor do REPDOC aberto, acompanha a geração por página e entrega o resultado verificado pelo fluxo de download existente. A assinatura continua limitada pelo tamanho do PDF em memória. O progresso de páginas não mede a resposta do provedor nem a validação final.

### Code First e Canvas Low Level

O mesmo exportador aceita um relatório paginado, um Canvas gravado e o pacote reaberto. Use um destino vazio distinto em cada chamada. O exemplo usa o perfil comum e um autorizador fornecido pela aplicação.

```csharp
using Reporting.Layout;
using Reporting.Output.Pdf;
using Reporting.Output.Pdf.Signing;

var signed = new PdfOptionsBuilder()
    .Profile(PdfProfile.Standard)
    .WithDigitalSignature(authorizer);

var report = await model.PaginateAsync();
await signed.ExportAsync(report, reportOutput, cancellationToken);
await signed.ExportAsync(recordedCanvas, canvasOutput, cancellationToken);

using var package = RenderedReportFile.OpenPackage(path);
await signed.ExportAsync(package, packageOutput, cancellationToken: cancellationToken);

await signed.DrawAsync("Shipping", directOutput, context =>
{
    foreach (var page in recordedCanvas.Pages)
        RenderedReportPlayer.PlayPage(page, context);
}, cancellationToken);
```

O último trecho exemplifica a reprodução no contexto direto. Também é possível fornecer a rotina de desenho do próprio aplicativo. A abertura do REPDOC dispensa essa rotina. O exemplo Minimal continua sem dependência do módulo de assinatura.

### Reproduzir no navegador

Use apenas em laboratório local. A compilação de teste inclui uma identidade autoassinada temporária. As compilações normais não incluem essa identidade nem referenciam o módulo nos dois exemplos. Execute cada host em um terminal e configure o caminho absoluto do CLI do veraPDF quando quiser validar arquivos de arquivamento.

```powershell
$env:OMNI_TEST_VERAPDF = "C:\tools\veraPDF\verify.jar"
dotnet run --project samples/Reporting.Samples.BlazorServer -p:EnableSigningTestHost=true --no-launch-profile --urls http://127.0.0.1:5101
dotnet run --project samples/Reporting.Samples.CanvasViewer -p:EnableSigningTestHost=true --no-launch-profile --urls http://127.0.0.1:5102
```

No primeiro host, abra o exemplo 40 em `/designer` ou `/report/pdf417-shipping`. No segundo, abra `shipping.repdoc` gerado pelo teste de arquivo e peça as páginas 2 a 3. O autorizador de teste deve recusar o intervalo. Volte para todas as páginas para baixar o arquivo assinado. Recompile sem a propriedade de teste antes de voltar ao uso normal.

### Evidências locais

- Edge com largura de 390 px, teclado, português e inglês, temas claro e escuro. Foram exercitados os três pontos de download, o cancelamento no Viewer e a recusa de intervalo no CanvasViewer. O contador de desenhos permaneceu em zero ao reabrir o REPDOC.
- O pdfsig com `-nocert` confirmou integridade e cobertura integral em seis downloads assinados e dez arquivos do conjunto de testes. Os dois downloads comuns permaneceram sem assinatura. O veraPDF aprovou os quatro downloads de arquivamento e os dez arquivos PDF/A-2b dos testes.
- O PDFium comparou o texto e os pixels antes e depois da assinatura em todas as páginas desses 16 PDFs. O link interno do contrato continuou levando da página 3 à página 1. A leitura PDF417 foi confirmada nas páginas de expedição. O conjunto inclui recibo contínuo, marca-d’água, matriz, Canvas direto e seleção autorizada.
- As ferramentas externas de verificação não integram a distribuição. A identidade sintética não comprova confiança pública, homologação de certificado real nem conformidade PAdES.

## Aceite técnico e decisão · C.5

**Decisão recomendada** — manter o módulo opcional em avaliação controlada no servidor. A operação produz uma assinatura CMS destacada invisível de um PDF novo. A distribuição continua desabilitada. O aceite cobre a prova local. Exigir um ciclo de homologação com o provedor real antes de liberar o uso em produção.

### Matriz de aceite

| Item | Evidência | Limite |
|---|---|---|
| C.5.1 · Integridade | O leitor de teste reconstrói o conteúdo indicado por `ByteRange` nos bytes finais, exige cobertura integral, verifica o CMS com `SignedCms` e compara o certificado. Os testes rejeitam alteração, acréscimo posterior, identidade inesperada e resposta válida para outro conteúdo. | Leitor específico do formato gerado no laboratório. Não importar PDFs arbitrários com ele. |
| C.5.2 · Interoperabilidade | O veraPDF verifica o arquivo PDF/A-2b após assinatura e carimbo. O pdfsig verifica a assinatura e a cobertura, inclusive no PDF comum. | O emissor e a autoridade de tempo são sintéticos. A opção `-nocert` omite o teste de confiança pública. |
| C.5.3 · Escala | REPDOC v4 com 100 mil registros e 2.273 páginas. O consumidor limita a materialização a um byte e usa o leitor de páginas. | A geração lê por página. A assinatura mantém cópias do PDF em memória e exige um temporário antes da entrega. |
| C.5.4 · Isolamento | Consumidores externos .NET 10 via referências de projeto. Sem Core, Designer e Viewer. O diferencial NuGet foi restrito a `Microsoft.Extensions.DependencyInjection.Abstractions` 11.0.0 e `System.Security.Cryptography.Pkcs` 10.0.15, ambas MIT. | O teste compara o grafo adicional ao do PDF existente. Não houve empacotamento ou publicação. |
| C.5.5 · Decisão | Prosseguir com CMS destacado para uso controlado e manter a assinatura fora do exportador padrão. | Homologação e distribuição dependem de decisões distintas. |

**Resultados locais.** A compilação Release terminou sem erros ou avisos. Passaram 35 testes de assinatura no Windows e 35 no Linux via WSL, além de 93 testes do exportador de PDF no Windows. O conjunto externo foi gerado no Windows. O veraPDF aprovou os dez documentos PDF/A-2b do conjunto funcional mais o arquivo de 2.273 páginas após a assinatura e o carimbo de teste. O PDF comum de controle foi verificado separadamente. A conferência dos bytes finais pela API .NET e pelo pdfsig passou nos 12 arquivos.

O PDFium comparou todas as páginas dos 11 arquivos menores e as páginas inicial, central e final do arquivo grande com a primeira revisão de cada PDF. O texto e os pixels a 144 dpi permaneceram iguais. Também houve comparação com os exemplos sem assinatura nos arquivos menores. O hiperlink interno do contrato manteve o destino na página 1. A leitura PDF417 foi confirmada nos casos de expedição nas três formas de autoria e nas páginas selecionadas.

A perda de resposta remota gera uma única consulta ao identificador da operação. Sem confirmação, o serviço informa estado desconhecido e a aplicação deve reconciliar o pedido original. A indisponibilidade do assinador, a falta de chave privada e a resposta incompatível terminaram com zero bytes entregues nos testes. Isso não garante reversão de uma operação externa já realizada.

### Medição de 100 mil registros

Windows, .NET SDK 10.0.405, Release, quatro processadores lógicos disponíveis para o runtime. Arquivo de entrada de 4.625.482 bytes, SHA-256 `AC64AD94129248194519C377B263A92982CC187D038FF880EF96CCF82DA838A2`. O ensaio usa PDF comum com e sem assinatura local. A geração da chave sintética ocorre antes do cronômetro. O tempo inclui abertura, geração, assinatura quando solicitada e escrita em disco. Não inclui rede, carimbo, impressão ou validação externa. O primeiro byte corresponde à primeira escrita no destino do consumidor.

A primeira série intercala três cenários em processos novos, descarta um aquecimento por cenário e calcula a mediana de três rodadas. Os picos gerenciado e privado são amostrados a cada 25 ms. O pico residente vem do processo. As alocações acumuladas incluem objetos já coletados.

| Cenário | Primeira escrita | Total | Pico gerenciado | Pico privado | Pico residente | Alocações acumuladas | Temporário de validação |
|---|---:|---:|---:|---:|---:|---:|---:|
| Consumidor só de PDF | 7,839 s | 15,652 s | 19.150.296 B | 46.215.168 B | 85.536.768 B | 3.503.860.496 B | 0 B |
| Módulo instalado, PDF comum | 7,788 s | 15,736 s | 19.242.176 B | 48.037.888 B | 85.053.440 B | 3.503.863.424 B | 0 B |
| Módulo instalado, PDF assinado | 22,453 s | 22,454 s | 33.517.744 B | 70.844.416 B | 113.254.400 B | 3.534.307.560 B | 4.216.381 B |

O tempo mediano da saída comum variou +0,54% e o pico privado +3,94%, abaixo do limiar de investigação de 10%. Os PDFs comuns foram idênticos byte a byte. A assinatura preservou esses 4.216.381 bytes como primeira revisão e produziu 4.249.775 bytes no total. O histograma `omnireport.pdf.staged.bytes` mede os bytes lógicos do temporário ao concluir a gravação. Cada processo usou uma pasta temporária isolada.

Houve concorrência com a compilação na primeira rodada medida. Os três tempos da saída comum com o módulo foram 45,466 s, 15,736 s e 14,389 s. Os da saída assinada foram 25,736 s, 22,454 s e 15,706 s. A diferença entre medianas não isola o custo criptográfico.

Repetimos a comparação no mesmo executável, sem compilação simultânea, alternando a ordem entre três pares de processos. A primeira execução coincidiu parcialmente com a extração externa de texto. O PDF comum levou 19,416 s, 59,168 s e 18,459 s, com mediana de 19,416 s. O assinado levou 31,864 s, 40,321 s e 22,626 s, com mediana de 31,864 s. Os picos privados medianos ficaram em 45.969.408 e 71.090.176 bytes, respectivamente. Essa dispersão impede estabelecer uma taxa estável de sobrecarga ou um compromisso de latência. Repetir em máquina dedicada e separar os tempos de preparação, assinatura e verificação antes de dimensionar filas de produção.

As [18 medições brutas](benchmarks/pdf-signing.json) incluem os três aquecimentos. Nenhum processo deixou temporários de validação. O pdfsig aprovou os sete PDFs assinados dos benchmarks, além dos 12 arquivos do conjunto de aceite. O pdftotext extraiu os identificadores de 1 a 100.000, em ordem e sem lacunas, no PDF assinado da terceira rodada e no PDF/A-2b assinado de 2.273 páginas.

### Reprodução do aceite

Na raiz, gere o arquivo com o [procedimento de benchmark](pdf-corporativo.md) e use uma pasta nova fora do repositório. O comando cria dois projetos temporários independentes e guarda os PDFs e as medições. O segundo comando usa o CLI externo do Poppler quando estiver no PATH. Em ambientes sem ele, omita `--pdfsig` e confira os arquivos separadamente. O veraPDF e o Poppler são ferramentas externas de validação.

```sh
python tools/quality/pdf_signing_benchmark.py large.repdoc ../pdf-signing-check --paired
python tools/quality/pdf_archive.py --signed --pdfsig --jar /path/to/verify.jar
```

Para incluir o PDF/A-2b de 100 mil registros, defina `OMNI_LARGE_DOCUMENT` com o caminho absoluto do REPDOC antes do segundo comando. O teste de arquivo utiliza o validador experimental em Java. Mantenha o CLI e as credenciais sob controle do servidor.

### Condições para avançar

1. Definir a política de confiança, revogação, identificação do assinante e auditoria por organização. Validar falhas e reconciliação com o serviço real.
2. Medir concorrência, estabelecer limites por trabalho e proteger o diretório temporário. A entrega só começa depois de verificar a assinatura. Cancelamento local não revoga uma assinatura remota.
3. Se houver requisito de PAdES, mapear os atributos e perfis da [ETSI EN 319 142-1 V1.3.1](https://www.etsi.org/deliver/etsi_en/319100_319199/31914201/01.03.01_60/en_31914201v010301p.pdf) e testar com validador independente de perfil. O protótipo usa `adbe.pkcs7.detached`. O carimbo experimental por si só não demonstra conformidade B-T. Não declarar PAdES, ICP-Brasil, validade jurídica ou preservação de longo prazo com base nesta prova.
