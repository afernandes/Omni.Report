# R4K · Revisão final do Designer

[Inventário por projeto](inventario-arquitetural-r4k.md) · [Plano original](auditoria-arquitetural-r0.md) · [Roadmap](../ROADMAP.md)

## Responsabilidades

O [componente raiz](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.cs) passou de 492 para 155 linhas nesta etapa. Ele expõe a configuração do host, inicializa as sessões, acompanha seleção e troca de documento e coordena renderização, foco e descarte. O [Razor principal](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor) continua compondo a tela. A organização por arquivos parciais mantém o estado compartilhado da mesma instância. A contagem dos arquivos parciais em conjunto caiu de 3.369 linhas na R0 para 2.613 na R4K.

| Área | Responsabilidade após a revisão |
|---|---|
| [Página](../src/Blazor/Reporting.Designer.Blazor/Features/PageSetup) | Papel, orientação, margens, colunas, etiquetas, edição da marca-d’água e aplicação das configurações. |
| [Bandas](../src/Blazor/Reporting.Designer.Blazor/Features/Bands) | Propriedades da banda e campo ou expressão de agrupamento. |
| [Navegação](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/Navigation) | Barra superior, barra de ferramentas, listas suspensas e coordenação dos menus. |
| [Ajuda](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/Help) | Lista de atalhos, versão do produto e runtime em componentes com CSS isolado. |
| [Componentes compartilhados](../src/Blazor/Reporting.Designer.Blazor/Components) | Modal e classes base de edição e localização, usados por diferentes funcionalidades. |
| [Seleção](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/SelectionCommands.cs) | Alternar bloqueio e visibilidade com uma entrada de histórico por ação. |
| [Dados](../src/Blazor/Reporting.Designer.Blazor/Features/Data/ReportDesigner.Data.cs) e [expressões](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Editor/ReportDesigner.ExpressionEditing.cs) | Abertura dos editores, dados da sessão e confirmação de alterações. |

A exportação da definição RDL fica junto das operações de saída, preservando seu caminho pelo serializador. A barra de status e o tema ficam na área de trabalho. Os arquivos mudaram de pasta mantendo os namespaces existentes. A versão e o runtime passaram a ser propriedades privadas do componente Sobre.

## Arquivos extensos e prioridades

O levantamento considera o projeto Reporting.Designer.Blazor. A prioridade leva em conta o risco e as responsabilidades que mudam juntas. As ações abaixo ficam para incrementos próprios.

| Prioridade | Arquivo | Linhas | Ação recomendada |
|---|---|---:|---|
| Alta | [ElementViewModel.cs](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs) | 945 | Separar a projeção entre modelo e facetas e proteger clonagem, histórico e serialização. |
| Alta | [DataSourceEditorDialog.razor.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor.cs) | 584 | Isolar descoberta de esquema, teste de conexão e consulta de amostra. Cobrir cancelamento e troca de fonte. |
| Alta | [DataSourceEditorDialog.razor](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor) | 534 | Extrair as seções por provedor mantendo um rascunho único no diálogo. |
| Média | [BandCanvas.razor.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor.cs) | 539 | Separar a representação visual por família de elemento e preservar o ciclo de vida dos gestos. |
| Média | [monaco-host.js](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/monaco-host.js) | 645 | Isolar inicialização e descarte do editor. Reproduzir o fechamento rápido antes de mudar o ciclo de vida. |
| Média | [ReportDesigner.razor.css](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.css) | 735 | Migrar regras para o componente proprietário, conferindo escopo e especificidade. |
| Média | [layout.css](../src/Blazor/Reporting.Designer.Blazor/wwwroot/css/layout.css) | 808 | Separar regras por região e validar a ordem da cascata no modo móvel. |
| Média | [overlays.css](../src/Blazor/Reporting.Designer.Blazor/wwwroot/css/overlays.css) | 540 | Distinguir regras de diálogos e menus e conferir sobreposição e foco. |

A triagem também encontrou dez membros no Designer. Entre eles, vale priorizar `ParameterUsage.Find` e `TestEditedExpressionAsync` pelo risco para referências e testes por registro. A quantidade de decisões em `IconCatalog.GetPath` reflete o catálogo de ícones. Não justifica, por si só, um tipo por ícone.

## Validação local

- Build Release do Designer sem erros ou avisos e 745 testes aprovados. Os [três casos novos](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Bands/BandDialogTests.cs) cobrem aplicar e cancelar o agrupamento e solicitar a expressão de altura sem alterar o valor original.
- No Edge em inglês e pt-BR, abrir **01 · Vendas**, mudar para paisagem, criar a marca-d’água de texto `R4K REVIEW`, aplicar e reabrir. Alternar CanGrow na banda de detalhe, verificar a alteração ao reabrir e restaurar o valor inicial. Agrupar por `Fields.Produto`, reabrir o diálogo e verificar a expressão. Confirmar a presença do texto da marca no SVG da prévia e voltar ao layout. Os fluxos passaram antes e depois da reorganização.
- No build final, abrir os atalhos e o diálogo Sobre. Verificar o selo externo, arrastar e soltar, menus e histórico da Estrutura. No painel de 300 px, validar favoritos, ordenação, fx e alinhamento de seleção múltipla. Verificar também pesquisa de campos, parâmetros e variáveis.
- No **28 · Order scripts**, validar o código e testar três registros. Retornos observados em ambos os idiomas foram `Ready`, `Partial` e `Backorder`. Uma primeira execução excedeu o tempo de espera pelo resultado. O servidor também registrou dois avisos de inicialização do Monaco durante os testes de abertura e fechamento rápido. A repetição aguardando a montagem do editor passou. A causa dos avisos permanece em investigação.
- O inventário cobre a solução. A compilação e os testes desta etapa se concentraram no Designer Blazor e no aplicativo de exemplo. A validação da marca no navegador usou texto, sem ensaio de impressão física.
