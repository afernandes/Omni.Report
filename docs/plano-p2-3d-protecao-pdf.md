# P2.3D · Proteção de PDF por senha e permissões

Plano baseado na [revisão integrada da P2.3C](https://github.com/afernandes/Omni.Report/pull/382). O ensaio abaixo foi realizado fora da solução. A [prova D.2](protecao-pdf.md) está implementada localmente, sem distribuição NuGet.

## Decisão proposta

Criar uma operação explícita de servidor para gerar PDF comum protegido, com provedor intercambiável e uma primeira prova usando exclusivamente a edição MIT do PDFsharp 6.2.4. Exigir senha de abertura, senha de proprietário distinta e política de permissões. Preservar os caminhos atuais de visualização, impressão, PDF sem proteção e [assinatura digital](assinatura-pdf.md).

| Alternativa | Avaliação |
|---|---|
| A · Incorporar PDFsharp ao exportador padrão | Aumenta as dependências do Minimal e vincula atualizações do PDF convencional a uma versão com restrição de licença. Descartar. |
| **B · Provedor opcional isolado** | Permite conferir licença e fidelidade por versão, substituir o provedor e continuar com o exportador atual quando não houver proteção. Recomendada para a prova. |
| C · Adiar a proteção embutida e usar controle de acesso no host | Alternativa se a organização exigir manutenção ativa da biblioteca em uma linha MIT. O controle de acesso sozinho deixa de atuar quando o arquivo baixado é redistribuído. |

Não implementar criptografia própria. Se a versão admissível perder condições de uso, suspender o provedor até aprovar uma alternativa MIT. Nunca entregar automaticamente uma cópia sem proteção em caso de falha.

## Referências de produto

| Produto | Comportamento documentado | Aplicação no Omni.Report |
|---|---|---|
| [FastReport .NET](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/PreviewPrintExport/Export/ExportToPDF.html) | Guia de segurança na exportação com senhas de usuário e proprietário e permissões. | Ação identificável junto ao PDF, fora das propriedades do relatório. |
| [DevExpress](https://docs.devexpress.com/CoreLibraries/DevExpress.XtraPrinting.PdfPasswordSecurityOptions.EncryptionLevel) | Senha de abertura, senha de permissões e nível de criptografia, incluindo AES-256. | Um perfil forte aprovado pelo host, sem seletor de algoritmos antigos. |
| [Telerik Reporting](https://www.telerik.com/products/reporting/documentation/doc-output/configure-the-export-formats/pdf-device-information-settings) | Configuração por operação de renderização com OwnerPassword e UserPassword. | A política pertence ao servidor, inclusive em relatórios de fila. |
| [Stimulsoft](https://docs.stimulsoft.com/Stimulsoft.Server.Manual/Viewer/Exports/Formats_with_Fixed_Page_Layout/PDF/Encryption.html) | Distingue a exigência de senha para abrir das permissões de impressão e cópia. | Mostrar exatamente quais operações serão permitidas. |

A [Adobe](https://helpx.adobe.com/content/dam/help/en/pdf/acrobat_reference.pdf#page=437) alerta que o cumprimento das permissões depende do leitor. Senha de abertura protege a leitura do arquivo. Permissões são instruções ao leitor e não garantem bloqueio de reprodução. A [PDF Association](https://pdfa.org/pdfa-faq/) confirma que PDF/A proíbe criptografia do arquivo. Se forem necessárias duas finalidades, gerar saídas independentes e aplicar controle de acesso ao repositório de arquivo.

## Licenças e manutenção

A referência genérica a PDFsharp no [plano inicial](plano-p2-3-pdf-corporativo.md) precisa ser entendida por versão. O [pacote 6.2.4](https://www.nuget.org/packages/PDFsharp/6.2.4) e o [código da tag](https://github.com/empira/PDFsharp/blob/v6.2.4/LICENSE) declaram MIT. A [política oficial](https://docs.pdfsharp.net/LICENSE.html) mudou a partir de 6.5.0 e de 7.0.0 Preview 2. Excluir as edições AGPL e comerciais, inclusive de atualizações automáticas. Não presumir que a linha 6.2 receberá correções futuras.

No projeto isolado .NET 10, as quatro entradas do grafo de pacotes declararam MIT no arquivo de metadados NuGet. PDFsharp foi fixado em [6.2.4] e System.Security.Cryptography.Pkcs em [10.0.15]. Microsoft.Extensions.Logging.Abstractions 8.0.3 e Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2 foram transitivos. A consulta de vulnerabilidades não reportou avisos nesse grafo na data do ensaio. Verificar novamente com o grafo real da solução e do consumidor, que pode resolver versões diferentes. Manter ferramentas externas de validação fora das dependências distribuídas.

## Evidência de viabilidade

A [documentação de criptografia](https://docs.pdfsharp.net/PDFsharp/Topics/PDF-Features/Encryption.html) distingue o padrão AES-128 da operação explícita de 256 bits. No ensaio, um aplicativo descartável solicitou V5 pelo provedor, com credenciais sintéticas. Foram usados somente PDFs comuns novos do Omni.Report. Não foi importado um PDF protegido nem um PDF/A.

- Dez arquivos pequenos com 23 páginas ao todo, incluindo contrato, matriz, recibo contínuo, etiquetas, marca-d’água, Canvas gravado, Canvas direto e seleção de páginas. Mais um arquivo de 100 mil registros com 2.273 páginas.
- Nos 11 arquivos, o PDFium abriu com a senha de usuário e de proprietário, recusou senha incorreta e ausência de senha e indicou revisão 6. Todos os arquivos de saída declararam PDF 2.0. No contrato o pdfinfo confirmou AES-256 e as restrições solicitadas. A entrada desse contrato era PDF 1.4.
- O texto, a renderização a 144 dpi e os destinos internos coincidiram nas 23 páginas menores e nas páginas inicial, central e final do documento grande. Os códigos PDF417 foram lidos nos exemplos de expedição. A saída grande passou de 4.216.381 para 4.279.938 bytes.
- Estes resultados não garantem suporte de leitores antigos, preservação integral de metadados, execução em Linux ou desempenho sob concorrência. O provedor regrava o documento. A etapa de proteção não oferece garantia de memória constante. A [prova C.2](plano-p2-3c-assinatura-pdf.md) já identificou problemas de regravação de PDF/A. Recusar também documentos previamente assinados.

## Desenho arquitetural

O host autoriza a operação e resolve senhas e permissões por trabalho. O exportador Skia prepara um PDF comum em armazenamento privado limitado. O provedor gera o arquivo protegido separado, confirma o perfil esperado e só então inicia a entrega. As entradas ficam restritas aos bytes recém-gerados pelo Omni.Report. Evitar uma API pública de transformação de arquivos arbitrários.

O contrato de capacidade opcional fica na fronteira de saída PDF. O adaptador concreto permanece em projeto separado, inicialmente não empacotável. Nenhuma referência nova no Core, Canvas, Minimal, Viewer ou Designer ao provedor concreto. O host pode exigir proteção obrigatória e impedir saídas alternativas para a mesma operação. Ausência de provedor nessa política deve resultar em recusa, inclusive em callbacks.

Não persistir senhas no modelo, REPDOC, configuração serializada, histórico, telemetria, mensagens de erro, linha de comando nem nomes temporários. O host controla a senha de proprietário. Na primeira etapa, resolver também a senha de abertura no servidor. Não inventar credenciais derivadas de informações pessoais. Não alegar eliminação completa de cópias em memória gerenciada. O host é responsável pelo canal de entrega da senha ao destinatário.

## Opções por exportação

O registro configura serviços e, opcionalmente, valores padrão. Não há dependência técnica entre registrar o provedor e escolher permissões. O mesmo serviço deve permitir gerar uma via editável e outra restrita sem alterar o registro, o relatório ou o estado de outra operação.

| Momento | Responsabilidade |
|---|---|
| Inicialização | Registrar o provedor, o autorizador, os limites de recursos e os padrões opcionais. |
| Solicitação | A aplicação informa apenas os ajustes do arquivo atual, como título, autor, qualidade das imagens e permissões. |
| Autorização no servidor | Avaliar o pedido completo segundo usuário, empresa, documento, intervalo e finalidade. Recusar permissões incompatíveis com restrições obrigatórias antes de desenhar ou gravar. |
| Geração | Usar uma configuração imutável por operação. O nome do download é uma opção de entrega independente do título interno. |

Prioridade para valores editáveis, da maior para a menor: ajuste da operação, padrão do host, padrão da biblioteca. Uma proibição obrigatória da política não é um padrão. Distinguir valor omitido de `false` e permitir substituir apenas um campo sem limpar os demais. Exemplo com a política do servidor registrada e o exportador protegido resolvido no escopo da aplicação.

```csharp
services.AddPdfProtection<InvoiceProtectionPolicy>();
```

```csharp
await exporter.ExportAsync(report, output, options => options
    .Title("Invoice 1024 - Internal review")
    .Protection(p => p.AllowModify(true)), cancellationToken);
```

O host pode definir `AllowModify(false)` como padrão e autorizar a exceção acima. Se a política proibir edição, recusar o pedido explícito. Uma operação seguinte sem ajuste volta ao padrão. O PDF convencional usa as mesmas opções de metadados sem exigir o módulo de proteção. Resolver tudo antes de renderizar e assinar, sem modificar o arquivo depois da assinatura.

No Designer e nos Viewers, oferecer ao host configuração assíncrona antes da geração, inclusive para arquivos assinados. Expor ao usuário somente as escolhas autorizadas. Preservar a exportação direta sem diálogo quando o host fornecer todas as opções. Validar dois pedidos simultâneos com títulos e permissões opostos, retorno ao padrão, preservação de metadados omitidos e recusa de exceção proibida sem entrega de bytes.

## Etapas

### D.1 · Opções por arquivo · implementada localmente

1. D.1.1. Separação entre serviços do host, opções padrão e ajustes imutáveis por operação.
2. D.1.2. Métodos fluentes individuais, metadados parciais, compressão, resolução e fontes.
3. D.1.3. Configuração compartilhada por relatório paginado, REPDOC, Canvas e assinatura.
4. D.1.4. Eventos assíncronos canceláveis antes da exportação no Designer e no Viewer, inclusive no exemplo CanvasViewer.
5. D.1.5. Verificação de concorrência, precedência, perfil proibido e metadados. No Edge, os três fluxos usaram a amostra PDF417, com uma via personalizada, outra padrão, uma tentativa cancelada e uma via assinada. O REPDOC foi aberto sem novo desenho. O veraPDF confirmou PDF/A-2b e o pdfsig verificou a cobertura integral nos três arquivos assinados com identidade de teste. Isso não atesta confiança no certificado.

Consulte os [exemplos por arquivo](pdf-corporativo.md). As permissões permanecem em estudo.

### D.2 · Contrato de proteção e prova do provedor MIT · implementada localmente

Definir proteção desabilitada, opcional ou obrigatória por usuário e documento. Autorizar cada solicitação com intervalo original, total de páginas e finalidade, admitindo total desconhecido no Canvas direto. Exigir senhas distintas e válidas sem truncamento silencioso. Testar caracteres internacionais, limites, cancelamento e permissões opostas em pedidos concorrentes. Recusar antes da geração pedidos incompatíveis com as regras do servidor, PDF/A, assinatura ou impressão automática.


1. Fixar a versão exata e validar o grafo com política de licença MIT e auditoria de dependências na CI.
2. Gerar somente AES-256, PDF 2.0 e revisão 6. Conferir criptografia de metadados e ausência de dados sensíveis nos diagnósticos.
3. Mapear impressão proibida, reduzida ou integral, cópia, edição, comentários, preenchimento e montagem. Preservar a leitura assistiva compatível com o padrão.
4. Isolar arquivos temporários por trabalho, aplicar limites de tamanho e concorrência e verificar limpeza após falha ou cancelamento.
5. Validar com leitor independente a abertura, as permissões, a fidelidade e o comportamento de falha em Windows e Linux. Decidir se o provedor pode avançar.

### Resultado local da D.2

- O módulo opcional usa PDFsharp 6.2.4, System.Security.Cryptography.Pkcs 10.0.15, Microsoft.Extensions.Logging.Abstractions 8.0.3 e Microsoft.Extensions.DependencyInjection.Abstractions 11.0.0 como dependências adicionais no grafo restaurado. Todas declararam MIT. A auditoria NuGet local não emitiu alertas na restauração.
- Os 16 testes do módulo passaram no Windows e no Ubuntu via WSL. Nos dois ambientes, o PDFium abriu seis documentos com credenciais sintéticas de usuário e proprietário, recusou credenciais incorretas e ausentes e confirmou revisão, permissões, texto e pixels a 144 dpi em relação à saída original. O conjunto inclui Canvas direto, relatório paginado, REPDOC e variações de permissões.
- No Edge, sob política obrigatória de teste, Designer, Viewer e CanvasViewer entregaram o exemplo de expedição PDF417 protegido, com três páginas e impressão limitada. O CanvasViewer reabriu o REPDOC sem novo desenho. Não houve homologação em Acrobat Reader, PDV ou serviço Windows.
- Recomenda-se avançar com a integração controlada D.3. Reservar a decisão de distribuição e produção para depois do aceite com documentos grandes e leitores reais.

### D.3 · Integração operacional

- D.3.1. Registro com opções fluentes e `WithProtection` preservando a configuração do renderizador.
- D.3.2. Intervalo original em relatórios paginados e preparados. Autorização de uso único e verificação durante a leitura.
- D.3.3. Fila limitada e ciclo de vida de `ServiceBase` em processo, sem interface gráfica. Continua pendente homologar o serviço instalado sob conta dedicada no SCM.
- D.3.4. Progresso por etapa, cancelamento inclusive durante a espera, liberação das vagas e tentativa de reversão da entrega.
- D.3.5. [Consumidores externos e fidelidade](protecao-pdf.md) com contrato Rich Text, matriz e etiquetas PDF417. As duas variantes são compiladas fora do repositório usando referências de projeto. Sem publicação de pacotes.

### D.4 · Interface e experiência de uso

Implementada localmente. Consulte o [guia do diálogo](protecao-pdf.md#habilitar-o-diálogo).

- D.4.1. Ação opcional ou obrigatória e diálogo compartilhado entre Designer e Viewer.
- D.4.2. Credenciais resolvidas exclusivamente pelo servidor, com indicação de senha de abertura obrigatória e gestão das duas senhas pela aplicação.
- D.4.3. Impressão e cinco permissões por arquivo, editáveis ou bloqueadas pelo servidor.
- D.4.4. Exclusão de PDF/A e assinatura, com recusa de saída comum diante de pedido protegido.
- D.4.5. Progresso, cancelamento e localização. No Edge, validação com teclado, temas claro e escuro, inglês e pt-BR, inclusive Viewer e CanvasViewer com 390 px. A permissão de cópia foi conferida no PDF entregue.

### D.5 · Aceite

Resultados e reprodução no [aceite da proteção PDF](aceite-protecao-pdf.md).

Critérios para repetição em ambiente dedicado. Repetir o conjunto funcional e os benchmarks com 100 mil registros em três processos após aquecimento por cenário. Medir geração, proteção e entrega separadamente, pico privado e gerenciado, temporários e concorrência. Investigar regressão superior a 10% no caminho comum. Verificar consumidores independentes e compatibilidade em Acrobat Reader, Edge e leitor Linux. Validar os leitores efetivamente utilizados pelo PDV. Documentar as limitações antes de decidir sobre produção e publicação.

## Próxima decisão

Condicionar o uso em produção à manutenção da licença MIT, à homologação dos leitores e do serviço instalado e ao aceite do consumo de recursos no ambiente de destino. Manter fora deste primeiro ciclo a combinação de proteção com assinatura, o modo de permissões sem senha de abertura, a entrada manual de senhas no navegador e qualquer publicação NuGet.
