# Parâmetros no Designer

Etapas A e B implementadas. Consulte o [guia de autoria e execução](designer.md#criar-e-editar-parâmetros). A etapa A contempla navegação e autoria. A etapa B cobre integridade e execução. O objetivo é encontrar, configurar e testar parâmetros sem depender da largura da barra lateral.

## Diagnóstico e referências

Em `Components/ParametersList.razor`, a grade de quatro colunas contém cinco controles. O botão de exclusão cai na segunda linha. A largura mínima dos campos e as cinco opções em linha excedem a área disponível. Os controles alteram o modelo diretamente. Em `ReportDesigner.razor.cs`, a inclusão usa a contagem para escolher o nome e a remoção altera a coleção sem passar pelo histórico. Excluir Param2 quando existem Param1, Param2 e Param3 pode fazer a próxima inclusão sugerir Param3.

O [FastReport](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Data/ReportParameters/CreateParameter.html) lista os parâmetros em Dados e usa Propriedades. O [Report Builder](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/add-change-or-delete-available-values-for-a-report-parameter?view=sql-server-ver16) abre as propriedades pelo nó Parâmetros de Dados do Relatório. O [DevExpress Web](https://docs.devexpress.com/XtraReports/17567/web-reporting/end-user-report-designer-for-web/interface-elements/field-list) combina uma árvore com uma ação de edição.

## A. Navegação e autoria

Manter as guias Caixa de ferramentas e Dados. Em Dados, três grupos independentes com contagem, expansão e inclusão por botão. Manter acesso direto pelo menu Relatório → Parâmetros. O comando abre o grupo e leva o foco até ele. A busca filtra nome e rótulo sem alterar a ordem. Preservar a seleção do canvas e o arraste de campos.

```text
 Caixa de ferramentas | Dados
 [ Filtrar dados…           ]
 ▾ Fontes de dados (1)    [+]
   ▸ Vendas           6   [⚙]
 ▾ Parâmetros (2)         [+]
   DataInicio         [✎] [🗑]
   Data inicial · Data
   DataFim            [✎] [🗑]
   Data final · Data
 ▸ Variáveis (0)          [+]
```

Os símbolos representam ícones do catálogo. Usar cantos retos, botões sempre acessíveis, colunas reservadas para ações e reticências com texto completo disponível. Abrir pelo nome ou lápis. Usar lixeira com confirmação que identifica o parâmetro. Preservar a edição das variáveis em seção própria, sem misturar os dois conceitos.

### Editor responsivo

Usar o diálogo do Designer com rascunho independente, título identificando o parâmetro, uma coluna em telas estreitas e rodapé acessível. Exibir erros junto ao campo, focar o primeiro erro e devolver o foco ao fechar. Cancelar e Escape descartam o rascunho. Aplicar registra uma única operação no histórico. A inclusão não altera a coleção antes de aplicar.

| Guia | Conteúdo |
|---|---|
| Geral | Nome único, rótulo, tipo, obrigatório, oculto, múltiplo, aceita nulo e permite texto vazio. Exibir opções conforme o tipo e explicar a diferença entre ausência, nulo e vazio. |
| Valor padrão | Sem padrão, valor fixo com editor tipado ou expressão com fx. Reutilizar o editor de expressões e validar o contexto. |
| Valores disponíveis | Lista de valor e legenda, fonte de dados, campos de valor e legenda, parâmetro pai e campo de filtro para cascata. Usar seletores quando houver metadados. |

Preservar todas as propriedades de DesignerParameter. Ao abrir definições com valor literal e expressão ou lista e consulta simultâneos, mostrar as duas configurações e sua precedência real. Nunca apagar valores silenciosamente ao mudar o tipo ou alternar de guia.

```mermaid
flowchart TD
    D[Dados ou menu Relatório] --> P[Parâmetros]
    P --> E[Novo ou editar em rascunho]
    E --> V{Aplicar e validar}
    V -->|Erro| E
    V -->|Válido| H[Comando no histórico do documento]
    E -->|Cancelar| P
    P --> X[Excluir com confirmação]
    X -->|Confirmar| H
    H --> P
```

## B. Integridade e execução

- Verificar usos em expressões, valores padrão, consultas, filtros e cascatas antes de renomear ou excluir. Exibir locais afetados. Atualizar referências estruturadas reconhecidas em uma operação reversível. Avisar sobre SQL e scripts que exigem revisão manual. Evitar substituições globais de texto.
- Validar identificadores, tipos, referências ausentes e dependências circulares. Diferenciar campos não verificáveis de campos comprovadamente ausentes. Não executar consultas ou scripts ao abrir o editor.
- Rever valores lembrados em DocumentTab.ParameterValues após editar, desfazer e refazer. Invalidar valores incompatíveis e dependentes sem afetar outras abas. Distinguir valores da prévia e valores fornecidos pelo aplicativo.
- Manter a definição no Designer separada da coleta de valores na prévia e no Viewer. Respeitar parâmetros ocultos e a política de edição do host. Verificar ordem e listas em cascata com os mesmos dados no Designer e no Code First.

```mermaid
flowchart LR
    A[Designer] --> M[Definição do relatório]
    C[Code First] --> M
    M <--> F[REPX e REPJSON]
    M --> P[Prévia e Viewer]
    H[Valores e política do host] --> P
    P --> R[Execução]
```

## Critérios de aceite

- A cada etapa, testes de componente em inglês e validação no navegador em pt-BR e inglês. Documentação em português. Separar Razor, C# e CSS por componente.
- Painel de 180, 240 e 320 px, nomes longos, lista vazia e 50 parâmetros. Sem sobreposição, rolagem horizontal ou ação que dependa de passar o mouse. Testar teclado, foco, Enter, Espaço, Escape, Ctrl+Z e Ctrl+Y.
- Testar criação, cancelamento, edição e exclusão com restauração da ordem. Verificar texto, número, moeda, data e booleano, listas, múltiplos valores, expressões, parâmetros ocultos e cascatas.
- Reabrir REPX e REPJSON e comparar com Code First. Validar prévia do exemplo de vendas com DataInicio e DataFim e um caso com dependência Estado → Cidade. Confirmar que um relatório sem parâmetros continua abrindo diretamente.

## Validação da etapa B

- No navegador em pt-BR, o exemplo de vendas refletiu a renomeação de DataInicio no cabeçalho, inclusive após desfazer e refazer. A prévia respeitou a opção de lembrar valores e voltou a pedir dados após a edição.
- No navegador em inglês, o relatório em branco abriu a prévia sem solicitar parâmetros. Com 50 nomes longos, as linhas e ações couberam nos painéis de 180, 240 e 320 px. A exclusão pelo teclado e o desfazer restauraram a contagem.
- Para verificar a cascata no navegador, os parâmetros State e City usaram respectivamente Cliente e Produto da fonte Vendas em memória. A troca do cliente descartou a seleção inválida e exigiu uma nova escolha. A configuração Estado → Cidade com pai múltiplo e os valores fixos da aplicação foram verificados em testes automatizados.
- Os testes cobrem o retorno de padrões múltiplos tipados por REPX e REPJSON e a validação de referências e tipos no Designer e no Code First. Os testes de vínculos SQL verificam as referências, sem conexão a um banco externo.
