# Posicionamento e proposta de roadmap do Omni.Report

4 de dezembro de 2026 · Base de análise `main` em `c37a2d3` · Proposta para decisão de produto

Após o merge do PR #316, a [comparação por tarefa e a proposta para o próximo ciclo](proximas-funcionalidades-pos-tablix.md) detalham as próximas entregas do Viewer e do Designer.

## Qual ferramenta mais se parece com o Omni?

**FastReport .NET é o paralelo mais próximo no conjunto.** Nos dois, uma aplicação .NET fornece dados, monta um modelo por bandas, prepara páginas e as usa para visualização, exportação ou impressão. Matrizes, grupos e relatórios mestre-detalhe atendem a tarefas parecidas. O FastReport também distingue modelo FRX de documento preparado e permite herdar um modelo-base. No Omni, o Designer e a API C# produzem a mesma definição imutável, que hoje tem uma configuração principal de página e uma banda de detalhe. [Definição do Omni](../src/Reporting.Core/ReportDefinition.cs#L9) · [FastReport .NET](https://www.fast-report.com/products/fast-report-net) · [Modelos e páginas preparadas](https://www.fast-report.com/public_download/docs/FRNet/online/en/ProgrammerManual/en-US/UsingWebReport/AspReportInFile.html) · [Herança](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/DataBand/ReportInheritance.html)

Essa é uma avaliação qualitativa. Dei mais peso ao modo de implantação, à estrutura do documento e ao ciclo de preparação. A resposta muda quando muda a tarefa.

| Se a pergunta é… | Referência mais próxima | Onde termina a semelhança |
|---|---|---|
| Como criar e imprimir documentos de uma aplicação .NET? | FastReport .NET | O Omni usa seus próprios formatos e contratos. Um FRX exige conversão. |
| Como interpretar grupos, filtros, expressões e células de uma matriz? | SSRS e os relatórios paginados do Power BI Report Server | O RDL é nativo na Microsoft. O Omni traduz um subconjunto e não inclui a operação de um servidor de relatórios. |
| Como um usuário de ERP cria e explora um documento no navegador? | DevExpress Reporting e Stimulsoft Reports.WEB, com Telerik Reporting como referência de leitura | Os três oferecem interações que a página em imagem do Omni ainda não expõe. |
| Como um analista define seções, fórmulas, agrupamentos e subtotais? | SAP Crystal Reports | O fluxo do autor é parecido. O acervo RPT e o ambiente SAP exigem uma estratégia própria de migração. |
| Como trabalhar com documentos maiores que a memória disponível? | JasperReports Library | Seus exemplos de virtualização ajudam a pensar em armazenamento e descarte. A biblioteca é Java. |

**Direção recomendada.** Concentrar o produto em relatórios operacionais para ERP, PDV e aplicações de gestão em .NET e Blazor. O diferencial a validar com clientes é poder editar um modelo no aplicativo, conferir valores e subtotais, imprimir em A4 ou bobina e reutilizar os dados em planilha. A licença MIT e os componentes incorporáveis favorecem a adoção. A garantia comercial que valeria construir é a fidelidade dos dados em cada destino.

## Matriz funcional e de implantação

A comparação cobre sete famílias concorrentes. As duas linhas do FastReport separam as edições. Os recursos citados são exemplos de cada produto. Quando há um servidor adicional, ele aparece pelo nome. A seleção privilegia alternativas para autoria, integração e migração, sem pressupor participação de mercado.

| Produto e licença | Autoria, modelo e dados | Tabelas, cálculos e interação | Saída e operação |
|---|---|---|---|
| **Omni.Report · MIT** | C# fluente, canvas e Designer Blazor. Bandas, sub-relatórios, SQL e provedores de arquivos e serviços. REPX e REPJSON próprios, importação e exportação parcial de RDL. | Tablix plano e matriz paginada em dois eixos. Soma e contagem lado a lado. Navegação por seção e zoom. O Viewer exibe PNG. | PDF vetorial, XLSX tipado, DOCX e formatos web e de dados. Navegador, spooler Windows e ESC/POS. Hospedagem e distribuição ficam com a aplicação. [Arquitetura](../README.md#arquitetura) · [Licença](../LICENSE) |
| **FastReport .NET · comercial** | Bandas, mestre-detalhe, scripts, matriz, FRX, herança e Designer. Blazor e editor on-line variam por pacote. | Matriz com várias medidas. Busca entre páginas com navegação e destaque documentada para WebReport e Blazor. | Várias saídas, impressão e documentos preparados. Corporate Server e Cloud oferecem tarefas de distribuição. [Edições](https://www.fast-report.com/fast-report-net-editions-compare) · [Busca](https://www.fast-report.com/public_download/docs/FRNet/online/en/ProgrammerManual/en-US/ReleaseNotes/2025.2.html) · [Serviços](https://www.fast-report.com/public_download/docs/services/online/en/user/en-US/user/fastreport_service_description/tasks_info.html) |
| **FastReport Open Source · núcleo MIT** | Motor .NET, FRX, bandas, grupos, matriz e WebReport. O Designer Community é freeware para Windows e tem licença própria. | Sumário e texto selecionável no exemplo web avaliado. A busca entre páginas da versão comercial não foi comprovada no exemplo aberto. | HTML, imagens e plugins. O PDF do plugin aberto PdfSimple rasterizou páginas no ensaio local. [Núcleo e editor](https://github.com/FastReports/FastReport/blob/master/README.md) · [Ensaio local](comparativo-fastreport-opensource.md#texto-pesquisável-no-pdf) |
| **SAP Crystal Reports 2025 · comercial** | Designer Windows, arquivos RPT, conexões de dados, fórmulas, seções e sub-relatórios. O produto para Visual Studio tem condições próprias. | Grupos, tabelas cruzadas, totais acumulados e parâmetros. | Impressão e exportação de documentos. Publicação controlada e agendamento pelo Crystal Server. [Produto](https://www.sap.com/products/technology-platform/crystal-reports.html) · [Tabelas cruzadas](https://help.sap.com/docs/SAP_CRYSTAL_REPORTS/dfc124becfa845ffa91b1e717b20e3ec/477e02a96e041014910aba7db0e91070.html) · [Servidor](https://pages.community.sap.com/topics/crystal-reports/faq) · [Licenciamento](https://www.sap.com/documents/2015/07/368edae4-597c-0010-82c7-eda71af511fa.html) |
| **SSRS 2022 / Power BI Report Server · plataforma Microsoft** | Report Builder e ferramentas de desenvolvimento. RDL declarativo, conjuntos de dados, parâmetros e expressões. | Tablix com grupos estáticos e dinâmicos, expansão de grupos e navegação para outro relatório. A interação depende do destino. | Portal, permissões por função, assinaturas e entrega agendada. Direitos de uso dependem da edição e do contrato. [RDL](https://learn.microsoft.com/en-us/sql/reporting-services/reports/report-definition-language-ssrs?view=sql-server-ver17) · [Tablix](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/tablix-data-region-report-builder-and-ssrs?view=sql-server-ver17) · [Interatividade](https://learn.microsoft.com/en-us/sql/reporting-services/report-builder/interactive-functionality-different-report-rendering-extensions) · [Assinaturas](https://learn.microsoft.com/en-us/sql/reporting-services/subscriptions/subscriptions-and-delivery-reporting-services?view=sql-server-2017) · [Permissões](https://learn.microsoft.com/en-us/sql/reporting-services/security/grant-user-access-to-a-report-server?view=sql-server-ver17) |
| **DevExpress Reporting · comercial** | SDK .NET, bandas, REPX, Designer web e desktop, Viewer nativo Blazor e Designer web baseado em JavaScript. | XRCrossTab, parâmetros, ordenação interativa e expansão de detalhes. | PDF e Office. Ferramenta de conversão de relatórios Crystal e RDLC/SSRS, inclusive em lote. [Blazor](https://docs.devexpress.com/XtraReports/401676/web-reporting/blazor-reporting) · [Recursos](https://docs.devexpress.com/XtraReports/2162/reporting) · [Matriz](https://docs.devexpress.com/XtraReports/DevExpress.XtraReports.UI.XRCrossTab) · [Conversão](https://docs.devexpress.com/XtraReports/1468/get-started-with-devexpress-reporting/convert-third-party-reports-to-devexpress-reports?v=25.2) · [Licença](https://www.devexpress.com/support/order/) |
| **Telerik Reporting · comercial** | .NET, modelos TRDP/TRDX ou classes, Designer independente, web e integrado ao Visual Studio. | Tabelas cruzadas, ações e modos distintos de leitura interativa e impressão. Viewer nativo Blazor. | Exportação e serviço de relatórios. Telerik Report Server acrescenta administração, agendamento e distribuição. [Recursos](https://www.telerik.com/products/reporting/complete-feature-set.aspx) · [Blazor](https://www.telerik.com/products/reporting/documentation/embedding-reports/display-reports-in-applications/web-application/native-blazor-report-viewer/how-to-use-native-blazor-report-viewer) · [Modos de leitura](https://www.telerik.com/products/reporting/documentation/embedding-reports/display-reports-in-applications/interactive-vs.-print-layout) · [Servidor](https://www.telerik.com/report-server) · [Licença](https://www.telerik.com/purchase/individual/reporting.aspx) |
| **Stimulsoft Reports.WEB para Blazor · comercial** | Designer web e desktop, modelos MRT, fontes SQL, JSON e XML. | Matrizes, ordenação, recolhimento de grupos e abertura de detalhes no Viewer. | PDF, Office, HTML e imagens. Componentes incorporáveis. [Produto](https://www.stimulsoft.com/en/products/reports-blazor) · [Modelos](https://docs.stimulsoft.com/Developer-FAQ/Stimulsoft_Reports_BLAZOR_FAQ.html) · [Interação](https://www.stimulsoft.com/en/documentation/online/programming-manual/reports_web_blazor_using_web_viewer_interaction.htm) · [Licença](https://www.stimulsoft.com/en/component/stionlinestore/products?Itemid=101) |
| **JasperReports Library · LGPL-3.0** | Java, JRXML, compilação para Jasper e autoria no Jaspersoft Studio. | Bandas, sub-relatórios, tabelas cruzadas e virtualização de páginas. | PDF, Office e HTML. A biblioteca, o Studio e o JasperReports Server comercial têm escopos distintos. [Biblioteca](https://github.com/Jaspersoft/jasperreports) · [Licença](https://github.com/Jaspersoft/jasperreports/blob/master/LICENSE) · [Matrizes](https://jasperreports.sourceforge.net/sample.reference/crosstabs/README.html) · [Virtualização](https://jasperreports.sourceforge.net/sample.reference/virtualizer/README.html) · [Edições](https://community.jaspersoft.com/knowledgebase/faq/faqs-on-community-edition-changes-effective-january-25-2024-r4629/) |

**Continuidade da plataforma Microsoft.** O SSRS 2022 é a última versão separada e tem suporte anunciado até 11 de janeiro de 2033. A Microsoft concentrou a evolução local no Power BI Report Server a partir do SQL Server 2025. O comparativo considera relatórios paginados RDL. O acervo RDL continua tendo um caminho Microsoft, portanto a justificativa para migrar ao Omni deve vir do benefício de incorporação e operação local. [FAQ oficial da Microsoft](https://learn.microsoft.com/en-us/sql/reporting-services/reporting-services-consolidation-faq?view=sql-server-ver15)

## Prós, contras e lições para um fornecedor de ERP ou PDV

| Ferramenta | Principal vantagem | Principal custo ou limitação nesse cenário | O que aproveitar no Omni |
|---|---|---|---|
| Omni.Report | Código e editor sob MIT, execução no aplicativo, reconciliação de valores monetários e saída térmica. | Versão declarada 0.2.0-alpha. O integrador assume validação, manutenção e operação. Filtros RDL de região e grupo ainda exigem revisão. | Tornar a fidelidade verificável por modelo, versão e saída. |
| FastReport .NET | Reutilização de modelos e composição de documentos variados a partir de bandas. | Licença e disponibilidade de ferramentas por edição. O acervo FRX vincula o autor ao formato. | Blocos versionados para cabeçalhos e rodapés antes de herança completa. |
| FastReport Open Source | Núcleo aberto e aproveitamento de modelos FRX. | Escopo menor dos exportadores e licença distinta do editor. | Mostrar o que cada pacote realmente entrega, inclusive a qualidade do PDF. |
| Crystal Reports | Autoria detalhada por analistas e aproveitamento de acervos RPT. | Dependências de plataforma, runtime e licenciamento. Migrar fórmulas e seções exige conferência. | Inspeção de fórmulas, grupos e totais com dados reais durante a edição. |
| SSRS / PBIRS | RDL nativo, catálogo central e distribuição por assinatura. | Operar um servidor é um custo adicional para um PDV que precisa funcionar localmente. | Compatibilidade semântica com RDL e separação entre execução e distribuição. |
| DevExpress Reporting | Integração .NET, interação e ferramentas para migrar acervos. | Licença e dependência de controles e formatos do fornecedor. Conversão exige validar o resultado. | Inventário em lote e diagnóstico por elemento antes da migração. |
| Telerik Reporting | Integração com aplicações e escolha explícita entre leitura interativa e impressão. | A integração do Viewer envolve dependências e configuração. Gestão central pertence a outro produto. | Oferecer leitura acessível sem alterar o documento paginado. |
| Stimulsoft Reports.WEB | Fluxo visual completo para conectar dados, editar e explorar relatórios. | Modelo MRT e pacote comercial. Adotar a suíte exige decidir quais componentes distribuir. | Conectar JSON no Designer e explorar detalhes na própria página. |
| JasperReports Library | Biblioteca aberta, modelos compilados e mecanismos de virtualização. | Em .NET exige uma ponte com Java. A transição para a versão 7 exige cuidados com formatos e recompilação. | Testar memória, cancelamento e migrações de esquema em documentos antigos. |

**Compatibilidade de arquivos.** O REPX do Omni tem esquema próprio. A extensão também usada pelo DevExpress não garante intercâmbio. O importador do Omni tem como alvo RDL. Acervos RPT, FRX, MRT, TRDP e JRXML precisam de avaliação e conversão próprias. Também não se deve atribuir conversão nativa de SSRS ao Telerik com base apenas no seu assistente de importação. [Escrita de REPX](../src/Reporting.Serialization/Internal/RepxWriter.cs#L19) · [Conversores DevExpress](https://docs.devexpress.com/XtraReports/1468/get-started-with-devexpress-reporting/convert-third-party-reports-to-devexpress-reports?v=25.2) · [Conversores Telerik](https://www.telerik.com/products/reporting/documentation/importing-reports/overview)

## Particularidades que mudam a prioridade do Omni

| Área | O que foi encontrado | Consequência para o produto |
|---|---|---|
| Modelo e extensões | Definição imutável compartilhada por C#, Designer e serializadores. Estilos nomeados, sub-relatórios, gráficos, mapas, indicadores, códigos de barras e QR. C# via Roslyn exige adesão explícita e modelos confiáveis. | Preservar o mesmo significado nas três formas de autoria. Manter código, credenciais e acesso a dados sob controle da aplicação. [Modelo](../src/Reporting.Core/ReportDefinition.cs) · [Visuais](rdl-coverage.md#elementos-avançados-rdl) · [Roslyn](../src/Expressions/Reporting.Expressions.Roslyn/RoslynCodeEvaluator.cs) |
| Matriz financeira | Soma e contagem de valores não nulos nas interseções. Para somas com formato monetário, usa decimal, arredondamento para o par e distribuição do resíduo antes dos subtotais. | Testar centavos entre detalhe, subtotal, total, PDF e XLSX. A matriz ainda sinaliza agregações fora desse conjunto e mescla vertical explícita. A tabela plana já aceita cabeçalhos multinível e RowSpan. [Agregações](../src/Reporting.Core/Elements/Tablix/TablixAggregation.cs) · [Cálculo](../src/Reporting.Layout/Internal/Tablix/MatrixMeasure.cs#L41) · [Limites](../src/Reporting.Layout/ReportPaginator.Diagnostics.cs#L39) |
| Dados e volume | SQL Server, PostgreSQL, MySQL, SQLite, ADO.NET, memória, JSON, XML, serviços e arquivos. A leitura sequencial exige um modelo elegível. Grupos, ordenação, matrizes e outras dependências podem exigir materialização. | Separar o custo de ler registros, preparar páginas, exibi-las e entregá-las. O JSON incremental consome páginas preparadas. Outros exportadores podem materializar a seleção. [Elegibilidade](../src/Reporting.Layout/ReportPaginator.Sequential.cs#L19) · [Contrato de saída](../src/Output/Reporting.Output/ReportExporterExtensions.cs#L69) |
| Leitura e autoria | Viewer carrega páginas sob demanda, navega por seção, imprime e informa falhas de download. O PNG dificulta seleção e busca. O Designer aceita JSON de amostra, mas ainda falta configurar uma origem JSON atualizável. | Usar o texto e as coordenadas das páginas preparadas. Completar o ciclo de editar, salvar, reabrir e atualizar dados. [Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor#L109) · [Fontes do Designer](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor#L22) |
| Fidelidade de saída | O agregador registra nove exportadores. O Viewer expõe PDF e XLSX. HTML dispõe de links, DOCX reorganiza conteúdo e pode rasterizar elementos visuais. | Publicar o que cada saída preserva. A documentação anterior diverge quanto ao DOCX e à matriz. Substituir percentuais gerais de compatibilidade por casos de uso testados. [Registro](../src/Output/Reporting.Output.All/OutputServiceCollectionExtensions.cs#L9) · [DOCX](../src/Output/Reporting.Output.Docx/DocxExporter.cs#L109) · [HTML](../src/Output/Reporting.Output.Html/SvgHtmlExporter.cs#L193) · [Cobertura anterior](rdl-coverage.md) |
| Impressão e plataforma | Navegador, spooler Windows e ESC/POS. O caminho Android depende de compilação específica. Há exemplo de bobina de 80 mm e de aplicativo MAUI Hybrid. | Homologar dispositivo, largura, transporte e leitura de códigos por cenário antes de declarar suporte. O exemplo de cupom demonstra layout e impressão. [Impressão](printing.md) · [Android](../src/Printing/Reporting.Printing.Android/AndroidPrintFrameworkPrinter.cs#L9) · [Cupom](../samples/Reporting.Samples.CodeFirst/Reports/Sample04_CupomNfce.cs) |

## Evidência anterior à P0

Executei o importador, o paginador e os exportadores na revisão `c37a2d3`, antes da correção. Em quatro cópias temporárias do exemplo RDL 2016, adicionei um filtro ao conjunto `Vendas`. O aplicativo fornece cinco vendas em memória. O Tablix ficou no cabeçalho do relatório importado. Conferi os clientes no HTML e extraí o texto do PDF com PdfPig. A coluna de soma abaixo é o cálculo sobre as linhas impressas. Os resultados esperados vêm da aplicação do predicado aos dados de exemplo. [Modelo](../samples/Reporting.Samples.RdlImport/sample-report.rdl) · [Cinco registros e fluxo de exportação](../samples/Reporting.Samples.RdlImport/Program.cs#L69) · [Operadores de filtro da Microsoft](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/commonly-used-filters-report-builder-and-ssrs?view=sql-server-ver17)

| Filtro no conjunto de dados | Linhas esperadas | Soma esperada | Expressão importada | Linhas no PDF e no HTML | Soma das linhas no PDF |
|---|---:|---:|---|---:|---:|
| `Equal` · Cliente igual a Ana Souza | 2 | R$ 52,40 | `Fields.Cliente == "Ana Souza"` | 5 | R$ 227,60 |
| `In` · Cliente na lista Ana Souza, Carla Dias | 3 | R$ 212,30 | Ausente | 5 | R$ 227,60 |
| `Between` · Total entre 10 e 26 | 2 | R$ 35,80 | Ausente | 5 | R$ 227,60 |
| `TopN` · Os dois maiores valores de Total | 2 | R$ 187,30 | Ausente | 5 | R$ 227,60 |

Naquela revisão, `ImportWarnings` ficou ausente nos quatro casos. O importador descartava três operadores. A paginação aplicava `Equal` às linhas de detalhe, enquanto o Tablix recebia as linhas originais. Essa diferença motivou a verificação dos valores impressos e do escopo do filtro.

### Como reproduzir o caso de igualdade

1. Copiar `samples/Reporting.Samples.RdlImport/sample-report.rdl` para `equal.rdl` em uma pasta temporária. Dentro de `DataSet Name="Vendas"`, logo após `</Fields>`, inserir o bloco abaixo.
2. A partir da raiz do projeto, executar `dotnet run -c Release --project samples/Reporting.Samples.RdlImport -- "<pasta>/equal.rdl" "<pasta>/out"`, substituindo `<pasta>` pelo caminho temporário.
3. Abrir `vendas-importado.pdf` e `vendas-importado.html`. As únicas linhas esperadas são caneta e caderno de Ana Souza. Na revisão examinada também aparecem as vendas de Bruno Lima e Carla Dias.

```xml
<Filters>
  <Filter>
    <FilterExpression>=Fields!Cliente.Value</FilterExpression>
    <Operator>Equal</Operator>
    <FilterValues>
      <FilterValue>Ana Souza</FilterValue>
    </FilterValues>
  </Filter>
</Filters>
```

Para reproduzir `In`, acrescentar `Carla Dias` como segundo valor e trocar o operador. Para `Between` e `TopN`, usar `=Fields!Total.Value`. Os valores usados foram `=CDec(10)` e `=CDec(26)` para o intervalo e `=2` para o limite.

## Resultado da P0

Em 4 de dezembro de 2026, a compilação Release no Windows terminou sem erros nem avisos. Os 2.270 testes dos 25 projetos passaram, incluindo 39 novos casos da P0. A validação do Viewer usou bUnit. Não houve execução em um servidor SSRS.

Os quatro casos agora produzem as contagens e as somas esperadas da tabela acima. O [teste de regressão](../tests/Blazor/Reporting.Viewer.Blazor.Tests/ReportViewerTests.RdlFilters.cs) usa o mesmo modelo, clientes e valores, com identificadores únicos no campo de produto. Valida as linhas, a ordem e os centavos nas páginas preparadas, no PDF, no HTML e no XLSX. No Viewer, compara a imagem exibida pelo componente com a imagem produzida com as linhas esperadas fornecidas diretamente.

A [preparação dos conjuntos](../src/Reporting.Layout/ReportPaginator.DataSetFilters.cs) antecede os relacionamentos e a paginação. O [guia de migração](rdl-import.md) explica como bloquear perdas diagnosticadas e quais escopos RDL ainda exigem revisão.

## Roadmap proposto

O plano técnico já entregou múltiplas medidas, cabeçalhos e mesclas em tabela plana, navegação por seção, páginas sob demanda e JSON incremental. A revisão do Viewer também já teve a primeira entrega de controles e a correção da impressão. As etapas abaixo dão continuidade a esses planos. A sequência expressa prioridades sugeridas para discussão. [Plano anterior](plano-evolucao-tablix-viewer-exportacao-designer.md) · [Revisão do Viewer](revisao-reportviewer.md) · [Roadmap técnico](../ROADMAP.md)

| Ordem | Resultado para o cliente | Entrega e critério para avançar |
|---|---|---|
| **P0 · Fidelidade dos dados** | O relatório contém as linhas e os totais esperados. | Aplicar filtros de conjunto a todos os consumidores, preservando a distinção entre filtros de conjunto, região e grupo. Corrigir `Equal` e implementar os demais operadores ou diagnosticar a perda antes de publicar. Acrescentar modo estrito para migração. Conferir IDs, contagens, valores e centavos no modelo, Viewer, PDF, HTML e XLSX. Os quatro casos acima devem coincidir com a referência ou ter a geração bloqueada no modo estrito, com motivo identificável. |
| **P1 · Leitura e cópia no Viewer** | Encontrar uma informação sem saber sua página e obter só o trecho necessário. | Entregar ajuste à largura e à página em um painel de 390 px. Depois, busca cancelável sobre texto, seleção, cópia e leitura de cabeçalhos de tabela por tecnologia assistiva. Abrir `DS-0091` da página 1 à 91 sem rasterizar páginas intermediárias. Expor formatos registrados, página atual e intervalo sem ampliar o cache de imagens. |
| **P2 · Autoria e reuso** | Alterar um relatório visualmente e distribuir uma identidade comum entre documentos. | Incluir a [matriz na banda de dados](#direção-da-p2--matriz-na-banda-de-dados) e retomar 5A e 5B do plano. Vincular JSON permitido pela aplicação, reabrir com dados alterados e testar a expressão no contexto da linha. Atualizar um cabeçalho em dois modelos, preservar personalizações e reproduzir a versão antiga. Usar inglês na interface padrão, no código e nos testes, com documentação em português. |
| **P3 · Piloto e versão estável** | Integrar, migrar e operar com previsibilidade. | Testar três fluxos reais com integradores. Em ERP, fechamento com matriz e planilha conciliadas. Em PDV, cupom em impressora física, reimpressão e leitura do QR. Em migração, validar um lote RDL anonimizado contra a saída original. Definir compatibilidade de pacotes, modelos e APIs antes da versão 1.0. Publicar limites de suporte e resultados por cenário. |
| **Depois do piloto · Expansão seletiva** | Resolver demandas recorrentes sem aumentar o custo de todos os aplicativos. | Priorizar novas agregações, reuso avançado, tamanhos mistos de página ou conversor FRX conforme os modelos que bloquearem adoção. Se clientes precisarem de distribuição central, avaliar módulo opcional de catálogo, versões, permissões, auditoria e agendamento. |

### Direção da P2 — matriz na banda de dados

O Designer do Omni.Report seguirá o modelo de execução por bandas do FastReport. O autor seleciona a banda de dados, insere o Tablix disponível na caixa de ferramentas como **Table** e ativa **Matrix** nas propriedades quando precisa cruzar dados. Essas duas apresentações já usam o mesmo `TablixElement`. A banda determina quantas vezes o componente aparece. A fonte da matriz fornece os registros para calcular as células de cada ocorrência. [Comando da caixa de ferramentas](../src/Blazor/Reporting.Designer.Blazor/ViewModels/DesignerElementKind.cs) · [Modo Matrix no painel de propriedades](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGrid.razor)

#### O que foi reproduzido

Em 8 de dezembro de 2026, o ensaio usou duas lojas e três vendas. A Central vendeu R$ 11,25 e R$ 8,75 e a Norte vendeu R$ 31,50. No FastReport Open Source 2026.1.2, o modelo foi adaptado do exemplo oficial `Simple Matrix.frx`, que contém um `MatrixObject` dentro de uma `DataBand`. No Omni, o equivalente foi construído pela API fluente com `Detail(...Tablix(...))`. Os resultados foram lidos nas páginas preparadas pelos dois motores.

| Configuração | FastReport | Omni.Report antes do incremento A |
|---|---|---|
| Uma matriz geral na área de dados | A banda sem fonte própria gerou uma matriz com as duas lojas e total de R$ 51,50. | Com `Sales` como primeira fonte e o detalhe sem fonte explícita, o Omni gerou **três** matrizes com as duas lojas. Na versão avaliada, o detalhe herdava a fonte primária. |
| Banda ligada a `Stores` e matriz ligada a `Sales` | Duas matrizes, cada uma com as duas lojas. | Duas matrizes, cada uma com R$ 20,00 da Central e R$ 31,50 da Norte. |
| Mesma configuração, com vínculo à loja atual | O filtro da matriz `[MatrixDemo.Name] == [Stores.Name]` produziu uma matriz de R$ 20,00 e outra de R$ 31,50. | Na versão avaliada, o Tablix resolvia as linhas apenas pelo nome do conjunto. O incremento B passou a permitir a seleção pela chave do mestre. |

O ensaio usou nomes únicos para facilitar a conferência. A vinculação proposta para relatórios reais usa as chaves declaradas pelo autor, como `Stores.Id` e `Sales.StoreId`. O recorte deve valer apenas naquela ocorrência. Um segundo componente pode continuar exibindo o consolidado.

#### Regra de repetição confirmada no FastReport

No FastReport, `TableObject` e `MatrixObject` são tipos distintos derivados de `TableBase`. A equivalência buscada no Omni é o comportamento da banda e da matriz nas páginas geradas. O Designer já expõe a configuração tabular e o cruzamento de dados pelo Tablix. [TableObject](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/FastReport.Base/Table/TableObject.cs#L51) · [MatrixObject](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/FastReport.Base/Matrix/MatrixObject.cs#L94)

No FastReport Open Source, `DataBand.InitDataSource()` cria uma fonte virtual quando a banda está sem fonte. A quantidade de registros virtuais vem de `RowCount`, cujo padrão é 1. Com uma fonte real, o motor usa o número de registros disponíveis após aplicar as regras da banda. A propriedade `PrintIfDatasourceEmpty` trata o caso específico de uma fonte vazia. [Código da banda](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/FastReport.Base/DataBand.cs#L556) · [Processamento no motor](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/FastReport.Base/Engine/ReportEngine.DataBands.cs#L52) · [Documentação de RowCount](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.DataBand.html#FastReport_DataBand_RowCount)

O ensaio adicional com a versão 2026.1.2 contou as matrizes nas páginas preparadas. A fonte interna da matriz continha as mesmas três vendas em todos os casos.

| Fonte da banda | Configuração | Ocorrências observadas |
|---|---|---:|
| Sem fonte | Padrão | 1 |
| Sem fonte | `RowCount = 3` | 3 |
| Duas lojas | Padrão | 2 |
| Duas lojas | `RowCount = 3` | 2 |
| Fonte de lojas vazia | Padrão | 0 |
| Fonte de lojas vazia | `PrintIfDatasourceEmpty = true` | 1 |

[Exemplo original do FastReport](https://github.com/FastReports/FastReport/blob/8909466f7fe9c093c558d695dff8a94e66e105c6/Demos/Reports/Simple%20Matrix.frx#L16) · [Fonte e filtro do MatrixObject](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/ReportObjectsFundamentals/MatrixObject_Reference.html) · [Resolução da fonte no paginador Omni](../src/Reporting.Layout/ReportPaginator.cs) · [Resolução das linhas da matriz](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs)

#### Fluxo de autoria proposto

```mermaid
flowchart TD
    A[Selecionar a banda de dados] --> B{Fonte da banda}
    B -->|Sem fonte| C[Uma ocorrência por padrão]
    B -->|Com fonte| D[Uma ocorrência por registro]
    C --> E[Inserir Tablix, ativar Matrix e escolher a fonte das células]
    D --> E
    E --> G[Configurar linhas, colunas e medidas]
    E -->|Se a banda tem mestre e a matriz usa dados relacionados| H[Escolher a relação da matriz com o mestre]
    H --> G
    G --> I[Conferir os valores na prévia]
```

#### Incrementos do plano

| Incremento | Entrega | Critério de aceite |
|---|---|---|
| **A. Repetição pela fonte da banda (implementado)** | Reutilizar o Tablix e seu modo `Matrix`. Deixar a fonte do detalhe em branco gera uma ocorrência por padrão, mesmo que outras fontes estejam registradas. Selecionar uma fonte passa a repetir o detalhe pelos registros dessa fonte. Essa regra se aplica a qualquer conteúdo da banda. | Validar uma banda com texto e outra com matriz. Com três vendas e detalhe sem fonte, obter uma única matriz de R$ 51,50. Com duas lojas como fonte do detalhe, obter duas ocorrências. Com fonte ligada e vazia, obter zero detalhes por padrão e preservar o tratamento de ausência de registros. Repetir após salvar e reabrir em `.repx` e `.repjson`. |
| **B. Matriz do registro mestre (implementado)** | Permitir selecionar uma relação entre a banda e a fonte da matriz. Usar as linhas relacionadas após os filtros do conjunto e antes do agrupamento. Medição da banda, paginação e renderização devem receber a mesma seleção. Preservar uma ocorrência da banda por mestre inclusive quando o mestre tem vários filhos. | O mestre Central aparece uma vez e soma R$ 20,00. O mestre Norte aparece uma vez e soma R$ 31,50. Uma matriz geral no mesmo documento soma R$ 51,50. Um mestre sem vendas continua identificável e jamais recebe as vendas dos demais. Verificar também chaves ausentes e relação inválida. |
| **C. Paginação e interoperabilidade (implementado)** | Exercitar as duas configurações em matrizes altas e largas. Registrar no exportador RDL os escopos de repetição ou relação que ele ainda não representar. | Conferir dados, cabeçalhos e totais no Viewer, PDF e XLSX, incluindo quebras de página. Reabrir relatórios antigos e novos. Em RDL, preservar a configuração suportada e bloquear perda diagnosticada no modo estrito. |

**Aplicação do incremento A.** O detalhe sem fonte gera uma ocorrência também nos modelos anteriores. Para manter uma listagem por registro, selecione a fonte em **Detail dataset** no Designer ou use `.DetailDataSet("Sales")` em Code First. A matriz continua usando a fonte escolhida no Tablix. Uma fonte vinculada e vazia preserva o tratamento de ausência de registros. [Autoria no Designer](designer.md#criar-uma-matriz-na-banda-de-detalhe) · [Autoria em Code First](user-guide.md#matriz-consolidada-na-banda-de-detalhe)

**Aplicação do incremento B.** Uma matriz no detalhe pode selecionar uma relação do conjunto mestre. Os arquivos nativos preservam o vínculo. A exportação RDL sinaliza a perda da relação e o modo estrito rejeita a gravação. [Designer](designer.md#exibir-apenas-as-vendas-da-loja-atual) · [Code First](user-guide.md#matriz-com-as-vendas-do-registro-mestre)

#### Verificação do incremento C

O ensaio cruza produtos nas linhas e períodos nas colunas. No relatório consolidado, o detalhe sem fonte contém uma matriz. No relatório por mestre, cada loja imprime a matriz vinculada, e o rodapé imprime o consolidado. As duas matrizes excedem a área útil nos dois eixos.

```mermaid
flowchart LR
    A[Registros de vendas] --> B[Detalhe e matriz]
    B --> C[Páginas preparadas]
    C --> D[Viewer]
    C --> E[PDF]
    C --> F[XLSX]
    A --> G[Valores esperados por loja, produto e período]
    G --> H[Conferência das células, cabeçalhos e totais]
    D --> H
    E --> H
    F --> H
```

No navegador, o Viewer exibiu as seis páginas do consolidado e as 19 páginas do relatório por mestre. Os downloads continham, respectivamente, 51 e 157 linhas de texto ou dados. As quebras manuais após as páginas com células somaram cinco e 18 no XLSX. A conferência por produto, período e medida incluiu os totais de linhas, colunas e relatório. [Como reproduzir](user-guide.md#paginação-da-matriz-no-viewer-e-nos-arquivos-exportados) · [Limites do RDL](rdl-import.md)

### Como decidir o próximo investimento

- **Se a maior dor for migração**, medir por família de RDL quantos relatórios abrem, quantos preservam valores e quantos estão prontos para publicar. Registrar também tempo de ajuste manual e perdas detectadas. Corrigir primeiro a incompatibilidade que afetar mais documentos críticos.
- **Se a maior dor for consulta**, medir o tempo para localizar e copiar um valor, a conclusão por teclado e o tempo até o primeiro resultado em 100 e 1.000 páginas. Usar a mesma entrada e o mesmo ambiente para comparar versões.
- **Se a maior dor for operação em loja**, testar impressão e reimpressão com os dispositivos usados pelos pilotos. Medir falhas, legibilidade, corte e leitura de códigos. Um contrato de suporte por modelo de impressora é mais verificável que uma promessa genérica de compatibilidade.
- **Se a maior dor for escala**, medir tempo até a primeira página, pico de memória e tempo total por tipo de relatório e formato. Estender a exportação incremental onde a medição demonstrar benefício. [Experimento de JSON](plano-evolucao-tablix-viewer-exportacao-designer.md#4--exportação-por-página-e-leitura-incremental-das-fontes)
- **Se houver demanda por servidor**, confirmar com clientes quem administra permissões, agenda entregas e paga pela operação. Manter o SDK utilizável sem serviço central. A opção comercial a testar é suporte, migração assistida e operação gerenciada sobre o núcleo MIT.

**Decisão recomendada para o próximo ciclo.** Com a P0 implementada, selecionar os modelos dos três pilotos. Reservar o próximo incremento visível para ajuste e busca no Viewer. Adiar um servidor completo, dashboards generalistas e conversores universais até haver evidência de demanda. A proposta pressupõe que fornecedores de ERP e PDV sejam o público prioritário. Quantidade de clientes, disposição a pagar, equipe e datas de entrega ainda precisam de dados de negócio.

## Alcance da análise

- **Validação anterior à P0.** Build Release da solução no Windows com zero erros e zero avisos. Passaram 2.231 testes de 25 projetos, incluindo 43 do Viewer e 30 de integração SQL. Os quatro casos de filtro foram ensaios adicionais com dados do exemplo. A versão declarada no projeto é `0.2.0-alpha`. [Versão e metadados](../Directory.Build.props#L26)
- **Histórico local.** O ensaio de PDF anterior recuperou 60 de 60 códigos como texto no Omni e 0 de 60 no plugin PdfSimple da edição aberta. A conclusão se limita às revisões e ao plugin daquele estudo. A limitação de medida única do Omni descrita naquele momento já foi superada. [Metodologia do ensaio](comparativo-fastreport-opensource.md) · [Incrementos da matriz](plano-evolucao-tablix-viewer-exportacao-designer.md)
- **Concorrentes.** Fontes primárias dos fornecedores e projetos indicadas na matriz. A execução comparativa anterior usou FastReport Open Source. Os produtos comerciais foram avaliados por documentação. Os dados disponíveis não permitem classificar desempenho, custo total ou participação de mercado. A comparação de filtros usou os registros do exemplo como referência, sem execução em SSRS. Impressoras físicas e dispositivos móveis ficam para os pilotos.
