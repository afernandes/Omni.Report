# Etapa 3 do ReportViewer — parâmetros e navegação para o detalhe

O operador de um ERP deve conseguir restringir um relatório por região e loja, conferir o resultado no PDF e abrir as vendas que explicam uma célula da matriz. A aplicação que incorpora o Viewer continua responsável por fornecer os dados e decidir quais relatórios de detalhe podem ser abertos. [Critérios do roadmap](proximas-funcionalidades-pos-tablix.md#ordem-de-entrega-e-critérios-de-aceite)

## Fluxo do leitor

### Revisão aprovada da entrada de parâmetros

| Contexto | Entrega | Critério de aceite |
|---|---|---|
| Execução | O botão de execução abre o diálogo quando há filtros editáveis. Um documento preparado abre diretamente. Com todos os parâmetros fixos ou ocultos, a aplicação prepara o documento uma vez. | Cancelar conserva documento, página e filtros aplicados. Aplicar só fecha o diálogo depois de uma execução bem-sucedida. |
| Integração com o ERP | O valor inicial pode ser editado. O valor fixo fornecido pela aplicação prevalece na consulta de opções e na preparação. O integrador pode exibi-lo como somente leitura. | A loja fixa restringe os filtros dependentes e a execução. Um relatório com todos os valores ocultos dispensa a apresentação de campos. |
| Edição | Compartilhar os editores escalares com o Designer. Agrupar campos por assunto e reservar rolagem para a lista de campos. | Conferir datas e valores decimais em português, a seleção múltipla, o teclado e os botões de ação em 390 px. |

```mermaid
flowchart LR
    A[Abrir] --> B{Documento pronto?}
    B -->|Sim| V[Leitura]
    B -->|Não| C{Tem filtro editável?}
    C -->|Não| E[Preparar com valores do sistema]
    C -->|Sim| R[Executar]
    R --> D[Diálogo de parâmetros]
    V -->|Parâmetros| D
    D -->|Cancelar| O[Restaurar estado anterior]
    D -->|Aplicar e executar| E
    E -->|Sucesso| V
```

```mermaid
flowchart TD
    A[Relatório exibido] --> B[Editar região e loja]
    B --> C[Atualizar opções dependentes]
    C --> D[Aplicar parâmetros]
    D --> E{Preparação concluída?}
    E -->|Sim| F[Exibir a nova execução]
    E -->|Falha| G[Manter documento anterior e permitir nova tentativa]
    F --> H[Exportar o mesmo recorte para PDF]
    F --> I[Abrir célula da matriz]
    I --> J[Aplicação resolve o destino e os parâmetros]
    J --> K[Conferir os lançamentos]
    K --> L[Voltar à página e ao zoom de origem]
```

## Contextos e entregas

| Contexto | Responsabilidade | Como conferir |
|---|---|---|
| **3A · Parâmetros e execução** | O Viewer oferece um diálogo de execução a quem fornecer os metadados e o serviço de execução. Reaproveitar o modelo de parâmetros e a resolução de opções por consulta e por dependência. Separar valores em edição dos valores aplicados. A aplicação recebe um conjunto consistente ao preparar o novo documento. | Trocar a região atualiza as lojas e remove uma seleção que ficou inválida. Enquanto o operador edita ou após uma falha, a exportação continua usando a última execução concluída. Um resultado assíncrono antigo não substitui o atual. |
| **3B · Escopo da célula e destino** | Usar a ação de detalhe já existente no modelo. A célula da matriz leva as chaves do mestre e dos grupos pertinentes ao relatório autorizado pela aplicação. A ação deve identificar a mesma seleção para todos os lançamentos da interseção. Valores divergentes ou ausentes não devem ampliar o recorte. | Dados com o mesmo produto e período em duas lojas produzem listas distintas. Os lançamentos do detalhe somam o valor da célula. A célula sem lançamentos não oferece detalhe. O resultado é o mesmo em uma página de continuação. |
| **3C · Navegação e integração com o host** | O Viewer torna as células com ação acessíveis por teclado. Guardar a execução, a página, a seção e o zoom antes de abrir o detalhe. Voltar restaura a origem e libera documentos temporários que já podem ser descartados. As entradas existentes `Report` e `PreparedReport` continuam disponíveis. | Abrir detalhe em uma página posterior, retornar ao mesmo ponto em zoom manual e repetir em `Fit page`. Destino indisponível conserva o documento de origem. Exportar ou imprimir opera sobre o documento que o leitor está vendo. |

## Contratos existentes a aproveitar

- O núcleo já descreve tipo, obrigatoriedade, múltiplos valores e listas dependentes em `ReportParameter` e `ParameterAvailableValues`. O provedor de opções já aceita o conjunto de parâmetros e cancelamento. [Modelo](../src/Reporting.Core/Parameters/ReportParameter.cs) · [Resolução de opções](../src/DataSources/Reporting.DataSources/ParameterValueResolver.cs)
- `ElementAction.ToDrillthrough` já contém o nome do relatório e os mapeamentos de parâmetros. O Code First e o Designer já permitem declarar a ação no elemento. O trabalho no layout é transportar o destino resolvido no escopo da célula até a página preparada. [Ação](../src/Reporting.Core/Elements/Actions/ElementAction.cs) · [Renderização da matriz](../src/Reporting.Layout/Internal/Tablix/TablixRenderer.cs)
- O Viewer já recebe um documento preparado emprestado e exporta as páginas desse documento. As novas execuções precisam ter propriedade e descarte definidos, inclusive em cancelamento, retorno e troca de relatório. [Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs) · [Documento preparado](../src/Reporting.Layout/PreparedReport.cs)

## Validação de ponta a ponta

1. Montar um exemplo de vendas com duas regiões, lojas, produtos e períodos compartilhados. Usar dados conhecidos para conferir cada recorte.
2. No navegador, trocar região e loja, aplicar, verificar as vendas exibidas e extrair as linhas e os totais do PDF baixado pelo Viewer.
3. Abrir uma célula pelo teclado, conferir as chaves e os valores dos lançamentos, voltar e comparar página, seção e modo de zoom com a origem.
4. Testar respostas fora de ordem, lista vazia, preparação rejeitada, destino indisponível e liberação das páginas temporárias. Exercitar os fluxos existentes de leitura, exportação e impressão em testes de regressão.

Na validação inicial do exemplo **25 · Interactive sales**, o Chromium exportou dois resumos de quatro páginas. Com a região em edição, o primeiro ainda continha as 48 células de Curitiba. Após aplicar Manaus, as 48 células do segundo PDF corresponderam aos registros dessa loja. Na página 2, a célula do produto P01 no período M04 abriu dois lançamentos, de 401,41 e 401,42. A soma de 802,83 coincidiu com o valor da matriz. O retorno pelo botão do Viewer restaurou a mesma página em 150% e em ajuste à página. [Exemplo executável](../samples/Reporting.Samples.BlazorServer/Components/Pages/InteractiveSalesPage.razor)

Na revisão do diálogo, a prévia de Manaus foi executada a partir de 1º de abril de 2026 com valor mínimo de 401,42 por lançamento. O detalhe de P01/M04 e o PDF contiveram apenas o lançamento de 401,42. Cancelar a edição manteve a página e os valores aplicados. Um segundo cenário, com 27 campos em dois grupos e tela de 390 px, manteve o rodapé visível durante a rolagem, sem rolagem horizontal. O cenário de ERP abriu a matriz diretamente e permitiu consultar o nome da loja fixa.
