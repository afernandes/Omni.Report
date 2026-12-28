# P2.3 · PDF corporativo

**Opção B aprovada para A e B.** Base analisada em [1b9c397](https://github.com/afernandes/Omni.Report/commit/1b9c397743e72d0038d14732fa5ea3a2c3e57ed7). Este documento preserva o diagnóstico inicial. Consulte a [implementação e as medições](pdf-corporativo.md).

## Decisão recomendada

Manter o PDF comum como padrão. Entregar primeiro um perfil de arquivamento **PDF/A-2b** no exportador atual. Separar a escolha do perfil, a validação do arquivo e os serviços de assinatura e proteção. Iniciar o estudo semântico de acessibilidade antes de prometer PDF/UA.

Caso de uso inicial: uma fatura pode gerar uma cópia arquivável e uma cópia protegida para entrega, ambas a partir do mesmo documento preparado. Cada destino recebe sua própria política. [PDF/A proíbe criptografia do arquivo e admite assinatura](https://pdfa.org/pdfa-faq). Não combinar PDF/A com senha nem retirar uma opção silenciosamente. Se a cópia arquivável precisar de sigilo em repouso, o armazenamento e o controle de acesso ficam com o host.

## Comparação dos motores

A comparação usa a documentação dos produtos indicados. Não foram instalados nem medidos os seis concorrentes. “NC” indica capacidade não confirmada nas fontes consultadas, sem concluir ausência.

| Produto | Arquivamento | Assinatura | Proteção | Acessibilidade | Decisão útil para o Omni.Report |
|---|---|---|---|---|---|
| [FastReport .NET](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Export.Pdf.PDFExport.html) | [Perfis PDF/A](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Export.Pdf.PDFExport.PdfStandard.html), ICC | [Campo e assinatura pelo exportador](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/ReportObjectsFundamentals/DigitalSignatureObject.html) | Senhas e permissões | NC para PDF/UA | Separar a área visual da credencial de assinatura. |
| [DevExpress Reporting](https://docs.devexpress.com/XtraReports/2574/feature-guide-to-devexpress-reports/store-and-distribute-reports/export-reports/export-to-pdf?v=26.1) | PDF/A e validação de opções | Digital | Senha e permissões | PDF/UA e texto de leitura | Melhor referência para validar combinações antes da exportação. |
| [Telerik Reporting](https://docs.telerik.com/reporting/doc-output/configure-the-export-formats/pdf-device-information-settings) | PDF/A-1b, 2b e 3b | Certificado X.509 | Senhas e permissões | PDF/UA | Separar configurações do destino. O Telerik documenta que acessibilidade pode ignorar o nível PDF/A. Aqui a combinação não homologada deve gerar diagnóstico. |
| [Stimulsoft Reports](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.Programming.Manual/Engine/Exports/Formats_with_Fixed_Page_Layout/PDF.html) | [PDF/A e incorporação de fontes](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.Programming.Manual/Engine/Exports/Formats_with_Fixed_Page_Layout/Export_Features) | [Elemento, campo e certificado](https://www.stimulsoft.com/manuals/en/user-manual/report_internals_signature_pdf_element.htm) | Senhas e permissões | NC para PDF/UA | Oferecer assinatura sem interface interativa em serviços. |
| [SAP Crystal Reports](https://help.sap.com/docs/SAP_BUSINESSOBJECTS_BUSINESS_INTELLIGENCE_PLATFORM/baaf5c869e824d07ab0109e7b093348e/46ee21ea6e041014910aba7db0e91070.html?version=4.3.4) | NC | NC | [A SAP orienta pós-processamento para senha](https://userapps.support.sap.com/sap/support/knowledge/en/1517575) | NC | Referência para intervalo e marcadores por grupo. A KB trata da exportação direta. |
| [SSRS](https://learn.microsoft.com/en-us/sql/reporting-services/pdf-device-information-settings) | NC | NC | NC | AccessiblePDF gera PDF marcado | Separar opções do renderizador da autoria. Não equiparar marcação à conformidade PDF/UA. |
| Omni.Report em main | PDF comum, sem perfil PDF/A exposto | Sem provedor | Sem opção nativa | Sem árvore semântica PDF | Aproveitar o mesmo desenho na exportação integral e por páginas. |

## Auditoria do repositório

- [PdfExportOptions](../src/Output/Reporting.Output.Pdf/PdfExportOptions.cs) já oferece título, autor, assunto, palavras-chave, produtor, criador, data, subconjuntos de fontes e política de imagens. [UsePdfOutput](../src/Output/Reporting.Output.Pdf/PdfOutputBuilderExtensions.cs) já registra opções fluentes. Não duplicar esses contratos.
- [SkiaPdfExporter](../src/Output/Reporting.Output.Pdf/SkiaPdfExporter.cs) centraliza as rotas integral e por páginas em `WriteReport`. A primeira passagem prepara fontes e navegação. A segunda desenha com recortes, imagens e marcas-d’água. Manter as duas passagens e o cancelamento. Paginação incremental aqui significa ler páginas sob demanda, sem promessa de assinar um PDF antes de seu fechamento.
- [PdfFontSubsetter](../src/Output/Reporting.Output.Pdf/PdfFontSubsetter.cs) pode usar a fonte inteira. Distinguir autorização para incorporar de autorização para criar subconjuntos. Conferir licenças das fontes do host antes dos testes de distribuição. Incluir fontes ausentes, substituição, caracteres internacionais e mapeamento Unicode.
- [SkiaPdfRenderingContext](../src/Rendering/Reporting.Rendering.Skia/SkiaPdfRenderingContext.cs) aceita metadados diretamente e trata papel contínuo. O Canvas gravado, o Code First e o Designer podem passar pelo mesmo exportador. O Canvas direto precisa de um adaptador no pacote PDF ou de opções nativas equivalentes, sem criar dependência de Core ou inversão de referências. A saída rasterizada de `SkiaRenderingContext.ToPdfBytes` não deve herdar um selo de conformidade.
- [Viewer](../src/Blazor/Reporting.Viewer.Blazor/Features/Output/ReportViewer.BrowserOutput.cs) especializa progresso em `exporter is SkiaPdfExporter`. Um decorador pode perder esse caminho. Usar o contrato [IPageReportExporter](../src/Output/Reporting.Output/IPageReportExporter.cs) com contexto de saída PDF e capacidade de progresso, sem classificar outros exportadores como PDF. Manter o leitor do REPDOC aberto durante o consumo. Preservar WASM e limites do navegador.
- [BrowserReportOutput](../src/Blazor/Reporting.Viewer.Blazor/Output/BrowserReportOutput.cs) cria o exportador com as opções do host. [Designer](../src/Blazor/Reporting.Designer.Blazor/Features/Output/Printing/BrowserPrintService.cs) e Viewer também imprimem por PDF. Separar finalidade de impressão de download, sem aplicar senha ou assinatura automaticamente à impressão. A política do host pode negar impressão. Revisar também o [Android](../src/Printing/Reporting.Printing.Android/AndroidPrintFrameworkPrinter.cs).
- [LayoutPrimitive](../src/Reporting.Document/Primitives/LayoutPrimitive.cs) tem origem e navegação. Isso não representa por si só ordem lógica, idioma, semântica de tabela, artefatos e descrições alternativas. O PDF/UA exige trabalho antes do desenho.

## Experimento técnico fora do repositório

Windows, .NET 10, SkiaSharp 4.159.0 e [veraPDF](https://docs.verapdf.org/cli/validation/) 1.30.4. A [propriedade PdfA](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skdocumentpdfmetadata.pdfa?view=skiasharp) é booleana. O [Skia](https://api.skia.org/structSkPDF_1_1Metadata.html) descreve o suporte a elementos necessários ao perfil 2b. Não é um seletor universal de perfis.

Em um projeto temporário, copiar os fontes do exportador e seus auxiliares, mantendo as versões da solução. No inicializador de `SKDocumentPdfMetadata` de `WriteReport`, acrescentar somente `PdfA = true` como alteração funcional. Preservar a política padrão de fontes. Exportar os documentos de `Build().PaginateAsync()` dos exemplos 01, 32, 33, 34 e 40 e o de `Record(metrics)` do exemplo 40. Para o caminho direto, reproduzir as páginas do exemplo 40 em `SkiaPdfRenderingContext` com a opção desligada e ligada. Executar `verapdf --format xml --flavour 2b <pasta>` e conferir o perfil e o atributo `isCompliant` de cada arquivo. Contar arquivos esperados e erros de processamento, sem aceitar apenas o código de saída do processo.

| Arquivos | Conformes no perfil 2b |
|---|---:|
| Exportador padrão, 40 Code First e Canvas gravado | 0/2 |
| Contexto Skia direto, mesmas duas origens, opção desligada | 0/2 |
| Contexto Skia direto, mesmas duas origens, opção ligada | 2/2 |
| Exportador experimental, vendas, recibo, contrato, Tablix e duas origens de expedição | 6/6 |

Os quatro controles comuns falharam nos requisitos de identificador do arquivo, uso de DeviceRGB e metadados XML do catálogo. Esse resultado é esperado para a saída padrão. O PDF do exemplo 40 Code First passou de 38.403 para 42.662 bytes. No contexto direto com a opção ligada, chegou a 1.120.001 bytes. Os caminhos diferem no tratamento das fontes. Não atribuir essa diferença inteira ao PDF/A.

As seis páginas de expedição comparadas com o PDF padrão, rasterizadas por PDFium a 300 DPI, não apresentaram diferenças de pixels. O ZXing-C++ recuperou os três valores nas duas origens. O contrato do exemplo 33 passou em 2b e o `pdfinfo` indicou ausência de tags. Não houve validação de PDF/UA, assinatura, proteção, documentos arbitrários, Linux ou carga grande nesta prova.

## Alternativas e licenciamento

| Opção | Benefícios | Custo e risco |
|---|---|---|
| A · Apenas SkiaSharp | Menor mudança e continuidade da paginação. A prova sustenta testar 2b. | A API usada não oferece o conjunto de assinatura, proteção e semântica necessário. |
| **B · SkiaSharp mais provedores opcionais por capacidade** | Reaproveita o PDF atual. O host só instala os recursos necessários. Permite comparar implementações usando o mesmo corpus. | Exige política explícita, arquivo intermediário em algumas operações e testes de preservação. |
| C · Substituir o gerador por um SDK completo | Pode facilitar formatos adicionais e estrutura semântica. | Novo desenho, custo de distribuição, dependência de fornecedor e risco de divergência entre saídas. Só reconsiderar diante de bloqueio comprovado. |

Candidatos a protótipo, sem escolha de fornecedor nesta etapa:

- [PDFsharp](https://docs.pdfsharp.net/General/License/License.html), MIT. Primeiro candidato para [assinatura](https://docs.pdfsharp.net/PDFsharp/Topics/PDF-Features/Signatures.html) e [proteção](https://docs.pdfsharp.net/PDFsharp/Topics/PDF-Features/Encryption.html). Testar a variante multiplataforma, a versão de PDF gerada, o consumo em documentos grandes, a preservação de links, fontes e ICC e a compatibilidade com os leitores. O [suporte a arquivamento](https://docs.pdfsharp.net/PDFsharp/Topics/PDF-Features/Archiving.html) não garante conversão de arquivos importados. Não presumir PAdES por haver assinatura digital.
- [iText para .NET](https://itextpdf.com/products/itext-core), alternativa se o primeiro protótipo não atender aos requisitos. [Licenciamento AGPL ou comercial](https://itextpdf.com/how-buy). Avaliar obrigações e distribuição com o responsável pelo produto antes de adotar. Um pacote separado não resolve por si só o licenciamento.
- [veraPDF](https://docs.verapdf.org/validation/) no CI, com versão fixada, e como verificador externo opcional em servidor. O aplicativo padrão não precisa de Java. Para assinatura, usar validação independente, por exemplo [DSS](https://ec.europa.eu/digital-building-blocks/DSS/webapp-demo/doc/dss-documentation.html), em ambiente controlado, sem enviar documentos de clientes para serviços públicos.

## Fronteiras propostas para a opção B

1. **Autoria.** Configurar intenção e metadados públicos. Usar a mesma resolução de opções em Designer, Code First e Canvas gravado. Não gravar senhas, certificados privados, identificadores privilegiados ou autorização em definição, REPDOC, URL ou log.
2. **Host.** Resolver a política por usuário, empresa, finalidade e destino antes de ler as páginas. Pedido do cliente só pode selecionar capacidades permitidas. Separar opções imutáveis de configuração e credenciais por operação. Usar identidade de serviço ou [armazenamento de segredos](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets) no servidor. Nunca enviar a chave privada ao navegador. O serviço de assinatura recebe o documento ou resumo por contrato autorizado, sem exigir acesso direto à chave pela aplicação.
3. **Geração.** Manter `UsePdfOutput`, `PdfExportOptions` e `SkiaPdfExporter`. Adicionar perfil explícito `Standard` ou `PdfA2b` e validação anterior à escrita. Não introduzir flags para capacidades indisponíveis. Não modificar o contrato global de outros exportadores.
4. **Finalização.** Contratos opcionais para validação, assinatura e proteção em pacotes de saída. Implementar somente ao ter o respectivo provedor. O fluxo simples permanece direto. Quando necessário, criar armazenamento temporário privado e limitado, com cota, cancelamento, limpeza inclusive após falha e sem cópia integral em RAM. Rejeitar a operação antes de iniciar se o host não der suporte ao requisito. Em destino não reposicionável, só iniciar a cópia depois das verificações exigidas. Uma falha de transporte ainda pode interromper a cópia.
5. **Entrega.** Só declarar “validado” quando o validador tiver aprovado os bytes finais. Distinguir perfil solicitado, arquivo gerado e validação independente. Expor avisos e erros localizados, sem registrar conteúdo ou credenciais. Não armazenar em cache compartilhado o resultado personalizado de assinatura ou senha.

| Pedido | Política inicial |
|---|---|
| Comum | Caminho atual por padrão. |
| PDF/A-2b | Geração nativa. Validação obrigatória em CI e, quando exigida pelo host, antes de liberar o arquivo. Se faltar validador obrigatório, falhar. |
| PDF/A e senha | Recusar antes da geração. Permitir gerar duas cópias separadas por decisão do host. |
| Assinatura | Fechar o PDF, assinar e verificar. Validar novamente PDF/A sobre os bytes assinados se a combinação estiver homologada. Nenhuma regravação posterior. |
| Proteção | Habilitar apenas para PDF comum e provedores validados. Restrições de cópia e impressão dependem do leitor e não substituem autorização. |
| Assinatura com proteção ou PDF/UA combinado | Indisponível até prova de interoperabilidade específica. Sem substituição automática de perfil. |

## Plano de implementação

### P2.3A · Contratos e regressão · 3–5 dias úteis

1. Capturar referências do PDF comum, com metadados, fontes, links e destino não reposicionável.
2. Modelar perfil e finalidade, com validação antecipada e política do host. Manter o padrão atual.
3. Retirar a dependência do tipo concreto no progresso do Viewer e testar um exportador decorado por páginas. Garantir cancelamento, intervalos e descarte do leitor.
4. Alinhar Designer, Viewer, Code First, Canvas gravado e direto. Documentar as diferenças do modo mínimo. Separar impressão de download.
5. Fixar o corpus e a linha de base de tempo, memória, alocações, tamanho, navegação e fidelidade. Incluir REPDOC v4 e o relatório de 100 mil registros.

### P2.3B · Arquivamento PDF/A-2b · 5–9 dias úteis

1. Integrar `PdfA` no exportador e no caminho direto homologado, incluindo metadados, política de fontes e imagens.
2. Verificar XMP, identificador, perfil de saída, transparência, imagens, marcas-d’água, links e fontes. Rejeitar incompatibilidades conhecidas. Preservar pesquisa e seleção de texto.
3. No Viewer e na prévia do Designer, manter PDF como ação principal. Oferecer o perfil no menu ou diálogo de exportação quando habilitado pelo host. Não adicionar um segundo botão permanente. Localizar em inglês e pt-BR e testar com teclado, tema claro/escuro e largura de 390 px.
4. Integrar veraPDF em Windows e Linux. Exigir 100% dos arquivos positivos do corpus aprovados e rejeição dos controles negativos. Conferir saída parcial, falhas, papel contínuo, reabertura, códigos de barras e páginas selecionadas.
5. Medir tempo até os primeiros bytes e até a entrega, memória de pico, bytes temporários, tamanho, cancelamento e limpeza em 100 mil registros. Comparar três execuções aquecidas por cenário. Propor investigação para regressão superior a 10% na mediana do PDF comum. Não aceitar materialização de todas as páginas para exportar o perfil. Publicar exemplos e limites somente após aceite.

**Marco de decisão.** Rever os resultados de A e B e o custo observado antes de contratar bibliotecas ou iniciar C e D. Estimativas de engenharia para uma pessoa, excluindo aquisição, homologação externa e correção de limitações nativas.

### P2.3C · Assinaturas · protótipo de 4–7 dias úteis

Comparar um certificado de teste local e um serviço remoto simulado. Separar aparência, assinatura criptográfica e campo vazio. Testar seleção autorizada pelo servidor, certificado expirado, falha de serviço, alteração posterior, confiança da cadeia, carimbo de tempo e rejeição de entrega parcial. Conferir com validador independente. Definir a necessidade de PAdES, perfis, certificados brasileiros e validação de longo prazo com o caso de uso real. A estimativa cobre a prova, não homologação jurídica ou regulatória.

### P2.3D · Proteção · protótipo de 3–5 dias úteis

Avaliar AES-256 com biblioteca mantida, senha de abertura e permissões de proprietário, compatibilidade com leitores e políticas para chaves e senhas. Proibir algoritmos legados e redução silenciosa. Testar credenciais incorretas, isolamento entre empresas, arquivos temporários, saída grande e rejeição de PDF/A. Só liberar a combinação com assinatura após testes de compatibilidade.

### P2.3E · Acessibilidade · estudo de 4–6 dias úteis

Mapear ordem de leitura, idioma, títulos, listas, cabeçalhos, células mescladas, links, textos alternativos e artefatos decorativos. Prototipar uma tabela e uma imagem nas três autorias, inclusive marcação explícita no Canvas. Verificar quais informações sobrevivem ao REPDOC v4 e se o backend expõe a árvore de estrutura necessária. Não alterar o formato antes desse diagnóstico. Validar com leitor de tela e revisão humana, pois o [veraPDF só cobre critérios verificáveis por máquina em PDF/UA](https://docs.verapdf.org/validation/).

### P2.3F · Aceite integrado · dimensionar após os protótipos

Matriz de plataformas e leitores, casos de falha e vazamento, consumidores NuGet independentes, tamanho de cada pacote, exemplos oficiais, benchmarks e Wiki. Cada etapa anterior precisa de seus próprios testes. O aceite integrado consolida as evidências. Código e testes em inglês, documentação em português, UI em inglês e pt-BR. Publicação NuGet separada.

A e B integradas no PR #381. A [assinatura digital](plano-p2-3c-assinatura-pdf.md) tem C.1 a C.5 implementadas localmente, com [evidências do aceite](assinatura-pdf.md#aceite-técnico-e-decisão--c5). A restrição a novas bibliotecas MIT exclui a alternativa iText citada na análise inicial. D a F continuam sujeitas a nova decisão.
