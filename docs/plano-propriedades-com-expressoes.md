# Propriedades com expressões no OmniReport

## Decisão de autoria

Cada propriedade do relatório tem uma identidade em inglês, um tipo e uma regra de avaliação. O Designer oferece valor literal ou expressão pelo mesmo campo e o Code First escreve a mesma definição. A fase de avaliação determina quais dados estão disponíveis. O tipo de editor visual não determina se a propriedade aceita expressão.

O OmniReport está em desenvolvimento, antes da primeira versão pública. APIs, modelo e formatos próprios podem mudar de forma incompatível. Cada incremento atualiza em conjunto os consumidores do repositório, os relatórios de exemplo, os arquivos de teste e a documentação. Os arquivos incluídos no projeto devem abrir diretamente com o contrato daquele incremento.

### Auditoria inicial de nomes e comportamento

| Conceito | Situação no checkout | Contrato proposto |
|---|---|---|
| Cor de fundo | O rótulo da propriedade de estilo no Designer é `Background color`. O modelo usa `Style.BackColor`, o fluente usa `.Background(color)`, o REPX grava `BackColor`, o REPJSON grava `backColor` e o RDL usa `BackgroundColor`. | Usar o identificador público **BackgroundColor** em todos os proprietários, por exemplo `Style.BackgroundColor`, e o mesmo nome no método fluente. Rótulos **Background color** e **Cor de fundo**. Aplicar a mesma convenção à cor final do gradiente. |
| Preenchimento de forma | Retângulo e elipse têm `FillColor`; a barra de dados também tem preenchimento do indicador. | Preservar `FillColor` para o interior da forma ou da barra. No canto de uma elipse, por exemplo, o fundo da caixa pode aparecer e o preenchimento da elipse não. |
| Visibilidade | `Visible` e `VisibleExpression` estão no modelo. O Designer exibe também `Visible when`. No fluente, `VisibleWhen` atua na banda e `VisibleIf` no elemento pendente. A falha de paginação do detalhe principal foi corrigida conforme a validação abaixo. | Usar **Visible** como propriedade única. Seu valor é um booleano literal ou uma expressão booleana. O proprietário identifica se o alvo é uma banda ou um elemento. Uma expressão que resulte em `false` suprime aquela ocorrência. |
| Geometria | Os elementos possuem `Bounds`. A linha usa `Bounds` e `Direction`; horizontal e vertical passam pelo centro da caixa. O Canvas já desenha de um ponto a outro. | Usar os extremos `X1`, `Y1`, `X2` e `Y2` como representação canônica da linha. A seleção e o layout usam a caixa envolvente, com a mesma interpretação de `X`, `Y`, `Width` e `Height` dos demais elementos posicionáveis. |

[Estilo](../src/Reporting.Core/Styling/Style.cs) · [Elemento base](../src/Reporting.Core/Elements/ReportElement.cs) · [Linha](../src/Reporting.Core/Elements/Shapes/LineElement.cs) · [Banda](../src/Reporting.Core/Bands/IBand.cs) · [Propriedades do Designer](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGridDescriptors.cs) · [Builder](../src/Reporting.CodeFirst/BandContent.cs)

## Atributos, toolbox e contratos de extensão

| Referência | O que aproveitar |
|---|---|
| Telerik Reporting | `ReportItemBase` concentra o que é comum aos itens visuais. A interface `IActionTarget` tem um consumidor concreto nas ações interativas; a própria Telerik marca `IToggleVisibilityTarget` como obsoleta. Para o toolbox web, um identificador de ícone permite ao Blazor usar o recurso SVG do tema. [Item base](https://www.telerik.com/products/reporting/documentation/api/telerik.reporting.reportitembase) · [Contrato de destino de ação](https://www.telerik.com/products/reporting/documentation/api/telerik.reporting.itogglevisibilitytarget) |
| DevExpress Reporting | A declaração de `Visible` descreve o padrão e a categoria. `XRLocalizable` indica que o **valor da propriedade no relatório** pode variar por idioma. A tradução do rótulo do editor é outra responsabilidade. O Designer web tem também um registro de controles. [Visible](https://docs.devexpress.com/XtraReports/DevExpress.XtraReports.UI.XRControl.Visible) · [Localização de relatórios](https://docs.devexpress.com/XtraReports/401573/feature-guide-to-devexpress-reports/globalize-and-localize-reports/localize-reports) · [Registro web](https://docs.devexpress.com/XtraReports/js-DevExpress.Reporting.Designer.Controls.ControlsFactory) |
| FastReport .NET | O código aberto também declara `DefaultValue` e `Category` em `Visible`. O registro `RegisteredObjects.Add` associa tipo, categoria e ícone. O registro explícito é uma boa referência para os módulos que o host do OmniReport escolhe carregar. [Declaração de ComponentBase](https://github.com/FastReports/FastReport/blob/master/FastReport.Base/ComponentBase.cs) · [RegisteredObjects](https://fastreports.github.io/FastReport.Documentation/ClassReference/api/FastReport.Utils.RegisteredObjects.html) |

**Contrato da propriedade.** Reaproveitar a descoberta de membros herdados. O catálogo de autoria reúne a identidade estável do membro, o tipo, a fase de avaliação e o acesso ao valor. Os atributos acrescentam categoria, chave de tradução, descrição, ordem e sugestão de editor. O Designer resolve os rótulos e descrições via Omni Localization. O Code First e os formatos usam a identidade estável. A troca de editor ou idioma mantém o mesmo caminho de expressão. [Descritores atuais](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGridDescriptors.cs)

**Padrão e ação de restaurar.** O inicializador ou a fábrica do modelo define o valor efetivo. Um `DefaultValueAttribute` pode descrevê-lo para ferramentas. O .NET requer a inicialização do membro em código. Cobrir no teste o valor do objeto novo, o valor após restaurar, a construção Code First e a reabertura de um arquivo com a propriedade omitida. Em uma propriedade de estilo que herda do pai, restaurar remove a substituição local e volta a herdar. O tamanho sugerido ao arrastar um controle é uma predefinição do toolbox. [DefaultValueAttribute](https://learn.microsoft.com/en-us/dotnet/api/system.componentmodel.defaultvalueattribute)

**Toolbox e registro.** Usar uma entrada por opção de inserção: identificador, tipo do modelo, chave de ícone, grupo, texto localizado e fábrica de inserção. O registro pode oferecer duas opções para o mesmo tipo. Hoje código de barras e QR Code já criam `BarcodeElement` com configurações distintas. O registro deve ligar cada família aos adaptadores de edição, persistência e layout, conservando a implementação desses comportamentos nos respectivos projetos. [Toolbox atual](../src/Blazor/Reporting.Designer.Blazor/Features/Creation/Toolbox/ToolboxCatalog.cs) · [Mapeamento de código de barras e QR Code](../src/Blazor/Reporting.Designer.Blazor/ViewModels/Facets/BarcodeFacet.cs)

**Primeira prova de paridade.** A linha é diagonal no inicializador do modelo e horizontal no Code First e na leitura do REPX quando a direção é omitida. Ao adotar os extremos, escolher um único padrão semântico e exercitar esses três caminhos. Inserir também os dois tipos de código de barras pelo Designer, salvar e reabrir para verificar que a simbologia escolhida sobrevive. Estes casos verificam o registro e os valores efetivos além da presença de atributos. [Linha](../src/Reporting.Core/Elements/Shapes/LineElement.cs) · [Code First](../src/Reporting.CodeFirst/BandContent.cs) · [Leitor REPX](../src/Reporting.Serialization/Internal/RepxReader.cs)

## Propriedades por família

| Proprietário | Contrato prioritário e recomendação |
|---|---|
| Controle visual | Reaproveitar `ReportElement.Visible`, identidade, nome, geometria e estilo. Compor contratos de aparência, interação e conteúdo onde o componente os utiliza. A visibilidade de um contêiner abrange seus filhos. |
| Banda visual | `Visible`, `Height`, `BackgroundColor` e `Border`. Cobrir os membros existentes de crescimento, encolhimento, quebra, repetição e manutenção de grupos no tipo que os possui. A origem e a largura da faixa seguem o fluxo, a coluna ou a etiqueta. Cabeçalho e rodapé de grupo podem ter fundos distintos. |
| Página | Acrescentar `BackgroundColor`. Expor papel, orientação, margens, colunas, espaçamento, etiquetas e marca-d’água existentes pela mesma infraestrutura. Distinguir o tamanho físico da folha da área útil calculada. |
| Texto, imagem, formas e linha | Texto, formato, fonte, alinhamento e quebra de linha; imagem, dimensionamento e proporção; interior, contorno e raio das formas; extremos e traço da linha. Compartilhar o contrato de traço onde o significado coincide. |
| Table, Tablix e visualizações | Expressões no contexto da linha, grupo, célula, medida, série ou indicador correspondente. Tornar a aparência de célula configurável inclusive quando não há texto. Uma matriz dentro de um detalhe tem seu próprio índice de linha. |
| Relatório, dados e estrutura | Nomes, identificadores públicos, referências, fontes, relações, agrupamentos, parâmetros e coleções participam do contrato tipado. Coleções admitem expressão para o conjunto e para seus membros; a autoria oferece construtores e seletores compatíveis com o tipo. A autorização de recursos e de scripts continua pertencendo ao host e se aplica à definição efetivamente resolvida. |

### Geometria da linha

Resolver os dois extremos e calcular a caixa envolvente. O Designer e o Code First aplicam deslocamentos e redimensionamentos aos pontos, mantendo o sentido do traço. Uma edição gráfica que atingiria uma coordenada vinculada deve identificar a fórmula e permitir que o autor a edite ou a substitua explicitamente. Atualizar os exemplos a partir dos extremos efetivamente desenhados. Linhas horizontais, verticais, diagonais nos dois sentidos, coordenadas iguais e inversão de extremos são casos de teste.

## Fluxo de avaliação

```mermaid
flowchart LR
    D[Designer e editor fx] --> M[Definição tipada]
    C[Code First] --> M
    M <--> S[REPX e REPJSON]
    M --> E[Resolver estrutura e referências]
    E --> P[Preparar página e fonte]
    P --> I[Resolver registro e instância visual]
    I --> L[Medir e paginar]
    L --> A[Aplicar aparência e emitir]
    A --> O[Viewer e exportadores]
```

| Fase | Exemplos | Regra |
|---|---|---|
| Preparação | Identidade pública, tipo de componente, lista de filhos, fonte e relações | Resolver com parâmetros e dados disponíveis nessa fase, antes de abrir fontes ou indexar referências. Separar a identidade interna estável do nó no editor do identificador público calculado. Validar tipos, unicidade, referências, autorização e ciclos antes do uso. |
| Configuração da página | Papel, margens, orientação, colunas e medidas de etiqueta | Resolver antes de calcular a área imprimível. Por exemplo, `Parameters.Landscape` pode orientar a folha. Um campo da próxima linha ainda não existe nessa fase. Validar área útil, limites e combinações após resolver. |
| Instância e medição | `Visible`, texto, dimensão, fonte, espaçamento interno, extremos da linha e quebra | Usar o registro ou o grupo vigentes. Medição, reserva e desenho consomem os mesmos valores para a mesma ocorrência e passagem. Uma faixa invisível não ocupa espaço, coluna ou etiqueta; a ocultação é apresentação e o filtro decide a composição dos dados. |
| Aparência | Fundo do controle, faixa, célula ou página | Desenhar o fundo atrás do conteúdo e na extensão final depois de crescimento, encolhimento ou divisão da faixa. Excel deve materializar o preenchimento nas células afetadas e priorizar a cor explícita sobre seu estilo automático. |

O catálogo descreve nome, tipo, proprietário, fase, dependências e caminho persistido. A expressão pode devolver um valor composto. Uma expressão no objeto inteiro e outra num membro exigem precedência documentada ou diagnóstico de conflito. Nulos compatíveis, ausência de valor, conversão inválida e erro de avaliação têm diagnósticos distinguíveis no **Testar** e na prévia.

Por exemplo, na API proposta, `band.Visible(true)` e `band.Visible("Fields.Quantity > 0")` configuram a mesma propriedade do detalhe. `band.BackgroundColor(Color.White)` e `band.BackgroundColor("IIF(RowNumber() % 2 = 0, '#DDEEFF', '#FFFFFF')")` configuram o mesmo fundo. Um editor fluente de elemento oferece os mesmos nomes no objeto correspondente. Para propriedades do tipo texto, diferenciar a expressão por uma operação tipada como `Bind` também no Code First, pois uma string literal e o fonte de uma expressão têm o mesmo tipo CLR. O botão `fx` deve preservar a fórmula ao alternar de modo e indicar o alvo, o tipo de retorno e o valor resolvido no registro selecionado.

Valores derivados, como a largura útil, continuam disponíveis em expressões. Quando expostos para edição, precisam de uma transformação definida sobre os valores de origem. Na linha, por exemplo, mover a caixa desloca os dois extremos pela mesma distância. O inventário deve cobrir toda a superfície pública e indicar como cada valor entra no contrato. Uma chave de cache, o estado de seleção do Designer ou o dicionário que armazena as próprias fórmulas pertencem à implementação. O catálogo deve detectar lacunas automaticamente.

Se largura, altura, papel ou visibilidade dependerem da própria paginação, analisar as dependências antes de medir. Totais usados somente no desenho podem usar a passagem final. Dependências circulares ou impossíveis na fase pedida devem ter diagnóstico que nomeie a propriedade e a referência. O mesmo vale para fórmulas que chamem funções do relatório. Manter os limites de execução e avaliar isoladamente por relatório, registro e passagem.

## Organização e entregas

1. **Visibilidade e nomes.** A correção pontual da paginação do detalhe já foi validada. Unificar agora a autoria de `Visible` e `BackgroundColor` no modelo, no catálogo, no Designer e no Code First. Substituir os nomes antigos em métodos, argumentos nomeados, caminhos de expressões e relatórios do repositório. Fazer o leitor e o gravador de cada formato próprio usarem a mesma representação atual. No adaptador RDL, respeitar os nomes da especificação externa e converter a polaridade de `Hidden` para `Visible` na importação e na exportação.
2. **Catálogo e cobertura.** Usar o modelo imutável como origem. Colocar descritores e contratos na área de metadados do Core, avaliação tipada no motor de expressões e consumo por fase no Layout. O Designer e o Code First são adaptadores do mesmo contrato. Estender a infraestrutura de `PropertyExpressions` e o cache de caminhos já existentes. Remover decisões sobre suporte a expressão baseadas no tipo do widget. Cada feature registra a sua família e cada novo tipo fica em arquivo próprio. Manter o Core independente de Blazor, de Roslyn e dos exportadores.
3. **Bandas, página e layout.** Adicionar fundo e borda das bandas e fundo da página, habilitar a configuração de página por expressão e integrar medição, paginação, etiquetas, grupos e fragmentação. Incluir a linha por extremos e os demais controles com geometria especializada.
4. **Paridade e formatos.** Completar o inventário de controles, propriedades compostas e coleções, editor por tipo, testes por registro e diagnósticos. Um teste por reflexão compara a superfície de autoria com o catálogo; outro constrói, salva e reabre a mesma definição pelos dois caminhos. Testar navegador em inglês e pt-BR, PDF, SVG e XLSX. Usar importação/exportação RDL com diagnóstico quando a especificação não representar uma expressão.

### Exemplos e critérios de aceite

A correção pontual do detalhe foi validada antes da alteração de API. Os testes cobrem a condição editada no modelo do Designer, a reabertura do REPX criado pelo Code First, a distância entre registros visíveis em fluxo e em etiquetas, o total de registros e as quebras quando todos ficam ocultos. Na prévia do navegador, um REPX com `Fields.Available > 0` produziu um PDF com cinco dos seis itens do exemplo de pedidos; o único item com estoque zero foi suprimido. [Testes de paginação](../tests/Reporting.CodeFirst.Tests/DetailVisibilityTests.cs) · [Teste do Designer](../tests/Blazor/Reporting.Designer.Blazor.Tests/DesignerBandVisibilityTests.cs)

- Criar um detalhe zebrado vinculando somente `BackgroundColor` a `IIF(RowNumber() % 2 = 0, '#DDEEFF', '#FFFFFF')`. Variar grupo e ordenação no exemplo para demonstrar o escopo de `RowNumber`. O autor escreve a mesma expressão no Designer e no Code First. O exemplo pode originar a receita futura da Wiki.
- Verificar visibilidade estática e por expressão em detalhe comum, etiqueta, subdetalhe, cabeçalho e rodapé de página e de grupo. Conferir página, posição do próximo elemento e agregados. Testar repetição, troca de página e relatório sem registros.
- Conferir no XLSX a cor efetiva com um campo que tem fundo próprio e uma coluna vazia; no PDF e SVG conferir largura da coluna e altura real. A cor do papel é distinta da decoração do Viewer e mantém sua ordem em relação à marca-d’água.
- Validar ciclos, acesso indisponível na fase, valores fora dos limites, dois relatórios concorrentes com parâmetros diferentes e a passagem de medição que antecede o desenho. Exigir teste de paridade para cada nova família, definição equivalente após reabertura do REPX e do REPJSON atuais e abertura direta dos relatórios de exemplo atualizados.

### Incremento de autoria implementado

A visibilidade usa a chave `Visible` da coleção de expressões nos elementos e nas bandas. A direção inicial da linha é horizontal. A grade de propriedades usa o caminho e o tipo do membro para habilitar **fx**, independentemente do editor. O Designer permite restaurar o valor inicial dos membros catalogados. A cor de fundo está disponível para a faixa e o elemento, com autoria no Designer e no Code First. O capítulo do guia apresenta os valores literais, o escopo do fundo e a relação entre visibilidade e numeração dos registros. [Guia do usuário](user-guide.md#fundo-e-visibilidade-de-uma-banda)

O catálogo completo de propriedades estruturais, os extremos como representação canônica da linha, a borda da banda e os vínculos da configuração de página continuam no plano. A etapa 2B abaixo descreve a validação por fase já disponível.

### Etapa 2A concluída · Altura do detalhe de fluxo

O Designer e o Code First vinculam a mesma propriedade `Height` à expressão do detalhe principal. A paginação resolve a altura nominal por ocorrência, mede os controles e usa a altura efetiva para posicionar o registro. O Designer preserva `CanGrow` e `CanShrink` da banda. As folhas de etiquetas continuam usando o passo físico.

Na validação no navegador, com 60 mm úteis, os dois primeiros registros ocuparam 24 e 20 mm. O terceiro tinha altura nominal de 12 mm e uma caixa de texto que precisou de 30,9 mm. A prévia e o PDF exportado colocaram o terceiro registro inteiro na página seguinte. A generalização das regras de expressão para outras propriedades e bandas permanece no plano. [Guia de autoria](user-guide.md#altura-do-detalhe-por-registro) · [Testes do paginador e do Code First](../tests/Reporting.CodeFirst.Tests/DetailHeightTests.cs) · [Teste de paridade do Designer](../tests/Blazor/Reporting.Designer.Blazor.Tests/DesignerDetailHeightTests.cs)

### Etapa 2B concluída · Validação por fase

O motor valida os vínculos ativos de propriedades antes de ler a fonte principal. A busca segue as referências a variáveis, parâmetros, campos calculados e elementos nomeados. O caminho ativo identifica ciclos, enquanto uma dependência compartilhada entre dois ramos é válida. O Designer usa o mesmo contrato no editor, na lista de erros e na prévia. REPX e REPJSON conservam as fórmulas e recebem a validação ao reabrir e paginar.

No navegador, o editor identificou `Page.Total` dentro de um argumento de função em `Detail.Height`. A prévia exibiu a cadeia de um ciclo entre duas variáveis carregadas de um REPX. Com uma fórmula dependente da quantidade do registro, **Testar** mostrou a altura nominal e a prévia gerou duas páginas. A ampliação da superfície de autoria para papel, margens, bordas e geometria da linha continua nas etapas seguintes. [Guia de validação](user-guide.md#validação-das-expressões-por-fase) · [Testes de dependências](../tests/Expressions/Reporting.Expressions.Tests/LayoutExpressionValidatorTests.cs) · [Paridade de autoria](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Expressions/Editor/LayoutExpressionParityTests.cs)
