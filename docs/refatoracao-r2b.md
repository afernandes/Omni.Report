# R2B · Gerenciamento de documentos e abas

[Roadmap](../ROADMAP.md) · [Sessão de prévia](refatoracao-r2a.md) · [Auditoria inicial](auditoria-arquitetural-r0.md)

## Organização

Cada instância do Designer cria um [DesignerDocumentManager](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/DesignerDocumentManager.cs). A integração do host continua usando `DesignerState`, `IReportStorage`, `OnSaved` e `ResolveSubreportAsync`. Não é preciso registrar o gerenciador na injeção de dependências.

| Unidade | Responsabilidade |
|---|---|
| [DocumentTab](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/DocumentTab.cs) | Manter o modelo, os catálogos, o histórico e os parâmetros do documento. Construir sua definição mesmo com outra aba ativa. |
| [DocumentFiles](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/DocumentFiles.cs) | Interpretar REPX, REPJSON e RDL, normalizar nomes e encaminhar gravações à biblioteca do host ou ao navegador. |
| [DocumentNavigation](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/DocumentNavigation.cs) | Interromper navegações superadas, sincronizar o editor de código e ativar uma aba somente se o pedido continuar válido. |
| [SubreportTabs](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/SubreportTabs.cs) | Reutilizar o filho pelo identificador do catálogo ou pelo elemento proprietário de uma definição embutida. |
| [ReportDesigner.Documents](../src/Blazor/Reporting.Designer.Blazor/Features/Documents/ReportDesigner.Documents.cs) | Integrar eventos Blazor, leitura de arquivo local, download, mensagens traduzidas e registro de falhas. |

## Garantias e decisões

- Uma leitura que termina após a troca de aba não abre o arquivo no documento atual, mesmo que o usuário já tenha voltado à aba original. A aba nova é preparada antes de ser exibida. Se a montagem falhar, a prévia atual continua disponível.
- Ao mudar a aba ativa ou substituir o modelo na mesma aba, o gerenciador invalida a navegação pendente e avisa o Designer para encerrar a sessão de prévia e os editores do documento anterior.
- Salvar captura a definição de origem. Ao terminar, a gravação pode atualizar a aba original em segundo plano. Se o conteúdo mudou durante a operação, o documento continua marcado como alterado. A substituição do modelo remove o vínculo com o arquivo anterior na biblioteca.
- Salvar como usa criação exclusiva na biblioteca. Sem extensão, o nome recebe `.repx`. A opção de baixar uma cópia preserva o nome, o destino e o estado de edição do original. No navegador, o sucesso indica que o pedido de download foi encaminhado. O aplicativo não confirma a gravação no disco do usuário.
- Cancelar o descarte preserva o editor de código e a aba. O Designer mantém pelo menos uma aba aberta. Um assistente de criação herda a fonte de prévia e copia somente os valores de parâmetros declarados pelo novo relatório.
- O descarte da instância solicita cancelamento ao armazenamento. O host pode já ter persistido os dados. A aplicação não tenta reverter uma gravação externa nem enviar uma segunda vez.

## Integração com a prévia

O descarte cancela as leituras antes de liberar o código que aguarda o diálogo de parâmetros. Essa ordem impede que a continuação descarte a fonte de cancelamento antes do uso. O [teste de regressão](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Preview/PreviewSessionTests.cs) observa o estado da espera no momento exato do cancelamento.

## Validação

Executar `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [testes do gerenciador](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Documents/DesignerDocumentManagerTests.cs) controlam os pontos de espera e simulam falhas, operações atrasadas e recusas do editor. Os testes de integração existentes cobrem a biblioteca em memória, os componentes externos, a prévia e os sub-relatórios.

No Edge com Playwright e o exemplo Blazor Server, abrir o exemplo 01, salvar como REPJSON e REPX, reabrir os dois arquivos em abas distintas e executar a prévia. Mudar de aba e conferir o retorno ao layout. Criar um relatório em branco pelo assistente. Cancelar o descarte e depois confirmar. A execução passou de três para quatro abas e retornou a três sem erros no console. O armazenamento de um host externo não foi exercitado no navegador.

## Próximo incremento

A [R2C](refatoracao-r2c.md) centralizou os comandos compartilhados por menus, paleta, atalhos e barra de ferramentas. O gerenciador de documentos permanece responsável pelas decisões sobre arquivos e abas.
