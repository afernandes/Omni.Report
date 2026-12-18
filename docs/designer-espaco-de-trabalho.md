# Trabalhar com o Designer

Este guia acompanha a implementação do [plano de evolução](plano-evolucao-designer.md). A aplicação de demonstração está em [Reporting.Samples.BlazorServer](../samples/Reporting.Samples.BlazorServer). Abra a rota `/designer` no host interativo.

## Criar uma matriz a partir de uma fonte

1. Abra o exemplo de vendas por loja. Confira os nomes dos campos em **Dados**.
2. Escolha **Novo** e o modelo **Matriz**. Selecione a fonte de vendas e os campos de loja, mês e receita.
3. Use loja nas linhas e mês nas colunas. Escolha receita como medida e soma como agregação. Para contar registros, selecione contagem.
4. Ajuste papel, orientação e cor. Confira a prévia antes de criar. Volte para corrigir a configuração ou cancele para manter o documento original.
5. Crie o relatório. A nova guia contém um Tablix editável. Selecione-o para alterar agrupamentos, subtotais e medidas na barra contextual. Compare os totais com a fonte na prévia.

O assistente também oferece relatório em branco, tabular, agrupado, etiquetas, mestre/detalhe, térmico de 80 mm e fatura. A galeria usa as fontes disponíveis no host e no documento. Para mestre/detalhe, declare a relação entre as chaves das duas fontes. No exemplo de lojas, a relação `StoreSales` deve mostrar duas vendas para Central, uma para North e nenhuma para West. Em etiquetas, confirme altura, colunas e espaçamento antes de posicionar os componentes.

## Organizar o espaço

- Mude entre **Layout**, **Código** e **Prévia**. A tela acompanha o tamanho do contêiner, inclusive quando o Designer ocupa apenas parte da janela. Abaixo de 1024 px, abra um painel por vez sobre a área de desenho. Com menos de 750 px de largura, o botão **Menu** reúne Arquivo, Editar, Exibir, Organizar, Relatório e Ajuda. Abra um grupo e role a lista para acessar os últimos comandos. A lupa continua disponível mesmo quando o texto de busca não cabe.
- Com o foco na barra, use as setas para navegar entre grupos e ações. **Home** e **End** vão ao primeiro e ao último item. **Enter** ou **Espaço** acionam a opção. **Esc** fecha o grupo e devolve o foco. No modo compacto, pressione **Esc** novamente para fechar o menu.
- Arraste os divisores ou foque um deles e use as setas. Use as preferências para controlar grade, distância, guias, tolerância, réguas, margens, limites, elementos ocultos, unidade e precisão. Restaure os padrões para recuperar a configuração inicial.
- Use o ajuste à largura, à página ou à seleção. Ctrl + roda amplia no cursor. Com zoom manual, o papel pode exigir rolagem interna. Essas alterações de visualização preservam as dimensões físicas do relatório.
- Em **Estrutura**, pesquise um trecho do conteúdo, selecione o resultado e confira o destaque no desenho. F2 renomeia o componente na árvore e abre o editor no desenho. Alt + ↑/↓ altera a ordem. Alt + Shift + ↑/↓ transfere para outra banda compatível. A edição do nome atualiza referências reconhecidas pelo Designer.
- Use Ctrl + clique para selecionar vários itens. A barra de formatação mostra ações compatíveis. Valores diferentes aparecem como mistos. Aplique, por exemplo, negrito e use Ctrl + Z para restaurar os valores individuais. Um item bloqueado protege a operação em lote. Para substituir um valor calculado, edite a expressão pelo **fx**.
- Na guia **Propriedades**, passe o mouse sobre o nome para consultar a origem do valor. Clique na estrela para marcar ou remover uma favorita. Use a lista abaixo da busca para filtrar e o botão **A–Z** para alternar entre a ordem alfabética e as categorias. Confira o escopo antes de redefinir uma categoria.

| Atalho | Ação no Designer |
|---|---|
| Ctrl + K | Abrir a paleta de comandos |
| Ctrl + S / Ctrl + Shift + S | Salvar / salvar como |
| Ctrl + Shift + L | Alternar tema |
| F8 | Editar expressão |
| F5 | Abrir prévia |
| Esc | Voltar da prévia |

Em campos de edição, os atalhos de texto pertencem ao editor ativo.

## Encontrar problemas e conferir o resultado

Abra **Problemas** pela barra de status. Filtre por gravidade e origem. A análise estática verifica o documento sem consultar dados nem executar scripts. Com o painel aberto, alterações próximas são agrupadas antes da nova análise. A prévia fornece também diagnósticos de preparação. Os avisos de sobreposição são informativos, pois uma composição pode ser intencional.

Escolha uma ocorrência para localizar seu componente, módulo ou configuração, quando a origem estiver disponível. Para um componente fora dos limites, confira o tamanho e confirme a ação de mover para dentro. Desfaça com Ctrl + Z. Use **Histórico** para rever as últimas edições e **Saída** para investigar falhas de geração.

A prévia usa o ReportViewer e o documento preparado pelo Designer. Informe os parâmetros solicitados. Navegue pelas páginas, alterne entre SVG com texto selecionável e PNG e use a busca ou as miniaturas para localizar dados. Ao voltar de uma ocorrência impressa ao componente de origem, a edição afeta todas as repetições desse componente. Atualize os dados para preparar novamente. Os formatos de exportação e a impressão dependem dos serviços do host.

## Gerar a mesma definição no Code First

O gerador usa o esquema. Registre os dados de execução com o mesmo nome antes de preparar o documento. O exemplo a seguir gera a definição e enumera os diagnósticos estáticos.

```csharp
using Reporting.Authoring;
using Reporting.Data;
using Reporting.Layout.Analysis;
using Reporting.Paper;

var orders = new DataSourceDefinition("Orders", Fields: new([
    new("Store"), new("Month"), new("Amount", typeof(decimal))
]));

var blueprint = new ReportBlueprint(
    "Monthly sales", ReportTemplate.Matrix, PageSetup.A4Portrait,
    Source: "Orders", Fields: ["Store", "Month", "Amount"],
    Group: "Store", Column: "Month", Total: "Amount");

var report = blueprint.Build([orders]);
foreach (var issue in new ReportAnalyzer().Analyze(report))
{
    Console.WriteLine($"{issue.Code} {issue.Property} {issue.Message}");
}
```

Consulte [ReportBlueprintTests](../tests/Blazor/Reporting.Designer.Blazor.Tests/ReportBlueprintTests.cs) para os oito modelos, os esquemas mestre/detalhe, a configuração de etiquetas, a reabertura em REPX e REPJSON e a geração de PDF.

## Integrar ao host

Use uma chave estável por espaço de trabalho, por exemplo `<ReportDesigner PreferencesKey="orders" />`. O armazenamento local pertence ao perfil do navegador. Em máquinas compartilhadas, forneça uma chave isolada e implemente `IDesignerPreferencesStore` para associar as preferências ao usuário autenticado. As larguras dos divisores ficam no navegador. As preferências ficam fora do REPX e do REPJSON.

Sem `IReportStorage`, salvar baixa o arquivo. Com o serviço registrado, a biblioteca lista e abre documentos do host. Implemente autorização de leitura e gravação por usuário. Trate o nome como chave lógica. Quando `createOnly` for verdadeiro, rejeite colisões atomicamente. Salvar como cria uma nova entrada. Baixar uma cópia permite obter o arquivo localmente sem trocar a associação. Uma falha ao salvar mantém a indicação de alterações pendentes.

As extensões são escolhidas pela aplicação. O arquivo do relatório não registra tipos executáveis. O exemplo [DeliveryWindowEditorExtensions](../samples/Reporting.Samples.PropertyEditors/DeliveryWindowEditorExtensions.cs) reúne os registros. Para experimentá-lo, referencie o projeto de exemplo e chame uma vez na configuração do host.

```csharp
using Reporting.Samples.PropertyEditors;

builder.Services.AddDeliveryWindowEditors();
```

| Contrato | Responsabilidade |
|---|---|
| `IDesignerAction` | Fornecer identificador exclusivo, descrição, disponibilidade e operação reversível |
| `IDesignerToolbarProvider` | Selecionar identificadores de comandos aplicáveis à seleção |
| `IDesignerPanel` | Acrescentar uma guia ao painel inferior |
| `IReportResourceProvider` | Oferecer fontes e cores da organização |
| `IReportTemplateProvider` | Adicionar modelos à galeria |
| `IReportWizard` | Criar uma definição com as opções do assistente e o esquema recebido |
| `IReportAnalyzer` | Retornar ocorrências estruturadas e respeitar cancelamento |
| `IReportStorage` | Listar, ler e salvar documentos |
| `IDesignerPreferencesStore` | Ler e persistir preferências por chave |

Consulte o [tutorial de modelos e assistentes externos](plano-p1-4-p3-5-assistente-modelos.md#p35c-na-prática) para registrar os pedidos de Compras e Vendas e reutilizá-los no Code First.

O [comando do selo de vencimento](../samples/Reporting.Samples.PropertyEditors/ExpiryBadgeAction.cs) implementa os dois primeiros contratos. Selecione apenas o selo, alterne a legenda e desfaça. A ação respeita expressões existentes. Serviços que guardam estado de usuário devem ter escopo compatível com a sessão. Reserve registros singleton para serviços sem estado compartilhado de edição.
