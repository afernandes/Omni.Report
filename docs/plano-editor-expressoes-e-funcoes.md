# Expressões no Designer e funções C# da aplicação

As entregas 1A, 1B e 2 abrangem a validação, o teste no contexto da banda e o registro de funções da aplicação. O item 1B detalha o [item 25 do roadmap](../ROADMAP.md). A autorização para compilar C# gravado no relatório segue a [decisão sobre Roslyn](adr/0001-confianca-na-execucao-de-csharp.md).

## 1A · Validação e catálogo

Antes da entrega, o diálogo contava chaves nos textos interpolados, o comando de validação do relatório usava outro validador e o catálogo do Monaco era declarado no Designer. Com isso, `Total {Fields.Total + }` podia passar pela verificação, enquanto sugestões como `Length('Omni')` falhavam ao executar. [Diálogo](../src/Blazor/Reporting.Designer.Blazor/Components/ExpressionEditorDialog.razor.cs) · [Validador](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ExpressionValidator.cs)

```mermaid
flowchart LR
    A[Texto ou propriedade em edição] --> B{Tipo de conteúdo}
    B -->|Texto| C[Percorrer os trechos interpolados]
    B -->|Fórmula| D[Compilar a expressão]
    C --> D
    D --> E[Conferir nomes no contexto e indicar trecho]
    E --> F[Editor e validação do relatório]
    G[Catálogo de funções do motor] --> F
    G --> H[Sugestões do Monaco e exemplos documentados]
```

- Usar as mesmas regras de leitura de texto interpolado do renderizador, incluindo textos literais, chaves escapadas, formatos e separadores dentro de strings. A validação sintática não executa funções nem consulta fontes.
- Compartilhar nome, categoria, assinatura, descrição e exemplo executável das funções oferecidas. Preservar os nomes que o motor já aceita. Conferir a semântica dos exemplos, inclusive a posição inicial de funções de texto como `Mid`.
- Exibir o trecho inválido no diálogo e identificar o elemento ou a propriedade no comando de validação do relatório. Integrar os diagnósticos à localização do Designer.
- **Aceite.** Um teste executa cada exemplo do catálogo. Um template com dois trechos aponta o segundo quando apenas ele é inválido. Texto literal e chaves escapadas continuam válidos. Validar uma função da aplicação não a invoca.

## 1B · Teste no contexto da banda

Antes da entrega, o editor reunia os campos de todas as fontes em uma única linha fictícia. O teste agora usa o registro de fontes, os parâmetros tipados e as relações mestre-detalhe da prévia. [Preparação da prévia](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.cs) · [Fonte mestre-detalhe](../src/DataSources/Reporting.DataSources/MasterDetailDataSource.cs)

```mermaid
flowchart TD
    A[Autor aciona Testar] --> B[Resolver banda, fonte, parâmetros e cultura]
    B --> C{Há dados disponíveis para o contexto?}
    C -->|Sim| D[Selecionar registro e mestre quando aplicável]
    C -->|Fonte sem dados de prévia| E[Identificar a amostra simulada da fonte]
    D --> F[Avaliar no contexto selecionado]
    E --> F
    F --> G[Mostrar resultado, origem e escopo disponível]
```

- Começar pelo primeiro registro da fonte correspondente e permitir selecionar outro mestre quando a região depender dele. Campos com o mesmo nome em duas fontes devem respeitar a banda ou região selecionada.
- Usar os parâmetros efetivos e a cultura do relatório. Distinguir dados reais, amostra simulada e falha de leitura. Uma banda sem fonte continua apta a avaliar parâmetros e funções independentes de linha.
- Consultar dados quando o autor acionar o teste. Limitar a amostragem, respeitar cancelamento e descartar resultados de uma seleção anterior. Se uma expressão depender de um total de página ou de grupo que a amostra não permite calcular, informar qual contexto falta.
- **Aceite.** Exercitar duas lojas com vendas e campos homônimos, uma loja sem vendas e mudança de mestre. Para a mesma loja e os mesmos parâmetros, a expressão deve coincidir com a prévia. Conferir os estados de fonte vazia, erro de leitura e valor realmente nulo.

## 2 · Funções C# registradas pelo host

O motor já entrega as chamadas `Code.*` a um resolvedor por requisição. A proposta é tornar os métodos publicados pela aplicação descobríveis e tipados, tanto com injeção de dependências quanto em Code First puro. [Requisição de paginação](../src/Reporting.Layout/PaginationRequest.cs) · [Entrada do Code First](../src/Reporting.CodeFirst/Report.cs)

```mermaid
flowchart LR
    H[Host ou aplicação Code First] --> R[Registro de funções tipadas]
    R --> M[Assinaturas e descrições no Designer]
    R --> P[Avaliador da execução]
    P --> T[Teste da expressão]
    P --> V[Preparação para Viewer e exportação]
    X[Resolvedor explícito de código embutido] --> P
```

- Oferecer registro fluente de delegates com nome, categoria e descrição. Obter os tipos da assinatura e publicar somente as funções explicitamente registradas. Uma referência como `Code.NetAmount(Fields.Gross, Fields.Discount)` permanece serializável. O delegate pertence à aplicação.
- Expor a mesma configuração ao Designer, ao Code First, à paginação direta e aos sub-relatórios. O registro precisa ter escopo definido pelo host e suportar execuções concorrentes com configurações diferentes.
- **Coexistência aprovada.** Uma chamada a um nome registrado usa a função do host. Nomes restantes seguem para o resolvedor previamente configurado para a requisição. Uma assinatura inválida de um nome registrado gera diagnóstico e encerra aquela chamada. Rejeitar duplicatas do mesmo nome no registro inicial mantém a resolução previsível. O registro de funções não ativa a compilação de código do arquivo.
- **Aceite.** Registrar uma função decimal sem o pacote Roslyn, descobrir sua assinatura no Designer e obter o mesmo valor no teste, na prévia e no relatório gerado por Code First. Cobrir argumentos inválidos, duplicatas, coexistência com o resolvedor e duas requisições simultâneas com registros distintos.

## Verificação da entrega

Executar as suítes de expressões, Designer, paginação e Code First e verificar a integração com o resolvedor Roslyn existente. No navegador, conferir a indicação do trecho inválido, alternar entre duas lojas e comparar o teste com o valor da prévia. Conferir os textos visíveis nos catálogos de inglês e pt-BR. Documentar em português o registro no host e em Code First, com exemplos de código em inglês.
