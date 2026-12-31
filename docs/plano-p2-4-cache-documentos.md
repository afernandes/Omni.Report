# P2.4 · Cache de documentos preparados

**Decisão arquitetural registrada em 31/12/2026.** Referência da análise [main após o PR #386](https://github.com/afernandes/Omni.Report/commit/de044497d28f70db7d2e40f4b4aafe9918f1d031). Opção B aprovada para estudo. P2.4A concluída. B–F em espera. [P2.4A · Resultados e decisão](desempenho-cache-documentos.md). Os experimentos estão restritos ao projeto de benchmarks.

## Decisão após revisar o uso em produção

Priorizar emissão única por padrão. Um usuário que abre, navega, imprime e exporta o mesmo documento pode usar a preparação em curso. Uma reimpressão histórica pode abrir explicitamente o REPDOC salvo, com autorização da aplicação. Uma nova consulta deve usar os dados atuais. A reutilização automática de resultados entre execuções permanece adiada.

A hipótese de baixa repetição vem do cenário de uso informado. A P2.4A mediu custos sintéticos e não a frequência em produção. Uma demanda futura deve demonstrar repetição da mesma revisão válida ou concorrência relevante de pedidos idênticos. Avaliar coordenação de pedidos em andamento sem retenção após o término se esse for o único problema observado.

### Critérios de independência para eventual retomada

- A extensão poderá consumir [IPreparedPageSource](../src/Reporting.Document/Pages/IPreparedPageSource.cs). Os contratos específicos de cache, provedores e integrações devem ficar fora dos pacotes de base. A aplicação compõe o serviço por fora e entrega a fonte pronta ao Viewer ou ao exportador.
- Sem instalar a extensão, nenhuma referência direta ou transitiva a ela, inclusive por metapacote padrão. Sem registro implícito em AddReporting(), tarefas de limpeza, catálogo, diretório adicional ou cálculo de identidade na execução comum. A política também requer adesão explícita por relatório. Preservar os arquivos temporários já usados pela paginação normal.
- Se necessário, distribuir a persistência SQLite separadamente da retenção local. O uso independente de SQLite como fonte de dados continua permitido.
- Antes de aceitar código, testar consumidores isolados com e sem a extensão. Verificar o grafo, os manifestos NuGet, project.assets.json e a saída publicada. Exercitar Minimal, Code First, Viewer, Designer e PDF sem instalar o pacote. Rejeitar qualquer dependência do cache nesses fluxos.

## Alternativa para estudo futuro

Adotar **reuso explícito de uma revisão imutável**. Começar pelo mesmo processo e pelo mesmo usuário, sob autorização do host. Separar a política de reuso, o catálogo de entradas e a fonte paginada. Manter o REPDOC v4 como representação portátil e avaliar um catálogo SQLite opcional para persistência local. Preservar o fluxo incremental para uso único. Não criar um banco próprio nem alterar o formato nesta etapa.

Exemplo de valor para o ERP. O usuário abre um fechamento, volta à listagem e reabre o mesmo fechamento. Se a aplicação puder confirmar a mesma revisão dos dados e o mesmo acesso, abre-se a revisão pronta. Se o fechamento for retificado, uma nova geração substitui a anterior para novas visitas. Um recibo produzido e impresso uma única vez no PDV pode seguir direto para a impressora. Arquivo fiscal histórico que precisa sobreviver à expiração exige armazenamento durável próprio.

## O que já existe

- [PreparedReport](../src/Reporting.Layout/PreparedReport.cs) mantém pares de deslocamento e tamanho em memória e arquivo temporário de acesso aleatório, exclusivo e apagado ao fechar. Útil para a sessão. Guardar seu caminho em outro processo não prolonga sua vida.
- [PackageWriter](../src/Reporting.Document/Serialization/Package/PackageWriter.cs) exige a contagem, grava páginas em ZIP, compartilha imagens de marca e finaliza índice, seções e manifesto. [PackageReader](../src/Reporting.Document/Serialization/Package/PackageReader.cs) percorre entradas e descritores na abertura. O custo inicial cresce com o número de páginas. Depois, `_pages[index]` acessa diretamente o descritor. Descompressão, conferência e reconstrução continuam custando por página.
- [RepDocPageSource](../src/Reporting.Document/Serialization/Package/RepDocPageSource.cs) protege a leitura com uma trava. Abrir um leitor por consumidor de arquivo evita compartilhar cursor e descarte. Para documentos temporários, medir a contenção antes de permitir vários consumidores.
- [ReportViewer.Execution](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.Execution.cs) já aceita uma fonte paginada, mas a [fábrica por idioma](../src/Blazor/Reporting.Viewer.Blazor/Features/Globalization/ReportViewerSource.Languages.cs) retorna `PreparedReport`. Oferecer uma entrada adicional com ciclo de vida explícito. O cache de páginas, a busca, as miniaturas e as imagens do Viewer continuam locais.
- [Limites de leitura](../src/Reporting.Document/Serialization/Package/RepDocLimits.cs) e [gravação](../src/Reporting.Document/Serialization/RenderedReportFile.cs) incluem 10 mil páginas, 32 MiB comprimidos, 256 MiB expandidos e 4 MiB de metadados. Os limites para materialização integral são independentes. Um acerto de cache continua sujeito à política atual de leitura.

## Como os motores tratam o problema

Comparação documental das APIs indicadas. Sem inferir o banco interno dos produtos nem comparar tempos entre fabricantes.

| Produto e referência | Mecanismo documentado | Aplicação ao Omni.Report |
|---|---|---|
| [FastReport .NET](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/TheReport/ReportProperties.html) e [WebReport](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Web.Cache.WebReportCacheOptions.html) | Use file cache reduz pressão de memória durante a geração. WebReport tem políticas de expiração da instância. | Preservar o uso temporário e a [reabertura explícita de FPX](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Preview.PreparedPages.html). Essas APIs não demonstram deduplicação automática entre execuções por parâmetros. |
| [DevExpress Web Document Viewer](https://docs.devexpress.com/XtraReports/404234/web-reporting/document-viewer-for-web/document-viewer-caching) | Armazena documentos e páginas para o Viewer. Ao atualizar a página web, o fluxo documentado cria novas instâncias do relatório e do documento. | Armazenamento compartilhado entre servidores não implica reutilizar automaticamente uma consulta equivalente. |
| [Telerik Reporting REST](https://www.telerik.com/products/reporting/documentation/embedding-reports/html5-viewer-telerik-rest-service) | Distingue duração da sessão do cliente e compartilhamento do documento. `ReportSharingTimeout` inicia em zero. | Distinguir tempo de uso ativo, validade de dados e remoção física. Compartilhamento explícito. |
| [Stimulsoft ASP.NET Core](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.Programming.Manual/Reports_Web/ASP_NET_Core/Using_Web_Viewer/Settings.html) | ObjectCache é o padrão do Viewer. Permite sessão, representação compactada ou None. Sem cache, cada ação pode exigir recarregar o relatório. | Conservar o estado para navegar não obriga a compartilhar dados com uma nova emissão. |
| [SSRS](https://learn.microsoft.com/en-us/sql/reporting-services/report-server/caching-reports-ssrs) | Distingue instâncias por parâmetros, expira resultados e restringe relatórios dependentes do usuário ou de credenciais. | Por padrão, recusar reuso quando a visibilidade ou a revisão dos dados não puderem ser comprovadas. |

## Onde os índices ajudam

| Operação | Estrutura indicada | Justificativa |
|---|---|---|
| Obter a página 5.000 | Vetor denso de descritores | Acesso posicional O(1) depois de abrir. Uma árvore exigiria mais indireções. |
| Encontrar uma revisão exata | Dicionário em memória ou índice único B-tree em `(scope, cache_key)` | O dicionário atende ao processo. A árvore oferece persistência e unicidade transacional. |
| Remover expirados em lotes | B-tree em `expires` e desempate pelo identificador | Atende faixa e ordenação. Evita percorrer o diretório de arquivos a cada requisição. |
| Invalidar por fonte ou modelo | Versão na chave ou tabela invertida de dependências por revisão | A versão evita buscas em massa. A tabela só compensa se a remoção imediata for necessária. |
| Buscar texto | Índice invertido opcional por documento, como [FTS5](https://www.sqlite.org/fts5.html) | Avaliar separadamente. Tokenização não equivale a busca de trecho, acentos ou seleção em Rich Text. O índice duplica conteúdo sensível. |
| Reutilizar imagens grandes | Referências locais por conteúdo, com limites de expansão | Medir em logotipos e imagens repetidas. O v4 já compartilha imagens de marca. Evitar deduplicação global entre empresas. |

### Lições dos bancos

- **SQLite** usa [páginas de B-tree e páginas de excedente](https://www.sqlite.org/fileformat.html). Um catálogo pequeno com arquivos externos simplifica a leitura por caminho. Comparar também BLOB para documentos pequenos, pois mantém conteúdo e metadados na mesma transação. [WAL](https://www.sqlite.org/wal.html) permite leitores enquanto um escritor publica, mas serializa os escritores e requer processos no mesmo host. Não manter uma transação durante toda a visualização. Medir checkpoints e contenção. Evitar escrita em todo acesso só para atualizar recência.
- **LiteDB** usa [skip lists](https://www.litedb.org/docs/indexes/) nos índices e [FileStorage](https://www.litedb.org/docs/filestorage/) para arquivos em blocos. É alternativa se a aplicação já o utiliza. Verificar leitura aleatória, descarte e recuperação sem reconstruir todo o ZIP. Não há ganho demonstrado em fragmentar novamente cada página.
- **PostgreSQL** combina [snapshots MVCC](https://www.postgresql.org/docs/current/mvcc.html) com [índices especializados](https://www.postgresql.org/docs/current/indexes-types.html). Aplicar a ideia de gerações imutáveis com troca de referência, sem reproduzir o mecanismo transacional. B-tree atende identidade e expiração. BRIN só merece teste para catálogos enormes com forte correlação física. GIN interessa a buscas invertidas. [TOAST](https://www.postgresql.org/docs/current/storage-toast.html) separa valores grandes em partes. Para múltiplos servidores comparar catálogo relacional e objetos externos com leitura por faixa. Evitar dupla compressão indiscriminada.
- **Formato futuro**. Se abrir o índice dominar a latência, avaliar primeiro reuso do índice já validado para a mesma geração e depois um índice binário de tamanho fixo ou blocos com diretório esparso. Comparar abertura, memória e bytes lidos. Não remover verificações do ZIP. Só propor revisão de formato com evidência mensurável.

## Experimentos exploratórios

Medições locais em Windows, SDK .NET 10.0.405, Release, fora da solução. [Scripts e dados brutos](medicoes-p2-4.md). Não foram alterados os limites do produto. Não houve benchmark comparativo de fornecedores.

### Preparar, persistir e reabrir

Cenário inspirado no [benchmark de globalização](desempenho-globalizacao.md), com registros gerados em memória, tradução incorporada e um texto por linha. Aqui `PrepareAsync` inclui a preparação integral em armazenamento temporário. Os tempos não são comparáveis aos de `StreamPagesAsync`, que pode entregar a primeira página antes de concluir a execução. O experimento atual usa o caminho existente de duas etapas, preparação seguida de `SavePackage`. Cada reabertura ocorreu logo após gravar, sem limpar caches do sistema operacional.

Medianas de três passagens após aquecimento com 2 mil linhas. Tempos em milissegundos. A coluna de abertura com primeira página inclui a abertura. A leitura completa começa depois da leitura da primeira e da última e inclui conferência do texto e da ordem de cada linha.

| Linhas | Páginas | Preparar | Gravar v4 | Abrir | Abrir + primeira | Última após abrir | Ler e conferir todas | ZIP / expandido em MiB |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 10.000 | 228 | 676,24 | 551,94 | 15,90 | 17,07 | 0,35 | 251,70 | 0,25 / 5,62 |
| 100.000 | 2.273 | 1.369,83 | 1.908,64 | 18,98 | 19,38 | 0,30 | 935,97 | 2,51 / 56,43 |
| 1.000.000 | 22.728 | 10.678,29 | 20.197,17 | 126,29 | 126,70 | 0,20 | 11.643,70 | 25,07 / 566,22 |

A carga maior cabe nos 32 MiB comprimidos, mas supera os limites padrão de páginas e expansão. Para dados controlados, o experimento permitiu 30 mil páginas, 512 MiB de arquivo, 32 MiB de metadados, 1.500 MiB expandidos e 1.500 MiB temporários. Não expor essa configuração como política para arquivos recebidos. Uma recusa por limite do cache deve preservar o processamento normal quando permitido.

Para visitas que exigiriam nova preparação integral, uma conta aproximada é `reaberturas × (preparar − abrir e ler a primeira) > gravar`. A 1 milhão de linhas, duas reaberturas economizariam cerca de 21,10 s de preparação contra 20,20 s de gravação. A margem é pequena e varia por execução. Isso equivale a três visitas no total, sem incluir validação de acesso, rede, expiração ou custo do catálogo. Não é um limiar de produção. Para uma única visita o custo de gravar é adicional. Se o REPDOC já é gerado por exigência do aplicativo, o custo marginal muda.

A leitura integral com conferência não reproduz o trabalho de uma exportação. Comparar os mesmos destinos ponta a ponta na etapa A. A primeira página de um fluxo incremental pode chegar antes da abertura de um REPDOC grande. A leitura da última página com o arquivo aberto já é barata nesta amostra. Otimizar a abertura e a gravação tem precedência sobre trocar o índice posicional.

### Catálogo SQLite

SQLite 3.50.4 via Python, sem pacote novo no produto. 100 mil linhas sintéticas de metadados, 100 escopos, chaves de 32 bytes, validade distribuída e nenhum documento no banco. Mediana de 101 consultas aquecidas por operação em um processo, incluindo a chamada Python e o retorno das linhas. A mesma tabela foi consultada antes e depois da criação dos dois índices.

| Operação | Sem índices explícitos | Com índices | Plano observado |
|---|---:|---:|---|
| Consultar uma chave existente no escopo | 8,544 ms | 0,061 ms | Varredura passa a busca pelo índice único |
| Selecionar os 100 primeiros vencidos | 14,003 ms | 0,137 ms | Varredura e ordenação temporária passam a leitura coberta pelo índice de expiração |

O arquivo cresceu de 4.894.720 para 10.362.880 bytes. O teste mede seleção, sem apagar arquivos. Não mede concorrência, custo de manutenção dos índices, isolamento ou desempenho frente a um dicionário em memória. Houve sobreposição parcial com a carga .NET. Estes dados sustentam testar índices no catálogo persistente, sem escolher ainda o provedor definitivo.

## Alternativas e consequências

| Estratégia | Complexidade e custo | Limite de escala | Decisão proposta |
|---|---|---|---|
| A. Fluxo atual por sessão | Mínimo, sem cópia adicional | Repete trabalho em uma nova sessão | Padrão para uso único e dados sem revisão confiável |
| B. Cache local opcional em duas camadas | Moderado. Catálogo em memória, retenção limitada e persistência opcional | Um processo inicialmente. Múltiplos processos locais exigem coordenação | **Reservada para demanda futura** |
| C. Banco incorporado obrigatório para todo REPDOC | Alto. Novo formato, migração, dependência e manutenção | Ganho incerto em páginas sequenciais | Descartar nesta etapa |
| D. Cache distribuído com banco e armazenamento de objetos | Alto. Rede, concorrência e recuperação distribuída | Múltiplos nós | Estudo posterior se a implantação exigir |

### Contratos propostos e fronteiras

Criar um módulo opcional `Reporting.Document.Cache` referenciando `Reporting.Document`, sem dependência de Layout, Designer, SQL ou ASP.NET Core. As integrações referenciam o módulo, nunca o inverso. Provedor SQLite em projeto à parte somente após o aceite. Não acrescentar dependências obrigatórias ao Minimal. O host mantém suas regras de identidade e validade. Revisar os nomes públicos no protótipo.

- `PreparedDocumentRequest` descreve uma revisão e um escopo emitidos pelo servidor. O relatório e o cliente não escolhem a autorização, a chave física ou o caminho.
- `IPreparedDocumentCache` coordena aquisição, criação única por chave, invalidação e descarte. A fábrica é chamada só na ausência de revisão válida. Separar o contrato de armazenamento da política de admissão e do relógio.
- `IPreparedDocumentLease` dá acesso temporário a `IPreparedPageSource` e preserva seções, idioma e diagnósticos. Cada aquisição tem descarte independente. Encerrar uma janela não pode invalidar a leitura de outra.
- A API deve distinguir **reutilizar**, **atualizar** e **ignorar**. A atualização exige a mesma autorização. Ações da interface só aparecem quando o host oferece a política. O Viewer, a prévia e o Code First usam o mesmo serviço. Canvas pode oferecer a fábrica de desenho ou um documento gravado, sem depender das bandas. Abrir um REPDOC já salvo não exige recopiá-lo.

### Identidade, expiração e autorização

1. Autorizar antes da consulta e novamente antes de entregar a revisão. Validar o acesso em cada operação protegida, inclusive download e impressão. Revogação deve interromper novos acessos e encerrar a sessão afetada. Não confiar no conhecimento do identificador.
2. Começar com isolamento por empresa, usuário, permissões efetivas e revisão da política. Compartilhamento entre pessoas somente se o host atestar equivalência dos dados e da apresentação. Incluir filtros por linha e marcas personalizadas.
3. Usar uma identidade canônica versionada com tipos, ordem significativa, nulo, datas e fuso, definição, parâmetros efetivos, revisões coerentes de todas as fontes e sub-relatórios, tema, fontes tipográficas, recursos, cultura, idioma, moeda, catálogo, scripts, funções e versão do renderizador. Usar identificador opaco. Não registrar valores, credenciais ou conteúdo. Formato de exportação só entra se mudar a paginação ou o conteúdo.
4. Se houver relógio, aleatoriedade, script com efeitos colaterais ou estado externo sem revisão reproduzível, ignorar o cache por padrão. Obter a revisão junto com os dados ou conferir novamente antes da publicação. Expiração limita retenção e não prova atualidade.
5. Manter somente páginas preparadas. Aplicar credenciais, proteção, assinatura e permissões de PDF no momento de cada exportação. Exportações de dados que consultam registros originais, como Excel analítico, seguem suas próprias regras. O cache não substitui essa fonte.

### Concorrência, falhas e espaço

- Unir pedidos simultâneos equivalentes. Cancelar um interessado não cancela os demais. Cancelar o produtor se todos desistirem e a política permitir. Não manter travas globais durante consultas, paginação ou E/S.
- A geração começa privada. Para persistência, escrever em arquivo temporário protegido, validar e fechar, promover para nome imutável no mesmo volume e só então trocar a referência do catálogo em transação curta. Conferir a geração esperada para impedir que um produtor antigo republique uma entrada invalidada.
- Arquivo e banco não formam uma transação única. Recuperar arquivos órfãos, registros sem conteúdo e gerações interrompidas. Entre processos, exigir reserva com vencimento e versão de posse ou restringir o provedor a uma instância. Remover revisões antigas somente após liberar as leituras ativas.
- Limitar bytes, quantidade, concorrência e validade por empresa e no total. Começar com expiração absoluta e descarte por recência aproximada. Arquivos removidos do catálogo deixam de receber leitores novos. Se faltar espaço, preservar a execução normal autorizada e não gravar. Corrupção invalida a entrada. Nunca servir dados expirados como recuperação silenciosa.
- Arquivos contêm dados do relatório em claro após descompressão. Usar diretório privado fora da raiz web, permissões restritas e política de proteção em repouso do host. Desativar persistência onde a proteção exigida não estiver disponível. Não tratar o cache como armazenamento legal.

## Plano por etapas (somente A concluída)

| Etapa | Entrega e critério de saída |
|---|---|
| P2.4A · Viabilidade | A.1 coletar frequência de reuso sem conteúdo pessoal. A.2 comparar fluxo incremental, retenção temporária e v4. A.3 medir relatório simples, agrupado, etiquetas e imagens com fonte lenta. A.4 medir 1, 4 e 16 consumidores, inclusive chaves distintas e disco frio/quente. A.5 decidir por cenário com custo total, primeira página, p50/p95, pico de memória, E/S, consultas evitadas e ocupação. |
| P2.4B · Contratos e cache local | B.1 política de elegibilidade. B.2 chave tipada e autorização. B.3 aquisição e descarte. B.4 geração única, cancelamento e invalidação. B.5 cotas e testes determinísticos com relógio controlado. Iniciar isolado por usuário e processo. |
| P2.4C · Persistência condicional | C.1 comparar diretório e catálogo SQLite. C.2 testar BLOB e arquivo externo. C.3 publicar e recuperar gerações. C.4 medir contenção, expiração e limpeza. C.5 decidir pela distribuição como extensão opcional após auditoria de dependências. Pular esta etapa se não houver reuso entre sessões que justifique gravar. |
| P2.4D · Integrações | D.1 API fluente do host e Code First. D.2 Canvas e reabertura. D.3 Viewer, navegação e atualização explícita. D.4 Designer com rascunhos privados invalidados ao editar. D.5 PDF, impressão e exportações compatíveis com páginas, com política por arquivo. |
| P2.4E · Robustez | E.1 isolamento entre empresas, usuários e idiomas. E.2 expiração e revogação durante a execução. E.3 disco cheio, corrupção e reinício. E.4 cancelamento e testes de carga. E.5 métricas de acertos, recusas, falhas e bytes sem parâmetros ou identificadores sensíveis. |
| P2.4F · Aceite | F.1 exemplos de fechamento, reimpressão e uso único. F.2 equivalência de conteúdo e navegação nos três modos. F.3 navegador em inglês e pt-BR e comparação de saídas. F.4 consumidores independentes e regressão do Minimal. F.5 documentação, limites, resultados reproduzíveis e decisão de distribuição. |

**Critérios propostos para avançar.** Nenhum vazamento ou acerto após revogação. Um produtor por chave válida no escopo suportado. Nenhuma nova consulta à fonte de registros em um acerto, exceto verificações explícitas de revisão e autorização. Mesma sequência de páginas, valores, links e diagnósticos. Preservar o caminho desativado. Como metas iniciais, reduzir em pelo menos 20% o custo acumulado da carga representativa repetida e limitar a regressão no p95 da primeira página em uma ausência a 5% frente ao mesmo modo de execução. Aprovar os limiares antes de medir. Se só a retenção local compensar, entregar B e D–F sem C. Se nenhuma estratégia compensar, manter o comportamento atual e priorizar P3.3C.
