# Expressões no Designer e funções C# da aplicação

As entregas 1A, 1B e 2 abrangem a validação, o teste no contexto da banda e o registro de funções da aplicação. O item 1B detalha o [item 25 do roadmap](../ROADMAP.md). A autorização para compilar C# gravado no relatório segue a [decisão sobre Roslyn](adr/0001-confianca-na-execucao-de-csharp.md).

**Situação após o [PR #325](https://github.com/afernandes/Omni.Report/pull/325).** As etapas 1A, 1B e 2 foram integradas à `main`. A próxima entrega proposta é o [item 3, C# embutido no relatório](#3--c-embutido-no-relatório). A implementação do item 3 aguarda aprovação.

**Alternativa em avaliação.** O [estudo de Lua e provedores de script](#lua-e-provedores-de-script-para-o-item-3) propõe Lua como primeira linguagem de autoria pelo usuário. A decisão afeta o formato e a ordem de implementação do item 3.

## 1A · Validação e catálogo

Antes da entrega, o diálogo contava chaves nos textos interpolados, o comando de validação do relatório usava outro validador e o catálogo do Monaco era declarado no Designer. Com isso, `Total {Fields.Total + }` podia passar pela verificação, enquanto sugestões como `Length('Omni')` falhavam ao executar. [Diálogo](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Editor/ExpressionEditorDialog.razor.cs) · [Validador](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Editor/ExpressionValidator.cs)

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

## 3 · C# embutido no relatório

O autor deve conseguir escrever um método no relatório, descobrir em qual bloco e linha ele falhou e testar uma chamada com os dados da banda quando o host autorizar aquela definição. Por exemplo, um bloco declara `public decimal NetAmount(decimal gross, decimal discount) => gross - discount;`. A caixa de texto usa `{Code.NetAmount(Fields.Gross, Fields.Discount):N2}`. Esse relatório pode ser salvo com o método em REPX ou REPJSON. No item 2, a implementação do método pertence à aplicação.

### Ponto de partida

| O que existe na main | Consequência para a entrega |
| --- | --- |
| O resolvedor concatena o texto dos blocos. O compilador acrescenta uma classe auxiliar e entrega os erros em uma mensagem única. [Criação do resolvedor](../src/Expressions/Reporting.Expressions.Roslyn/RoslynCode.cs) · [Compilador e invocação](../src/Expressions/Reporting.Expressions.Roslyn/RoslynCodeEvaluator.cs) | Para navegar até o erro, é preciso preservar a identidade do bloco e sua posição no texto original. |
| O avaliador escolhe o primeiro método com o nome solicitado. Um nome ausente retorna `null`, argumentos excedentes são ignorados e certas conversões inválidas acabam no valor padrão do tipo. O retorno para método ausente já tem teste de compatibilidade. [Testes do contrato existente](../tests/Expressions/Reporting.Expressions.Roslyn.Tests/RoslynCodeTests.cs) | Uma chamada incorreta pode aparecer como campo vazio ou valor zero. A mudança de semântica precisa ser explícita para consumidores atuais. |
| O painel de propriedades mostra um campo de texto e todas as linguagens do modelo, inclusive Visual Basic. O teste e a prévia recebem o registro de funções do host. [Painel](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGrid.razor) · [Teste da expressão](../src/Blazor/Reporting.Designer.Blazor/Features/Expressions/Editor/ReportDesigner.Expressions.cs) | O Designer precisa conhecer as capacidades do host e usar a mesma autorização no teste e na prévia. |

```mermaid
flowchart TD
    A[Editar método e aplicar ao documento] --> B[Obter versão exata da definição]
    B --> C{Provedor disponível e versão autorizada pelo host?}
    C -->|Não| D[Preservar o texto e explicar a indisponibilidade]
    C -->|Sim| E[Validar os blocos e listar diagnósticos e assinaturas]
    E -->|Erro| F[Abrir o bloco na linha e coluna indicadas]
    E -->|Válido| G[Testar a chamada na banda ou abrir a prévia]
    G --> H[Usar a mesma regra de resolução na geração final]
    F --> A
```

### 3A · Diagnósticos e resolução de métodos

- Acrescentar ao pacote Roslyn opcional uma operação de validação que devolva bloco, identificador do diagnóstico, severidade, mensagem, linha e coluna a partir de 1. Analisar a compilação sem carregar o assembly, criar instâncias ou invocar métodos. Um erro em um segundo bloco aponta para esse bloco, mesmo quando ele chama um método do primeiro.
- Disponibilizar resolução estrita. Procurar o nome com a mesma capitalização, conferir a quantidade de argumentos e comparar os tipos. Preferir uma correspondência exata a uma conversão permitida. Em empate, mostrar as assinaturas candidatas. Distinguir método ausente, aridade incorreta, argumento incompatível, ambiguidade e exceção lançada pelo método. Um método que legitimamente retorna `null` continua produzindo um resultado válido.
- **Decisão de compatibilidade proposta.** Usar a resolução estrita na integração nova do Designer e oferecê-la explicitamente ao Code First. Preservar a assinatura e o comportamento das chamadas existentes a `RoslynCode.CreateResolver(...)` e `RoslynCodeEvaluator`. Documentar como migrar. Preservar a precedência da função registrada pelo host no item 2.
- **Aceite.** Cobrir erro de compilação no segundo bloco, método inexistente, argumento a mais e a menos, tipo incompatível, `null`, sobrecarga exata e ambígua e erro dentro de um método válido. Confirmar que validar não executa inicializadores e que os testes do caminho legado continuam passando.

### 3B · Editor de código e capacidades do host

- A guia **Código** usa o Monaco local, identifica o módulo em edição e oferece **Validar código**. As edições entram no histórico do documento e no mesmo comando **Salvar** do layout. Uma edição posterior invalida os diagnósticos anteriores.
- Oferecer também a entrada **Relatório → Código**. O autor poderá criar o primeiro bloco sem desenhar um componente na página, reabrir os blocos existentes e editar suas funções. No editor **fx**, o grupo **Funções do relatório** deverá mostrar os métodos públicos disponíveis com assinatura e inserção `Code.Nome(...)`. Obter os nomes sem invocar métodos do usuário. Se o host publicar uma função de mesmo nome, indicar a origem que terá precedência.
- Mostrar uma lista acessível de erros e avisos. Selecionar um erro de compilação abre o bloco e posiciona o cursor. Um erro em `Code.NetAmount(...)` na expressão identifica a chamada e as assinaturas esperadas. Manter o acesso por teclado e a lista de diagnósticos no editor alternativo quando o Monaco estiver indisponível.
- Informar quais linguagens o host consegue validar e executar. A primeira entrega implementa C#. Um bloco Visual Basic existente conserva texto e linguagem ao abrir e salvar. Com o provedor ausente ou a execução indisponível, o Designer explica o motivo e permite preservar o documento. Os estados e comandos terão textos em inglês e pt-BR.
- **Aceite.** No navegador, introduzir um erro na linha 2 do segundo bloco, abrir a posição indicada, corrigir e revalidar. Verificar Cancelar, Aplicar e Desfazer. Reabrir definições REPX e REPJSON com C# e com Visual Basic preservado.
- Na importação RDL, preservar também o código de nível de relatório em um módulo Visual Basic de `ReportDefinition.Scripts`. A importação continua sem conceder permissão de execução. [Importador RDL](../src/Reporting.Serialization/RdlImporter.cs)

### 3C · Teste, prévia e geração autorizada

- Expor um ponto opcional pelo qual a aplicação fornece as capacidades e autoriza a versão exata da definição antes de acionar o Roslyn. Reaproveitar a integração do Designer, do Code First e da paginação. Os projetos do Designer e do motor básico continuam utilizáveis sem referenciar o compilador.
- Em Code First, oferecer um método fluente para declarar o bloco na própria definição. O método gera o mesmo `ReportScript` criado pelo Designer e poder ser usado por quem apenas cria e salva o arquivo.
- Construir teste e prévia a partir da mesma definição imutável que o host autorizou. Alterar o conteúdo exige nova decisão do host. Um arquivo reaberto, um sub-relatório ou uma execução concorrente não herda a autorização de outro conteúdo. Um resultado preparado pode ser visualizado ou exportado sem recompilar o método. Manter o evento de ativação da ADR e descartar os recursos de compilação ao fim da execução.
- **Aceite funcional.** Adaptar o exemplo 15, que hoje passa o código de uma constante diretamente ao resolvedor, para demonstrar o bloco salvo, reaberto e autorizado. Com valores 125 e 15 e cultura pt-BR, verificar `110,00` no teste da banda, na prévia e no PDF. Testar a mesma chamada pela entrada Code First e uma colisão com função registrada pela aplicação. [Exemplo atual](../samples/Reporting.Samples.CodeFirst/Program.cs) · [Política de confiança](adr/0001-confianca-na-execucao-de-csharp.md)
- **Aceite de autorização.** Após autorizar a versão original, editar o corpo do método e confirmar que o rascunho não executa com a autorização anterior. Alternar definições e sub-relatórios autorizados e não autorizados no mesmo host, inclusive em paralelo. Cobrir também a aplicação sem o pacote Roslyn.

### Revisão de segurança antes da implementação

No FastReport Open Source, o FRX identifica a linguagem em `Report/@ScriptLanguage` e pode conter o fonte no elemento XML `ScriptText`. Ao lê-lo, o motor restaura o texto. Na preparação, ele chama o compilador quando necessário e executa o relatório. O exemplo oficial *Interactive Matrix* mostra o fonte e as referências a eventos no mesmo arquivo. A validação de script para web depende da configuração. A semelhança pretendida para o Omni.Report é a experiência do autor ao escrever e descobrir funções. [Exemplo FRX](https://github.com/FastReports/FastReport/blob/108b42876f1dc9ccd89ebc9302474644f41ab289/Demos/Reports/Interactive%20Matrix.frx#L2-L37) · [Gravação](https://github.com/FastReports/FastReport/blob/108b42876f1dc9ccd89ebc9302474644f41ab289/FastReport.Base/Report.cs#L1925-L1930) · [Leitura](https://github.com/FastReports/FastReport/blob/108b42876f1dc9ccd89ebc9302474644f41ab289/FastReport.Base/Report.cs#L1225-L1235) · [Preparação](https://github.com/FastReports/FastReport/blob/108b42876f1dc9ccd89ebc9302474644f41ab289/FastReport.Base/Report.cs#L2574-L2592) · [Configuração de segurança web](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Utils.Config.ScriptSecurityProperties.html)

No Omni.Report, REPX preserva o fonte como texto em CDATA e REPJSON usa uma string. Esses formatos aceitam um programa legítimo e também um programa modificado. A criação do resolvedor atual do Roslyn já carrega o assembly e pode instanciar a classe. Uma operação de validação do editor precisa de um caminho próprio que termine nos diagnósticos. Um `AssemblyLoadContext` coletável facilita o descarte. O código carregado recebe as permissões do processo. [Gravação REPX](../src/Reporting.Serialization/Internal/RepxWriter.cs) · [Leitura REPJSON](../src/Reporting.Serialization/Internal/RepJsonReader.cs) · [Avaliador Roslyn](../src/Expressions/Reporting.Expressions.Roslyn/RoslynCodeEvaluator.cs) · [Garantias do runtime .NET](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.loader.assemblyloadcontext?view=net-10.0)

| Operação | Regra proposta e verificação de aceite |
| --- | --- |
| Abrir, editar e salvar | Preservar fonte e linguagem como dados. Renderizar o texto do autor e as mensagens como texto na interface. Testar que abrir, listar sugestões e salvar não executam métodos nem inicializadores. |
| Validar um rascunho | Separar os diagnósticos estáticos da criação do resolvedor. Respeitar as capacidades do host, limitar tamanho e concorrência e descartar resultados de rascunhos anteriores. Validar nunca concede autorização para executar. |
| Testar, pré-visualizar e gerar | Autorizar no servidor a mesma versão imutável que será usada, dentro do escopo da aplicação ou do cliente. Um catálogo controlado pode guardar o hash aprovado ou verificar uma assinatura de publicador confiável. Nome de arquivo, senha ou hash vindo do próprio documento não comprovam origem. Um filho com código próprio requer decisão para seu conteúdo. |
| Abrir relatórios de usuários finais | A configuração padrão oferece fórmulas declarativas e apenas as funções do host adequadas àquele público. Recomenda-se executar C# no processo principal somente para definições de origem confiável. Caso o produto exija executar rascunhos de terceiros, planejar separadamente um executor com isolamento do sistema operacional, privilégios mínimos e limites de recursos. |

**Aceite de ponta a ponta.** Um autor cria uma função na área **Código**, encontra sua assinatura em **fx** e salva o arquivo. A mesma definição autorizada produz o resultado esperado na prévia. Uma cópia modificada fora do Designer continua abrindo para inspeção e permanece sem permissão de execução no servidor.

### Ordem de entrega e limites

A sequência proposta é 3A → 3B → 3C. A primeira entrega pode ser revisada com testes de API. A segunda exige validação no navegador. A terceira fecha o fluxo entre autoria, arquivo e saída. Código, exemplos de código e testes em inglês, documentação de uso e migração em português. Os eventos de layout como `BeforePrint`, C# livre em qualquer fórmula e a execução de VB.NET seguem como possibilidades futuras com critérios de produto próprios.

## Lua e provedores de script para o item 3

**Recomendação para aprovação.** Manter NCalc para as expressões de campos e medidas e as funções C# já registradas pelo host. Oferecer Lua como primeiro pacote opcional para funções que o autor escreve no relatório. Reaproveitar a área **Relatório → Código** e o catálogo **fx** para qualquer provedor instalado. Manter o caminho Roslyn existente para aplicações que o habilitam. A integração de C# nesse novo editor e um eventual provedor Python poderão ser entregues separadamente.

### O que foi verificado

Em uma aplicação temporária .NET 10 no Windows, o MoonSharp 2.0.0 executou uma função com um inteiro e retorno textual, com `CoreModules.None`. O teste carregou o fonte e verificou que a função só passou a existir no estado Lua após a inicialização explícita do módulo. Um adaptador de teste usou o `PaginationRequest.CodeFunctionResolver` da revisão `b46e19b`. A expressão `{Code.DeliveryLabel(Fields.Quantity)}` gerou `Backorder` e `Ready` nas duas linhas paginadas. O teste de expressão da banda na segunda linha também retornou `Ready`. O ensaio cobre o caminho de execução síncrona no motor. A experiência no navegador, a persistência de um novo idioma, o desempenho em volume e o isolamento de código de terceiros requerem validações próprias.

```lua
function DeliveryLabel(quantity)
    if quantity == 0 then return "Backorder" end
    return "Ready"
end
```

### Contrato de integração proposto

| Parte | Responsabilidade |
| --- | --- |
| Documento | Gravar fonte e um identificador estável de linguagem, com versão do contrato de script. Nos arquivos anteriores, manter o significado de `CSharp`, `VisualBasic` e do idioma omitido. Abrir e salvar um bloco desconhecido preservando seu conteúdo. Hoje os leitores chamam `Enum.Parse<CodeLanguage>`, o que exige uma mudança antes de gravar `lua`. Um leitor antigo pode precisar de atualização para abrir um novo arquivo com Lua. [REPX](../src/Reporting.Serialization/Internal/RepxReader.cs) · [REPJSON](../src/Reporting.Serialization/Internal/RepJsonReader.cs) |
| Host | Registrar provedores opcionais por identificador e definir quem pode criar, testar e executar scripts. A origem do arquivo ou um campo do documento não ativa um provedor. Para a primeira versão, escolher uma linguagem de autoria por novo relatório reduz ambiguidades. Preservar blocos legados ao abrir relatórios existentes. |
| Provedor | Informar capacidades, analisar o fonte, devolver diagnósticos com posição e descrever funções exportadas sem inicializar o módulo. Preparar e invocar apenas na execução autorizada. Definir um contrato pequeno para argumentos e resultados, incluindo nulos, datas e precisão. Lua tem tipagem dinâmica, portanto os tipos exibidos no editor devem vir de um contrato declarado quando não forem conhecidos. |
| Designer e Code First | Criar o mesmo bloco por ambos os caminhos. No editor, oferecer apenas os provedores habilitados para autoria. Mostrar a origem da sugestão em **fx**. Manter a chamada `Code.Nome(...)` e a precedência das funções publicadas pela aplicação. |
| Paginação | Preparar uma vez fora do caminho de cada célula. Isolar estado mutável por execução, definir a reinicialização em relatórios de duas passagens e assegurar resultados reproduzíveis entre teste, prévia e exportação. Em um executor separado, medir o custo de comunicação por linha antes de adotar o desenho. |

### Escolha do interpretador e limites

- **MoonSharp.** Implementação gerenciada, compatível com a maior parte de Lua 5.2, com chamada síncrona adequada ao resolvedor atual. Foi o candidato exercitado. O mapeamento padrão de `System.Decimal` para `number` pode perder precisão. Manter regras monetárias em funções C# tipadas ou projetar operações decimais explícitas que preservem arredondamento bancário e conciliação de centavos. Evitar conversão monetária implícita. [Características](https://www.moonsharp.org/about.html) · [Mapeamento de tipos](https://www.moonsharp.org/mapping.html) · [Módulos e restrições](https://www.moonsharp.org/sandbox.html)
- **Lua-CSharp.** Alternativa gerenciada para comparar custo de chamadas, integração com o paginador síncrono e controle de execução. A documentação distingue contagem de instruções de limites de memória por interpretador. **NLua/KeraLua** é uma opção se a compatibilidade com o runtime Lua nativo justificar distribuir e validar bibliotecas nativas por plataforma. [Lua-CSharp](https://github.com/nuskey8/Lua-CSharp) · [NLua](https://github.com/NLua/NLua)
- **Confiança e recursos.** Para scripts do relatório, expor somente operações aprovadas e os valores da chamada. Não disponibilizar arquivos, rede, carregamento de módulos externos, reflexão ou objetos de serviço do host. Limitar tamanho, instruções, tempo, concorrência e volume do resultado para o relatório completo. O orçamento da máquina virtual não impõe por si só limites rígidos de memória nem interrompe código do host. Para executar automaticamente contribuições não confiáveis em servidor compartilhado, prever um processo com restrições do sistema operacional e limites de CPU e memória. Aplicar a política ao teste da banda e à prévia também. [Corrotinas preemptivas no MoonSharp](https://www.moonsharp.org/coroutines.html) · [Controles de execução no Lua-CSharp](https://github.com/nuskey8/Lua-CSharp)

### Sequência caso Lua seja aprovada

1. Definir o contrato dos provedores e dos arquivos. Comprovar ida e volta de C#, VB e de uma linguagem desconhecida em REPX e REPJSON.
2. Entregar o provedor Lua opcional e a autoria pelo Designer e pelo Code First. Verificar assinatura, diagnóstico por linha, cancelamento e valores nulos. Usar uma função criada no editor, fechar e reabrir o arquivo e conferir o mesmo valor na banda, na prévia e no PDF.
3. Antes de liberar a execução por clientes externos, medir um relatório representativo em uma e duas passagens com scripts por linha. Verificar orçamento por relatório, concorrência entre clientes, política monetária e, no caso compartilhado, o executor isolado. A escolha definitiva de biblioteca depende dessas evidências.

### LSP e DAP no Designer

Para a primeira entrega com ferramentas de edição e depuração, a combinação recomendada é **Monaco + LuaLS para edição e MoonSharp + seu adaptador DAP para execução**. O LSP atende navegação, assinaturas e diagnósticos do código Lua. O DAP controla uma execução específica e depende da máquina virtual escolhida. O provedor deve poder anunciar essas duas capacidades independentemente. Uma instalação que apenas gera relatórios dispensa ambos os serviços.

| Experimento temporário em .NET 10 e Windows | Resultado observado |
| --- | --- |
| LuaLS 3.19.2, configurado para Lua 5.2, com dois documentos e anotações de parâmetro e retorno | O pedido LSP de informação sobre a chamada devolveu `DeliveryLabel(quantity: integer) → string`. Ir para a definição retornou a linha 3 do arquivo que declarou a função. [Anotações do LuaLS](https://luals.github.io/wiki/annotations/) |
| MoonSharp 2.0.0 com `MoonSharp.Debugger.VsCode` 2.0.0, ligado ao `ReportPaginator.TestExpressionAsync` | O adaptador confirmou o breakpoint na linha 5. A pilha e as variáveis locais mostraram a função em execução e `quantity = 2`, valor da linha da banda. Avançar parou na linha 8. Continuar concluiu o teste com `Ready`. O cliente enviou também o campo de linhas usado por essa versão do adaptador. [Adaptador testado](https://github.com/moonsharp-devs/moonsharp/blob/v2.0.0.0/src/MoonSharp.VsCodeDebugger/DebuggerLogic/MoonSharpDebugSession.cs) |

Os testes usaram clientes de protocolo, arquivos temporários e comunicação local. Para o Designer Blazor, ainda falta conectar o navegador, mapear cada bloco salvo no relatório para um documento da sessão e oferecer os comandos de depuração. O editor atual carrega o Monaco localmente via AMD e tem completions próprios para expressões NCalc. Conferir a compatibilidade do cliente LSP com esse carregamento antes de alterar os recursos distribuídos. As sugestões de `Code.*` dentro de **fx** continuam a vir do catálogo do Omni.Report. O workspace Lua deve conhecer somente os módulos e as funções disponibilizados pelo host. [Integração atual do Monaco](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/monaco-host.js) · [Integração de clientes LSP com Monaco](https://github.com/TypeFox/monaco-languageclient)

**Alternativa de runtime.** O Lua-CSharp já tem no repositório um adaptador DAP com suporte a fontes em memória e sessões por streams. Em 10/12/2026, esse código era posterior à tag `v0.5.8`; a consulta ao NuGet público não encontrou os pacotes `LuaCSharp.Debugger` e `LuaCSharp.Debugger.Dap`. Reavaliar quando existir uma versão distribuída e executar o mesmo teste de banda antes de trocar o interpretador. [Documentação do adaptador](https://github.com/nuskey8/Lua-CSharp/blob/0fb05ff0457b7174baec4b546c86d900090f0f5c/docs/debugger.md) · [Versão 0.5.8](https://github.com/nuskey8/Lua-CSharp/releases/tag/v0.5.8)

**Aceite no navegador.** Começar pelo LSP no editor de código. Depois, adicionar **Depurar registro** ao teste da banda. A sessão usa a mesma versão do fonte exibida e a linha de dados selecionada. Conferir breakpoint visível, inspeção do argumento, avanço, continuação e cancelamento. Ao trocar de versão ou desconectar o navegador, encerrar a sessão e liberar a execução pausada. Verificar também que a execução normal e a exportação não aguardam depurador.

**Autorização.** Intermediar LSP e DAP no servidor. Restringir cada sessão ao autor autorizado, relatório, versão e dados de prévia permitidos. Manter o workspace separado e o executor de scripts de terceiros isolado. A primeira interface pode oferecer inspeção de variáveis selecionadas; console de avaliação arbitrária e anexação a processos do host devem ficar fora dessa sessão. Aplicar as restrições no servidor, inclusive para mensagens que um cliente envie diretamente.

### Primeiro incremento da etapa 3 · Autoria com LSP

O primeiro incremento integra os blocos versionados aos dois formatos nativos, o contrato de provedores, o MoonSharp para análise sintática e o LuaLS no Monaco do Designer. A configuração do host, a autoria via Code First e o roteiro para testar a navegação entre blocos estão no [guia de edição Lua](scripts-lua-no-designer.md).

O incremento seguinte liga a execução autorizada ao teste da banda e à prévia. A depuração DAP depende dessa integração. O registro de funções C# da aplicação continua disponível.

### Execução autorizada de funções Lua na prévia e no teste da banda

O caso de aceite é o de um autor que escreve `DeliveryLabel(qtd)` na guia **Código**, insere `Code.DeliveryLabel(4)` em **fx** e espera ler `Ready` na prévia. A descoberta da assinatura pertence à autoria e deve funcionar inclusive em hosts sem LuaLS.

```mermaid
flowchart LR
    A[Guia Código] --> B[Catálogo estático de funções]
    B --> C[Editor de expressões]
    C --> D[Testar na banda ou abrir prévia]
    D --> E{Host autoriza esta versão?}
    E -->|Sim| F[Executor Lua isolado e limitado]
    F --> G[Resultado da expressão]
    E -->|Não| H[Diagnóstico no Designer]
```

- **Host e confiança.** Habilitar a execução explicitamente e verificar a autorização para a definição que será testada. Abrir o documento, sugerir nomes e validar a sintaxe continuam operações estáticas.
- **Executor e integração.** Preparar os módulos uma vez por execução, com isolamento do processo, limites de memória e tempo, cancelamento e acesso restrito aos argumentos e resultados. Usar a mesma resolução de funções no teste da banda e na prévia. Preservar as funções registradas pela aplicação e sua precedência.
- **Aceite.** Conferir no navegador que os argumentos `4` e `0` produzem respectivamente `Ready` e `Backorder`, inclusive após salvar e reabrir. Verificar o diagnóstico quando a execução estiver desabilitada, quando o código for alterado após a autorização ou quando o limite for atingido. A depuração DAP segue em incremento próprio.

### Guia Código e propriedade dos módulos

Cada documento tem as guias Layout e Código. Ambas editam a mesma definição e usam o histórico e o comando Salvar do documento. A coleção ordenada de módulos pertence ao relatório, inclusive quando a origem é Code First. O formato novo elimina o elemento de código nas bandas.

```mermaid
flowchart LR
    Designer[Guia Código] --> Model[ReportDefinition.Scripts]
    Builder[ReportBuilder.Script] --> Model
    Model <--> File[REPX ou REPJSON]
    Model --> Catalog[Catálogo de funções no fx]
    Catalog --> Location[Módulo e linha no Monaco]
```

O aceite cobre a autoria de uma função, seu uso em duas bandas e a remoção de uma delas. Depois de salvar e reabrir o documento, a função deve estar na raiz uma única vez e a navegação pelo editor fx deve abrir sua declaração.
