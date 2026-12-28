# P2.3C · Assinatura digital de PDF

**Opção B aprovada para C.1 a C.5.** Base [PR #381](https://github.com/afernandes/Omni.Report/pull/381), commit `ec4e121`. A e B entregaram [geração e validação](pdf-corporativo.md). A [prova local de assinatura CMS](assinatura-pdf.md) usa dados sintéticos e não compõe os pacotes publicados. C.3 implementada em laboratório com [provedores e ensaios de confiança](assinatura-pdf.md). [C.4](assinatura-pdf.md#downloads-assinados--c4) validada no host de testes. [C.5](assinatura-pdf.md#aceite-técnico-e-decisão--c5) concluída localmente com recomendação de uso controlado.

## Resultado esperado

Um serviço de retaguarda deve conseguir receber um REPDOC v4, selecionar as páginas autorizadas, produzir PDF comum ou PDF/A-2b e assinar a cópia final. O usuário pode conferir no leitor quem assinou e se o arquivo mudou. O host controla permissões, credencial, política e destino. A aplicação que apenas imprime continua usando o caminho atual.

| Recurso | Significado | Primeira entrega |
|---|---|---|
| Marca visual | Texto, imagem ou selo desenhado | Recursos existentes. Não comprova autoria. |
| Campo de assinatura vazio | Espaço destinado a uma assinatura posterior | Fora do protótipo |
| Assinatura digital | Vincula a credencial ao conteúdo assinado | Uma assinatura invisível por arquivo, por operação explícita |
| Carimbo do tempo | Evidência de tempo emitida por uma autoridade | Ensaio isolado. Sem prometer PAdES-B-T |
| Conformidade de arquivo | Regras de preservação visual | Revalidar PDF/A-2b após assinar |

## Restrições e evidências

Na [implementação do exportador](../src/Output/Reporting.Output.Pdf/SkiaPdfExporter.cs#L72), `WriteReport` chama `Render` e só prepara temporário para validação obrigatória. [PdfValidationBuffer.Deliver](../src/Output/Reporting.Output.Pdf/Profiles/PdfValidationBuffer.cs#L73) sela o fluxo, valida e copia. A assinatura precisa entrar entre o fechamento do PDF e a verificação final. Um validador que já recebeu um fluxo somente leitura não deve modificá-lo. O [Canvas direto](../src/Output/Reporting.Output.Pdf/Profiles/PdfProfileRendering.cs#L14) também precisa fechar o documento antes de assinar. O [Viewer](../src/Blazor/Reporting.Viewer.Blazor/Features/Output/ReportViewer.BrowserOutput.cs) usa exportação por páginas, cancelamento e limite de entrega. Preservar essas capacidades.

### Licenças

Para qualquer biblioteca nova distribuída, exigir expressão SPDX MIT nas dependências diretas e transitivas. Bloquear licença ausente, diferente, ambígua ou alterada até nova análise. Conservar avisos e textos de licença. Em projeto .NET 10 isolado, restauramos versões fixas e conferimos os arquivos .nuspec de cada item de project.assets.json.

| Pacote do ensaio | Licença declarada | Decisão |
|---|---|---|
| [System.Security.Cryptography.Pkcs 10.0.15](https://www.nuget.org/packages/System.Security.Cryptography.Pkcs/10.0.15) | MIT | Usar APIs oficiais do .NET para CMS e RFC 3161. Versão já centralizada no repositório. |
| [PDFsharp 6.2.4](https://www.nuget.org/packages/PDFsharp/6.2.4) | [MIT](https://github.com/empira/PDFsharp/blob/v6.2.4/LICENSE) | Apenas comparação em laboratório |
| [Microsoft.Extensions.Logging.Abstractions 8.0.3](https://www.nuget.org/packages/Microsoft.Extensions.Logging.Abstractions/8.0.3) | MIT | Transitiva do ensaio |
| [Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection.Abstractions/8.0.2) | MIT | Transitiva do ensaio |

A resolução real pode variar com a versão centralizada e a plataforma. Comparar o grafo antes e depois por destino, incluindo binários nativos, na prova e na distribuição. Nenhum pacote foi adicionado ao produto. O [veraPDF](https://verapdf.org/home/index.html) é ferramenta externa preexistente de testes, com licença própria, fora dos pacotes distribuídos. Não embutir SDKs de tokens ou de serviços com licença incompatível.

### Ensaio de preservação, sem assinatura

1. Gerar o corpus de A/B com `--pdf-archive-check` e acrescentar o PDF/A de 100 mil registros (2.273 páginas). Excluir o PDF comum da contagem de positivos.
2. Em um console isolado Windows .NET 10, usar `PdfReader.Open(path, PdfDocumentOpenMode.Modify)` e `Save` para outro caminho, sem edição. Validar os resultados com veraPDF 1.30.4, perfil 2b explícito.
3. Dez arquivos de arquivamento aprovados na entrada. Nenhum dos dez passou após a regravação. Em vendas, falhou a regra 6.6.4, teste 1 da ISO 19005-2, relativa à identificação do PDF/A no XMP. O [código de salvamento](https://github.com/empira/PDFsharp/blob/v6.2.4/src/foundation/src/PDFsharp/src/PdfSharp/Pdf/PdfDocument.cs#L514) substitui os metadados. Em ensaio separado, chamar SetPdfA no corpus pequeno disparou NullReferenceException na inicialização do UAManager em todos os dez arquivos, incluindo o controle. A conclusão vale para a versão e os caminhos testados.
4. O [manipulador](https://github.com/empira/PDFsharp/blob/v6.2.4/src/foundation/src/PDFsharp/src/PdfSharp/Pdf.Signatures/PdfSignatureHandler.cs#L217) fixa `adbe.pkcs7.detached`. A interface IDigitalSigner não controla sozinha o perfil PAdES. O [assinador padrão](https://github.com/empira/PDFsharp/blob/v6.2.4/src/foundation/src/PDFsharp/src/PdfSharp.Cryptography/Pdf.Signatures/PdfSharpDefaultSigner.cs#L53) estima espaço assinando dados de teste, inadequado como padrão para autorização única por token ou cobrança remota.
5. Os arquivos Skia observados usam tabela xref clássica e não têm AcroForm. Tratar isso como observação do corpus e conferir a estrutura antes de cada operação. Não assumir estabilidade entre versões do Skia.

## Alternativas

| Alternativa | Vantagem | Risco ou limitação |
|---|---|---|
| A · PDFsharp direto | API pronta e MIT | Regravação falhou no corpus. Não liberar para arquivo. |
| **B · Finalização incremental restrita e CMS do .NET** | Preserva o conteúdo original, permite manter o PDF comum sem dependências adicionais de assinatura | Exige engenharia de estrutura PDF, memória controlada, revisão de segurança e testes de interoperabilidade |
| C · Serviço do host devolve o PDF final | Integração com infraestrutura existente | O host precisa de serviço autorizado. Impõe política de dados e validação do resultado. Nenhum SDK proprietário no Omni.Report. |

Recomendo B para a prova. Permitir C por contrato se a aplicação já dispuser de serviço. Não construir algoritmos criptográficos próprios. Não adotar biblioteca que descumpra MIT caso B falhe. Interromper a liberação e apresentar o resultado.

## Plano de execução

### C.1 · Contrato e política do host

1. Criar projeto experimental isolado e opcional, candidato a `Reporting.Output.Pdf.Signing`. Sem novas referências no Core, Canvas, Viewer ou saída padrão.
2. Separar pedido de assinatura, seleção autorizada da identidade e resultado verificável. Distinguir um provedor de assinatura CMS de um serviço que devolve o PDF completo.
3. Resolver empresa, usuário, finalidade e identidade a cada operação no servidor. Exigir autorização explícita para cópia parcial. Recusar assinatura de uma seleção por padrão.
4. Impedir chaves, senhas, PIN e caminhos de certificado em relatório, REPDOC, navegador, logs ou cache compartilhado. Registrar correlação, política, resultado e tempos sem dados sensíveis.
5. Ausência de provedor obrigatório, cancelamento ou limite excedido bloqueiam a entrega. Nunca substituir por PDF sem assinatura.

### C.2 · Prova de preservação incremental

1. Aceitar exclusivamente saída Skia recém-gerada dentro da operação. Não oferecer edição de PDFs arbitrários. Recusar entradas inesperadas, criptografadas, com revisões, formulários ou assinaturas anteriores.
2. Preservar o original e acrescentar a revisão PDF da assinatura sem redesenhar páginas. Tratar referências e dicionários de forma estruturada, sem substituição textual ou expressões regulares.
3. Preparar conteúdo em fluxo reposicionável privado com cotas, limpeza, cancelamento e limite explícito para CMS. Orçar o tamanho antes de uma autorização real. Excesso invalida a operação, sem nova assinatura automática.
4. Fechar a revisão, conferir cobertura dos bytes e validar integridade e identidade. Exigir validação final de PDF/A-2b quando solicitado. Nenhuma alteração posterior.
5. Só então copiar ao destino. Para arquivos, testar promoção atômica no mesmo volume. Em HTTP, uma interrupção após o início da transmissão ainda pode produzir download parcial.

### C.3 · Assinadores e confiança

1. Usar certificados sintéticos locais, incluindo sucesso, validade expirada, ausência de chave e cadeia não confiável. Separar integridade matemática, confiança da cadeia, revogação e autorização.
2. Avaliar [SignedCms](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.pkcs.signedcms.computesignature) e [verificação](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.pkcs.signedcms.checksignature) no Windows e Linux. Medir cópias em memória do conteúdo. Definir teto e recusar excedentes antes de assinar.
3. Simular serviço remoto com identificador idempotente, autorização negada, timeout, cancelamento e resposta inválida. Em estado indeterminado consultar o resultado antes de qualquer nova solicitação.
4. Ensaiar [RFC 3161](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.pkcs.rfc3161timestamprequest.processresponse) com dados sintéticos. Tratar tempo local, carimbo confiável e evidência de longo prazo separadamente.
5. A1 real, A3 com token ou cartão, nuvem e HSM exigem homologação específica. Um Windows Service não deve depender de caixa de PIN interativa. Não enviar relatórios a validadores públicos. Conferir casos brasileiros com [ITI](https://validar.iti.gov.br/sobre.html) apenas com dados autorizados e credenciais adequadas, em etapa separada.

### C.4 · Paridade de saída

Implementada localmente. A interface experimental recebeu tradução em inglês e pt-BR. O projeto de assinatura continua fora dos pacotes publicados.

1. Decorador com IProfiledPdfExporter, preservando seleção, finalidade e IPageReportExporter. Definir caminho assíncrono para remotos e rejeitar combinações síncronas incompatíveis antes da leitura.
2. Code First e Canvas gravado compartilham exportação e política. Canvas direto encerra o contexto sobre temporário controlado e só então finaliza. Manter o exemplo mínimo sem módulo de assinatura.
3. Designer, Viewer e CanvasViewer usam operação do servidor. Nenhuma credencial no cliente. A futura ação de download assinado aparece só quando autorizada. Imprimir e visualizar não acionam assinatura.
4. Testar REPDOC sem novo desenho, página contínua, hiperlinks, marca-d’água, pesquisa, PDF417 e seleção autorizada. Preservar telemetria e cancelamento.
5. Na prova usar um host de testes. UX definitiva, aparência visível e localização en/pt-BR da edição final dependem do aceite do protótipo.

### C.5 · Aceite e decisão

1. Verificar cada assinatura em leitor independente e pela API .NET. Rejeitar conteúdo alterado, revisão posterior indevida, certificado incorreto e resposta remota incompatível. Nenhuma assinatura de teste com a identidade real.
2. Exigir aprovação de todos os dez PDFs de arquivo após assinatura no veraPDF. Validar também o PDF comum em leitor de assinaturas. O [veraPDF](https://docs.verapdf.org/validation/) não substitui a verificação da assinatura.
3. Comparar páginas, texto, links, códigos e pixels com a referência. Medir em três execuções aquecidas o tempo, pico de memória, bytes temporários e limpeza em 100 mil registros. Manter a saída padrão sem temporário adicional e investigar regressão superior a 10%.
4. Confirmar em consumidor independente que nenhuma nova biblioteca não MIT entrou no grafo distribuído. Testar indisponibilidade do serviço e ausência de chave sem liberar bytes não verificados.
5. Entregar matriz de evidências e decisão de continuidade. Classificar apenas como CMS destacado até demonstrar todos os requisitos da [ETSI EN 319 142-1](https://www.etsi.org/deliver/etsi_en/319100_319199/31914201/01.03.01_60/en_31914201v010301p.pdf) com verificação independente. PAdES-B-B, B-T, B-LT, B-LTA e ICP-Brasil não são garantias da prova.

## Esforço e aprovação

Estimativa revisada de 7 a 12 dias úteis para uma pessoa, incluindo 1–2 em contratos e licenças, 3–5 em preservação e assinatura local, 1–2 em simulação remota e 2–3 em integração e evidências. A previsão inicial de 4–7 dias pressupunha reaproveitar o mecanismo de edição sem perder conformidade. Revisar o investimento após C.2 com uma assinatura local de teste e o corpus 2b. Sem contratação, publicação NuGet, dependência de produção ou homologação de certificados reais nesta aprovação.
