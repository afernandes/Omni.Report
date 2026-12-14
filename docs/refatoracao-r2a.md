# R2A · Sessão de prévia do Designer

[Roadmap](../ROADMAP.md) · [Auditoria inicial](auditoria-arquitetural-r0.md) · [Lote anterior](refatoracao-r1.md)

## Responsabilidades

Cada `ReportDesigner` cria uma [PreviewSession](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/PreviewSession.cs) no seu próprio ciclo de vida. Não há novo registro de serviço no host. A sessão é interna e executa no contexto de sincronização do componente Blazor.

A sessão controla a solicitação ativa, a espera pelos parâmetros, o documento preparado, as páginas sob demanda, os diagnósticos, o zoom e a densidade de tela. O [componente](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/ReportDesigner.Preview.cs) continua responsável por conversar com o editor e o navegador, validar os parâmetros e montar os dados para a paginação. Os valores lembrados continuam associados ao documento da respectiva aba.

## Garantias

1. A solicitação passa a ser rastreada antes da sincronização do editor de código. O cancelamento também alcança as consultas de opções dos parâmetros, a leitura da densidade da tela e a preparação do documento.
2. Uma nova solicitação encerra a espera anterior. O diálogo é identificado pelo token da solicitação. Uma confirmação antiga não pode atualizar o cache de outra aba.
3. A publicação exige a mesma solicitação, a mesma aba e o mesmo modelo de relatório. Se o provedor ignorar o cancelamento, a sessão descarta um documento entregue tarde e ignora erros da solicitação superada. Falhas da solicitação atual, inclusive tempo esgotado na fonte, continuam visíveis.
4. O documento anterior permanece disponível durante a atualização. Cancelar o diálogo ou falhar ao atualizar não autoriza o menu a exportar o resultado antigo. Uma troca bem-sucedida libera o documento anterior.
5. Esc durante a leitura na área de layout, troca de aba, substituição do relatório e descarte do componente invalidam o trabalho pendente. Cada solicitação libera sua própria fonte de cancelamento ao terminar.

## Validação

A suíte `Reporting.Designer.Blazor.Tests` passou em Release com 642 testes, sem falhas nem testes ignorados.

- [PreviewSessionTests](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Preview/PreviewSessionTests.cs) controla a ordem de conclusão sem atrasos artificiais. Cobre dois Designers, diálogos concorrentes, resposta ou erro antigo, descarte, substituição e tempo esgotado.
- [PreviewDocumentIsolationTests](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Preview/PreviewDocumentIsolationTests.cs) aciona a guia de prévia no bUnit com uma fonte bloqueada e verifica interrupção por Esc, troca de aba e substituição na mesma aba.
- [PreviewHiDpiTests](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Preview/PreviewHiDpiTests.cs) cobre a espera da densidade de tela. [ExportConsistencyTests](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Output/ExportConsistencyTests.cs) protege a identidade do documento de saída.

No Edge com Playwright, abrir o exemplo 01 em duas abas do navegador no mesmo contexto. Deixar a segunda aguardando parâmetros. Na primeira, cancelar, executar, reabrir os parâmetros, cancelar a atualização e conferir a prévia SVG. Voltar ao layout e abrir a prévia novamente com os valores lembrados. Confirmar o diálogo da segunda aba e trocar a primeira para o exemplo 02. A segunda deve manter o SVG do exemplo 01. O fluxo passou sem erros de console. A interrupção durante uma leitura bloqueada foi verificada nos testes controlados.

## Próxima proposta

A [R2B](refatoracao-r2b.md) separou a abertura, o salvamento e a coordenação de abas. Também corrigiu a ordem de cancelamento de leituras antes de liberar a espera pelo diálogo de parâmetros. Comandos, alinhamento e adaptadores de saída continuam reservados aos incrementos seguintes.
