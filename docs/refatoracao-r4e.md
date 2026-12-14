# R4E · Área de trabalho do Designer

A [pasta da área de trabalho](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace) reúne a integração do Designer com os painéis, a área central, a barra de status e as preferências. Doze arquivos de produção e dois de testes mudaram de pasta sem alterações de conteúdo.

## Responsabilidades

| Arquivos | Responsabilidade |
|---|---|
| [ReportDesigner.Workspace.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/ReportDesigner.Workspace.cs) | Observar o espaço disponível, aplicar preferências, alternar painéis e controlar o ajuste do zoom. |
| [ReportDesigner.Mobile.cs](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/ReportDesigner.Mobile.cs) | Coordenar a navegação móvel, o painel temporário e o zoom manual. |
| [LeftPanel](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/LeftPanel.razor) e [RightPanel](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/RightPanel.razor) | Apresentar ferramentas, dados, propriedades e estrutura. |
| [CanvasRegion](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/CanvasRegion.razor) | Compor a região central e as réguas. O desenho das bandas continua no componente BandCanvas. |
| [StatusBar](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/StatusBar.razor) | Exibir medidas, zoom e estado do documento. |

Os componentes continuam em `Reporting.Designer.Blazor.Components`. Os métodos invocados pelo JavaScript permanecem na mesma classe parcial `ReportDesigner`. Os caminhos de recursos em `wwwroot` foram preservados.

## Preferências e validação

O estado recolhido dos painéis no desktop usa as preferências da área de trabalho. A aplicação pode fornecer um [IDesignerPreferencesStore](../src/Blazor/Reporting.Designer.Blazor/Features/Workspace/IDesignerPreferencesStore.cs). Na ausência desse serviço, o Designer recorre ao navegador. As larguras dos painéis são salvas separadamente pelo [controle dos divisores](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer/workspace/splitters.js), com a chave de preferências da instância. Abrir um painel temporário em uma tela estreita preserva a configuração do desktop.

Execute `dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release`. Os [dois casos de regressão](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Workspace/WorkspacePanelTests.cs) passaram antes e depois da movimentação e verificam cada lado, a preferência do host e o conteúdo salvo do documento. A suíte do Designer passou com 732 testes. As 580 entradas do XML de documentação e as regras de CSS dos dois painéis coincidiram com a referência após normalizar os identificadores de escopo do CSS.

No Edge, o exemplo Blazor Server passou em inglês e pt-BR. Para reproduzir, use a largura do componente, pois a barra lateral do exemplo ocupa 260 px nas janelas maiores.

1. Com 1320 px, arraste o divisor esquerdo e ajuste o direito com o teclado. Alterne entre os temas claro e escuro. Recolha o painel direito e recarregue. Confira o estado recolhido e as duas larguras ao reabrir o painel.
2. Com 820 px, abra o painel de propriedades. Reduza para 393 px e confira se o painel temporário fecha. Abra e feche as quatro opções da navegação móvel.
3. Selecione 125% de zoom. Simule a orientação horizontal com 852 px de largura e menos de 480 px de altura. Volte ao desktop e confira o zoom na barra de status.

A validação móvel usou redimensionamento do navegador, sem dispositivo físico.
