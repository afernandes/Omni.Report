# P1.1 · Editor visual do Tablix

**P1.1A.1, P1.1A.2, P1.1B.1, P1.1B.2, P1.1B.2.1, P1.1B.3, P1.1B.4, P1.1C, P1.1D e P1.1E implementadas.** Base do Omni.Report após o [PR #356](https://github.com/afernandes/Omni.Report/pull/356). A comparação usa documentação oficial dos fornecedores. A análise local inclui inspeção de código e um ensaio em .NET 10 do modelo de edição. Não houve ensaio de usabilidade nos produtos concorrentes.

## Decisão recomendada

Manter o único `TablixElement` dentro da banda, com duas formas de edição. Na tabela, o usuário altera células de cabeçalho e detalhe. Na matriz, altera grupos, medidas e modelos de totais. Os dados é que determinam quantas instâncias aparecem em cada página.

**Primeiro proteger o conteúdo.** Depois habilitar seleção e formatação na própria superfície do Designer. Reutilizar o PropertyGrid, a barra contextual, a guia Dados e o editor de expressões. Reservar o editor ampliado para operações que realmente precisem de mais espaço.

## O que aproveitar de cada concorrente

| Referência e superfície | Comportamento documentado | Decisão para o Omni.Report |
|---|---|---|
| FastReport .NET e Online Designer | No [.NET](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/DataBand/MatrixReports/MatrixSetupStructure.html), o destino do campo arrastado é destacado e os itens da matriz podem ser reordenados. A [tabela](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/DataBand/TableObject/TableObjectJoinedCells.html) permite selecionar células vizinhas e uni-las pelo menu. O [Online Designer](https://www.fast-report.com/public_download/docs/OnlineDesigner/online/en/en-US/Designer/Components/Matrix.html) documenta repetição de cabeçalhos e orientação das medidas. | Destacar o destino antes de soltar o campo e indicar se ele cria um grupo ou medida. Continuar com medidas lado a lado. Avaliar medidas empilhadas separadamente, pois afetam a paginação. |
| DevExpress Web Report Designer | A [tabela](https://docs.devexpress.com/eud/eud-for-devexpress-reports/reporting-for-web/report-designer/use-report-elements/use-tables/manipulate-table-elements) aceita seleção individual e múltipla, seletores nas bordas, redimensionamento e distribuição uniforme. Na [matriz](https://docs.devexpress.com/eud/eud-for-devexpress-reports/reporting-for-web/report-designer/create-reports/cross-tab-reports), propriedades e estilos podem atuar no conjunto ou nas células selecionadas. | Usar como referência principal para edição direta. Mostrar os seletores quando o Tablix estiver ativo, acessíveis sem depender de passar o mouse. |
| Telerik Web Report Designer | O [menu contextual](https://www.telerik.com/products/reporting/documentation/designing-reports/report-designer-tools/web-report-designer/tools/table-context-menu) distingue limpar conteúdo de excluir estrutura. Os comandos disponíveis variam conforme o alvo e os grupos. O movimento de colunas tem restrições próprias para mesclagens e grupos estáticos. | Calcular uma única lista de operações válidas para teclado, toque, barra e menu. Explicar restrições e impedir alterações parciais. |
| Stimulsoft Reports | O [editor de Cross-Tab](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Report_Internals/CrossTable/Cross_Table_Editor/Cross_Tab.html) reúne linhas, colunas, resumos, reordenação, troca de eixos e prévia. Há um [exemplo em banda de dados](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Getting_Started/Cross-Tab_Reports_in_Data_Band.html). | Oferecer configuração ampliada para grupos e medidas, com botões de reordenação e prévia limitada. Manter a relação mestre-detalhe visível. |
| SSRS / Microsoft Report Builder | O [painel de agrupamento](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/grouping-pane-report-builder?view=sql-server-ver17) mostra membros estáticos e dinâmicos. A [inserção](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/insert-or-delete-a-column-report-builder-and-ssrs?view=sql-server-ver15) distingue dentro e fora do grupo. A [mesclagem](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/merge-cells-in-a-data-region-report-builder-and-ssrs?view=sql-server-ver17) respeita limites entre áreas. | Usar como referência para a semântica da matriz e os limites de edição. Expor o escopo na seleção. Oferecer inserção dentro ou fora do grupo apenas quando o modelo conseguir representá-la. |

As referências acima descrevem recursos positivos de cada produto. A ausência de uma funcionalidade na tabela não significa que ela inexista. A documentação do FastReport .NET não comprova que o editor web reproduza todos os gestos do desktop.

## Diagnóstico do Omni.Report antes da P1.1A

| Situação verificada | Impacto para o editor |
|---|---|
| [BandCanvas](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/Features/Canvas/BandCanvas.razor.cs#L489) injeta o HTML representativo de [DesignViz](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/Features/Canvas/DesignViz.cs#L87). A matriz exibe grupos e uma expressão em uma grade ilustrativa. | A seleção precisa derivar da estrutura do documento. Reticências e registros de exemplo não podem virar células gravadas. |
| [FlatTableRowEditor](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/FlatTableRowEditor.razor#L3) já permite adicionar linhas e informar posição e extensão numéricas. [FlatTablixTemplate](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Reporting.Core/Elements/Tablix/FlatTablixTemplate.cs#L28) verifica colisões e limites. | Reutilizar a validação do motor e tornar a operação visual. Testar tanto uma tabela simples quanto um modelo com várias linhas. |
| [TablixPropertySection](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Sections/TablixPropertySection.razor#L47) já oferece grupos, ordenação, medidas e relação mestre. [TablixBuilder](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Reporting.CodeFirst/TablixBuilder.cs#L22) oferece colunas, modelos, grupos e medidas. | Evoluir os editores existentes. Não criar outro controle Matrix nem outra representação persistente para a superfície. |
| [GetMeasureCells](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Reporting.Core/Elements/Tablix/TablixElement.cs#L81) espera medidas contíguas de uma linha sem mesclagem e pode voltar à primeira célula fora desse formato. | Impedir uma edição que leve o motor a ignorar medidas. Ao abrir uma estrutura não representável, preservar os dados e explicar a limitação. |
| [ColumnWidths](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Reporting.Core/Elements/Tablix/TablixElement.cs#L105) usa pesos relativos. O [renderizador](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Reporting.Layout/Internal/Tablix/TablixRenderer.cs#L24) usa altura padrão de 6,5 mm e cor fixa de grade. O [modelo multilinha](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Reporting.Layout/Internal/Tablix/TablixRenderer.FlatTemplate.cs#L32) calcula capacidade de página a partir dessa altura. | Redimensionar colunas é diferente de adicionar altura por linha. Alterar altura exige revisar medição, fragmentação e repetição, além da interface. |

## Defeito reproduzido antes da implementação

O campo de [largura do PropertyGrid](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Sections/TablixPropertySection.razor#L155) chama [SetTablixColumn](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs#L694). O método [SetTablixColumns](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs#L706) cria novos `LabelElement` e `TextBoxElement` em todas as colunas. A projeção intermediária só carrega título, expressão e peso.

O ensaio partiu de uma tabela de duas colunas com uma linha de cabeçalho e uma de detalhe. O cabeçalho azul ocupava duas colunas, o valor usava `C2` e os elementos tinham IDs explícitos. Cada operação começou com uma cópia original. A medição usou `ElementViewModel.FromElement` e `ToElement` sem salvar arquivos ou abrir o navegador.

| Operação | Células após a operação | ColumnSpan | Fundo azul e C2 | IDs originais |
|---|---:|---:|---|---|
| Apenas abrir e ler | 3 | 2 | Preservados | Preservados |
| Alterar o peso da coluna 0 para 2 | 4 | 1 | Perdidos | Substituídos |
| Editar o título | 4 | 1 | Perdidos | Substituídos |
| Editar a expressão da outra coluna | 4 | 1 | Perdidos | Substituídos |
| Acrescentar uma coluna | 6 | 1 | Perdidos | Substituídos |

O resultado é específico do caminho de tabela simples. O caminho [de modelos multilinha](https://github.com/afernandes/Omni.Report/blob/6cd2de5b47bec977e7f522956a3caf6c90ce2182/src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.FlatRows.cs#L31) altera uma célula existente com `with` e deve ser testado separadamente. A reprodução não estabelece perda na mera leitura de um arquivo nem em todas as matrizes.

**Aceite obrigatório da primeira correção.** Ao editar o peso, somente `ColumnWidths` pode mudar. Ao editar texto ou expressão, somente o membro de conteúdo correspondente deve mudar. Ao adicionar uma coluna depois do cabeçalho mesclado, as três células originais continuam intactas e apenas duas células são criadas. Preservar IDs, conteúdo especializado, estilos, regras, expressões, extensões e mesclagens. Se a alteração não for representável, rejeitá-la sem modificar a definição nem o histórico.

## Resultado das etapas A.1 e A.2

Ao repetir o ensaio, as três edições individuais mantiveram as três células. Acrescentar uma coluna produziu cinco células. Em todos os casos, o cabeçalho continuou azul e com duas colunas, o formato permaneceu `C2` e os IDs originais foram preservados. Os testes de integridade também cobrem imagem, remoção de coluna, pesos parciais, mesclagens, medidas e reabertura nos dois formatos nativos.

A [edição de células](designer.md#editar-células-do-tablix) usa a definição de autoria e endereços lógicos. O Designer abre uma área ampliada quando solicitado, inclusive por toque. A grade interativa limita cada eixo a 16.384 posições para proteger a interface contra definições esparsas extremas. Esse limite não muda o contrato dos arquivos. A configuração de grupos continua no Tablix. As etapas B.3 e C acrescentaram mesclagens e regras de precedência de bordas.

## Resultado das etapas B.1 e B.2

O [guia de edição estrutural](designer.md#inserir-ou-excluir-linhas-e-colunas) descreve os comandos. As transformações usam `FlatTablixEditor` no Core. A interface respeita os blocos de cabeçalho e detalhe, protege a última coluna e o último detalhe e ajusta mesclagens existentes. O arraste mostra a alteração no navegador e envia uma única mudança ao soltar. A largura mínima de interação é de 5 mm por vizinha. O Code First aceita pesos também em modelos multilinha.

## Resultado das etapas B.2.1 e B.3

O editor ampliado identifica a fonte, o cabeçalho e o bloco repetido por registro. O diagnóstico `TABLE004` alerta sobre repetição acidental no detalhe. A [mesclagem de células](designer.md#mesclar-e-desmesclar-células) usa o mesmo plano de validação no Designer e no Code First. A escolha explícita protege conteúdos conflitantes. A desmesclagem cria células vazias e o histórico restaura as originais.

No exemplo 21, a prévia após desmesclar e mesclar A3:A4 mostrou os cinco pedidos em quatro páginas. Os testes cobrem reabertura nos dois formatos nativos, avaliação por registro, PDF e XLSX.

## Resultado da etapa B.4

A [altura das linhas](designer.md#altura-das-linhas) é configurável por arraste, teclado, campo numérico e Code First. A paginação considera a soma das alturas reais e o crescimento do texto por registro, inclusive em mesclagens verticais. O exemplo 21 usa quatro linhas com alturas alternadas de 7 e 6 mm. Uma linha física maior que a página é limitada ao espaço útil. A divisão do texto de uma única linha entre páginas fica fora desta etapa.

## Resultado da etapa C

O [guia de formatação](designer.md#formatar-células-do-tablix) descreve a edição individual e em grupo, as regras de bordas e o uso de `StyleCell` e `BindCell`. As expressões consultam o registro da tabela ou o agregado de cada medida da matriz. A geometria de texto e a geometria original da célula são preservadas separadamente para que o recuo não desloque a coluna no XLSX.

No exemplo 21, a validação no navegador incluiu seleção de B3:C3, negrito, remoção de borda de B3, visualização em SVG e exportação de PDF e XLSX. O segundo pedido recebe uma cor diferente por expressão. A validação automatizada inclui bordas invisíveis, espessura zero, empate, células mescladas entre páginas e alinhamento de valores monetários nas matrizes.

## Resultado da etapa D

O [editor de dados da matriz](designer.md#configurar-os-dados-da-matriz) utiliza o mesmo Tablix do Code First.

- **D.1** — Fonte, campos, linhas, colunas e valores em um rascunho com aplicação atômica. A conversão de tabela exige confirmação.
- **D.2** — Grupos aninhados com expressão e direção de ordenação por nível.
- **D.3** — Soma, contagem, formato, ordem das medidas, subtotais e totais por eixo com rótulos.
- **D.4** — Amostra explícita e cancelável, limitada aos primeiros 50 registros. Os totais são parciais.
- **D.5** — Relação existente compatível com o detalhe, seleção do registro mestre para a amostra e aviso de repetição do consolidado.

No Edge, o exemplo 20 confirmou a ordenação, a contagem de quatro registros, a soma de R$ 88,00 no Viewer e o desfazer. O exemplo 21 confirmou a proteção da conversão. O exemplo 23 confirmou o filtro por loja, a ausência de vendas, o mestre inexistente e o consolidado. A janela também foi verificada em 393 × 852 px.

## Resultado da etapa E

O [guia de produtividade](designer.md#arrastar-campos-e-copiar-intervalos-no-tablix) mostra o fluxo completo no exemplo 21 e a API `CopyRange`.

- **E.1** — Arraste de campos da guia Dados para células, grupos e medidas. O editor da matriz também aceita arraste da sua própria lista.
- **E.2** — Destaque do destino compatível e proteção contra criação de componentes na banda sob a grade.
- **E.3** — Cópia interna de retângulos em tabelas simples com validação de limites e mesclagens no Core, novos identificadores e histórico atômico.
- **E.4** — Menu contextual da seleção com edição, propriedades e comandos estruturais validados.
- **E.5** — Navegação e seleção por teclado, listas para inserção sem arraste e acesso às ações por toque.

## Interação proposta

- **Tabela inteira.** A moldura e o seletor de canto selecionam o Tablix para mover e redimensionar na banda. Ao ativá-lo, os seletores de linha e coluna ficam fora da área de conteúdo e não deslocam os controles vizinhos.
- **Célula.** Um clique no corpo seleciona a âncora. Duplo clique ou F2 edita o conteúdo compatível. Enter confirma a edição de uma linha. Esc cancela a edição e outro Esc retorna ao Tablix. Quando o editor tem foco, atalhos do canvas não capturam teclas de entrada.
- **Intervalo.** Arrastar ou usar Shift com setas estende a seleção. Seletores laterais escolhem linhas ou colunas. Ctrl com clique alterna células para formatação. Somente um retângulo contíguo válido pode ser mesclado. Ao tocar uma parte de uma mesclagem, incluir toda a âncora.
- **Propriedades.** Mostrar o alvo no painel existente, por exemplo `Tabela › Cabeçalho › A1:B1`. Para seleção múltipla, mostrar propriedades comuns e indicar valores mistos sem gravar o estado misto. Manter pesquisa, favoritos, ordenação e `fx`. Usar `BackgroundColor` e `Border` existentes. As propriedades de conteúdo pertencem ao elemento da célula. A estrutura é alterada por comandos validados.
- **Matriz.** Ao selecionar um valor em uma prévia de vendas por loja e mês, indicar qual medida será alterada e quais repetições serão afetadas. Totais gerados sem modelo próprio não devem criar uma substituição isolada. A edição precisa acontecer no modelo de autoria.
- **Menus e toque.** Delete limpa conteúdo editável. Excluir linha, coluna ou o Tablix inteiro exige o alvo correspondente e um comando explícito. Oferecer as ações por botão visível e Shift+F10. No celular, abrir o editor ampliado em tela cheia e oferecer seleção de intervalo por dois toques. Manter a mesma seleção ao alternar de painel.
- **Acessibilidade.** Seguir a [referência de grade do W3C](https://www.w3.org/WAI/ARIA/apg/patterns/grid/) para foco e navegação. Uma parada de Tab para entrar na grade, setas entre âncoras, nomes acessíveis para os seletores e anúncio de posição e extensão. Não depender só de cor ou do mouse.

### Exemplo de matriz

```text
Tabela › Matriz › Medida: Receita             [Configurar] [⋯]

Linhas     Loja  ›  Produto
Colunas    Ano   ›  Mês
Medidas    Receita (Soma)   Pedidos (Contagem)

┌─────────────────┬──────────────────────┬──────────────────────┐
│                 │ Janeiro              │ Fevereiro            │
│ Loja / Produto  ├───────────┬──────────┼───────────┬──────────┤
│                 │ Receita   │ Pedidos  │ Receita   │ Pedidos  │
├─────────────────┼───────────┼──────────┼───────────┼──────────┤
│ Loja A / Café   │    120,00 │        4 │     90,00 │        3 │
└─────────────────┴───────────┴──────────┴───────────┴──────────┘
```

Os dados são ilustrativos. Ao formatar Receita como moeda, janeiro e fevereiro refletem a mudança. Pedidos conserva o formato inteiro. Se a matriz está vinculada à loja da banda mestre, a prévia deve respeitar essa relação. Alternar os eixos não pode alterar o vínculo ou a agregação das medidas.

## Sequência de entregas

| Incremento | Escopo e verificação mínima |
|---|---|
| **P1.1A.1 · Integridade** | Transformar os quatro casos reproduzidos em testes de regressão. Alterar o modelo por operações específicas, sem reconstrução destrutiva. Exercitar tipos de conteúdo não textuais, desfazer e refazer, salvar e reabrir em `.omnireport` e `.omnireport.json`. |
| **P1.1A.2 · Seleção** | Projetar as posições lógicas, âncoras e intervalos a partir do modelo, sem usar os índices do HTML como identidade. Interagir com a grade e o PropertyGrid por mouse, teclado e toque. Selecionar e cancelar não modificam o documento. |
| **P1.1B · Estrutura** | Inserir, excluir, distribuir, redimensionar e mesclar. Um arraste de divisão interna preserva a largura total e respeita a largura mínima. Bloquear mesclagem que cruze cabeçalho e detalhe, grupos incompatíveis ou o corpo dinâmico de medidas. Se houver outro conteúdo, pedir resolução explícita antes de unir. Validar altura por linha e quebras de página antes de habilitar a alça vertical. |
| **P1.1C · Aparência** | Definir a precedência de bordas compartilhadas e da grade padrão. Respeitar estilos e expressões por célula, inclusive largura zero e ausência de linha. Validar que nenhuma divisória atravessa uma mesclagem. |
| **P1.1D · Dados** | Editor de eixos, grupos aninhados, ordenação, subtotais, medidas e agregações. Prévia limitada e cancelável, sem consultar fonte real só por selecionar o controle. Testar consolidado e por mestre. |
| **P1.1E · Produtividade** | Arrastar campos com indicação de destino, oferecer alternativa por teclado, copiar e colar intervalos, validar comandos contextuais, atalhos e toque. Colar conteúdo cria IDs próprios. Verificar colisões antes da alteração. |

### Limites arquiteturais e testes

1. Concentrar as regras de validade da estrutura junto ao modelo do Tablix. Operações que alteram a definição devem produzir um resultado válido ou um diagnóstico. Usar a mesma regra no Designer e no Code First. Não duplicar o paginador no navegador.
2. Isolar seleção, foco, zoom e rascunho na sessão do Designer. Reutilizar os comandos de histórico. Uma operação composta corresponde a um único desfazer. A identificação temporária da seleção não integra os arquivos salvos.
3. Separar a camada interativa do HTML ilustrativo do canvas. Manter renderização leve para controles inativos e não expandir todos os registros ou todas as posições de um `RowSpan` arbitrário. Conteúdo externo sem editor registrado deve ser preservado.
4. Repetir os casos com escalas de 75%, 100% e 150%, painéis de 280 e 320 px, tela de 393 × 852 px, temas claro e escuro e idiomas inglês e pt-BR. Incluir bordas de banda, rolagem e seleção próxima a células mescladas.
5. Conferir o resultado no Viewer, PDF e XLSX. Incluir matriz larga, quebra vertical, cabeçalho repetido e duas medidas em matrizes consolidadas e por mestre. Para RDL, verificar equivalência no subconjunto compatível e exigir diagnóstico quando houver perda. Aproveitar a [suíte de fidelidade](fidelidade-visual-p0-2.md) para as referências visuais.

**Próxima etapa proposta.** P1.2, com foco no ReportViewer. A publicação de pacotes continua sujeita a aprovação separada.
