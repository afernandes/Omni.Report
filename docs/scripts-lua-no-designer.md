# Edição de funções Lua no Designer

Cada relatório tem uma guia **Código**, ao lado de **Layout**. Abra a guia para escrever a primeira função. O menu **Relatório → Código do relatório** leva ao mesmo lugar. Todos os campos e bandas do documento compartilham os módulos. O MoonSharp verifica a sintaxe e o LuaLS fornece sugestões e navegação no Monaco.

## Habilitar no host Blazor Server

Referencie o projeto `src/Expressions/Reporting.Expressions.Lua` na solução ou o pacote `AndersonN.Omni.Report.Expressions.Lua` na versão que inclui este incremento. Para habilitar recursos de linguagem na guia **Código**, instale a distribuição completa do LuaLS na máquina do servidor e mantenha o executável junto dos arquivos da distribuição. A integração foi validada com o LuaLS 3.19.2. [Distribuições do LuaLS](https://github.com/LuaLS/lua-language-server/releases)

Registre o provedor em `Program.cs`. A aplicação de exemplo `Reporting.Samples.BlazorServer` já faz esse registro.

```csharp
using Reporting.Expressions.Lua;
using Reporting.Expressions.Scripting;

builder.Services.AddSingleton<IReportScriptProvider>(
    new LuaScriptProvider(builder.Configuration["Reporting:Lua:LanguageServerPath"]));
```

Em um servidor Windows, a configuração pode ficar assim em `appsettings.json`.

```json
{
  "Reporting": {
    "Lua": {
      "LanguageServerPath": "C:\\Tools\\LuaLS\\bin\\lua-language-server.exe"
    }
  }
}
```

Em Linux, use o caminho absoluto da instalação local. A variável de ambiente correspondente é `Reporting__Lua__LanguageServerPath`. Esse endereço pertence à configuração da aplicação. Cada sessão inicia um processo local via entrada e saída padrão com um diretório temporário próprio. O navegador recebe os resultados pela conexão do Designer. Por padrão, cada instância do provedor admite quatro sessões simultâneas. O catálogo de **fx** usa a árvore sintática de Lua 5.2 e independe do LuaLS. Se o serviço de linguagem estiver ausente ou ocupado, o autor ainda pode editar, validar com MoonSharp, encontrar as funções públicas em **fx** e salvar.

## Criar e experimentar

1. Na guia **Código**, escreva a função do exemplo abaixo. O primeiro módulo recebe o nome `Main` ao começar a digitar. Você pode renomeá-lo para `Shipping`. Para separar funções por assunto, use **Adicionar módulo**.
2. **Validar código** verifica a sintaxe do módulo atual. Com o LuaLS conectado, **Ctrl+Espaço** sugere símbolos, **Ir para função** lista as funções do módulo e **F12** abre a declaração de uma chamada, inclusive em outro módulo.
3. Volte a **Layout**, abra o editor **fx** de uma caixa de texto e expanda **Funções do relatório**. Clique em `Code.DeliveryLabel` para inserir a chamada e substitua o argumento. **Ir para a definição** abre o módulo na linha da função. Ao voltar ao layout, o editor restaura a expressão em edição.
4. **Salvar** grava layout e módulos no mesmo arquivo. As alterações de código participam do histórico de desfazer do documento. Remover uma banda conserva suas funções. Para remover uma função, edite o módulo correspondente na guia **Código**.

Na expressão de uma caixa de texto, digite `Code.` e escolha a função pelo autocomplete. Com a execução habilitada, **Testar** e **Prévia** avaliam a mesma função. Por exemplo, com a função abaixo, `Code.DeliveryLabel(4)` exibe `Ready` e `Code.DeliveryLabel(0)` exibe `Backorder`. Em um texto composto, use `Situação: {Code.DeliveryLabel(Fields.Quantidade)}`. Ao salvar e reabrir o REPX, o Designer usa o fonte do arquivo e consulta novamente a política do host.

A chamada `Code.DeliveryLabel(...)` avalia o argumento antes de invocar a função. Para um preço de 2,50 e um relatório em `pt-BR`, o formato do campo determina o tipo que a função Lua recebe.

| Chamada no editor de expressões | Argumento recebido no Lua |
| --- | --- |
| `Code.DeliveryLabel(Fields.PrecoUnitario)` ou `Code.DeliveryLabel({Fields.PrecoUnitario})` | Número `2.5` |
| `Code.DeliveryLabel({Fields.PrecoUnitario:C})` | Texto `"R$ 2,50"` |

Use o argumento numérico quando a função calcula ou compara preços. Use o argumento formatado quando ela compõe um rótulo. Por exemplo, uma função que retorna `"Unit price: " .. price` recebe o texto já formatado e produz `Unit price: R$ 2,50`. O formato usa a cultura do relatório em cada registro.

## Autorizar a execução no host

O sample Blazor Server habilita o executor em `Development`. Para testar o modo de somente autoria, configure `Reporting:Lua:EnablePreview` como `false`. No seu host, mantenha o registro de autoria e registre separadamente `IReportScriptExecutionHost`. Distribua o projeto `Reporting.Expressions.Lua.Worker`, incluindo o DLL, os arquivos `.deps.json` e `.runtimeconfig.json` e suas dependências. O sample faz isso com uma referência ao projeto. Também é possível publicar o executor com `dotnet publish src/Expressions/Reporting.Expressions.Lua.Worker -c Release -o ./lua-worker` e informar o caminho absoluto desse DLL ao host. O executor requer a instalação compartilhada do .NET 10.

O exemplo a seguir autoriza apenas a definição imutável `approvedReport` que a aplicação já revisou. Uma edição resulta em uma nova definição, que deve passar pela política novamente. Um host com vários usuários pode registrar o serviço com escopo e incluir as permissões do autor na decisão. Nesse caso, compartilhe a instância do executor por política de capacidade do servidor para limitar a concorrência total.

```csharp
builder.Services.AddSingleton<IReportScriptExecutionHost>(
    new LuaReportScriptExecution(
        Path.Combine(AppContext.BaseDirectory, "Reporting.Expressions.Lua.Worker.dll"),
        candidate => candidate == approvedReport));
```

Cada teste ou prévia abre uma execução própria. A primeira chamada de função do relatório inicia um processo separado do servidor e compila os módulos. Cada avaliação recebe novos valores de variáveis locais e globais. A linguagem recebe valores escalares e trabalha sem bibliotecas de arquivo, rede, depuração ou interoperabilidade CLR. Navegar pelo Designer, abrir o arquivo, salvar e validar o código dispensam esse processo.

- O padrão admite quatro executores simultâneos por instância, cinco segundos para iniciar, dois segundos por chamada e trinta segundos de vida da execução. Um cancelamento ou estouro do prazo encerra o processo. O heap gerenciado do executor tem limite de 64 MiB.
- As funções aceitam nulos, booleanos, texto e números. Datas chegam como texto ISO 8601. O Lua calcula números em ponto flutuante. Para cálculos monetários que exigem precisão decimal, use uma função C# registrada pelo host. O retorno admite um único valor escalar. Funções diferentes podem se chamar entre módulos.
- Declare funções públicas como `function Nome(...)` no nível superior. O catálogo ignora funções locais, métodos de tabela e funções internas. Duas funções públicas com o mesmo nome no relatório geram diagnóstico. Uma função C# registrada pela aplicação tem precedência sobre a função Lua homônima. Um sub-relatório não herda o executor autorizado para o relatório pai.
- Um executor separado protege a prévia contra falhas e consumo de recursos do interpretador. Ele roda com a identidade do serviço. Para implantações multi-inquilino que hospedam código de terceiros, aplique também os limites de recursos e privilégios do ambiente de implantação.

## Criar o mesmo bloco pelo Code First

```csharp
using Reporting.CodeFirst;

var report = ReportBuilder.Create("Shipping")
    .Script("lua", """
        ---@param quantity integer
        ---@return string
        function DeliveryLabel(quantity)
            if quantity == 0 then return "Backorder" end
            return "Ready"
        end
        """, name: "Shipping")
    .Detail(band => band.Text("{Code.DeliveryLabel(4)}"))
    .Build();
```

Em REPX, cada módulo fica em `Report/Scripts/Module`. Em REPJSON, os módulos ficam na lista `scripts` da definição. Ambos preservam nome, linguagem, versão, ordem e fonte. A prévia e a exportação que consomem um relatório preparado continuam com as mesmas regras de execução. Uma instalação sem o provedor da linguagem permite consultar o fonte em modo de leitura.

Esta mudança substitui o formato antigo em que o código era um elemento de banda. Para recriar um módulo antigo, copie o fonte para a guia **Código** ou use `.Script(...)` diretamente no construtor do relatório.

## Outros provedores e testes

O exemplo 28 mostra como usar Lua para apresentar a disponibilidade e o preço de cada item e C# para ratear um desconto de pedido. O guia acompanha o teste por registro, a reabertura da definição e a exportação em PDF. [Exemplo 28 · Pedidos com Lua e C#](exemplo-28-scripts-de-pedidos.md)

O contrato `IReportScriptProvider` pertence a `Reporting.Expressions`. Cada provedor declara o identificador e a versão aceitos, descreve as funções e pode oferecer uma sessão de linguagem. O Designer depende desse contrato. O host decide quais provedores disponibilizar para autoria. O depurador DAP permanece no próximo incremento.

Para incluir os testes de protocolo em uma instalação com LuaLS, configure `OMNIREPORT_TEST_LUALS` com o caminho absoluto do executável e rode `dotnet test tests/Expressions/Reporting.Expressions.Lua.Tests`. A suíte verifica sugestões, assinatura, navegação entre blocos, diagnósticos após edição e liberação da sessão. Sem a variável, o teste que inicia o processo externo é marcado como ignorado.
