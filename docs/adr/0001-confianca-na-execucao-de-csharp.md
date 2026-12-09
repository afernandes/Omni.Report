# ADR 0001 — Execução de C# embutido em relatórios

**Decisão aceita.** A aplicação hospedeira autoriza a origem de cada definição antes de criar o resolvedor Roslyn. A autorização deve cobrir o conteúdo exato usado naquela execução. Um exemplo é um modelo embarcado revisado junto com a aplicação. Um nome de arquivo ou parâmetro fornecido pelo usuário é insuficiente para identificá-lo.

## Fluxo de execução

O fluxo padrão avalia expressões do motor. Se um relatório chamar uma função `Code.*` sem resolvedor, a avaliação da expressão falha. Instalar o pacote, importar RDL em modo estrito ou executar outro relatório autorizado mantém esse comportamento padrão.

Para um modelo autorizado, atribua o resolvedor à respectiva `PaginationRequest`. No exemplo, `trustedTemplate` é a definição recuperada do catálogo controlado pelo host e `trustedCodeElements` contém os elementos de código dessa mesma definição.

```csharp
var request = new PaginationRequest
{
    Definition = trustedTemplate,
    DataSources = dataSources,
    CodeFunctionResolver = RoslynCode.CreateResolver(trustedCodeElements)
};
var report = await paginator.PaginateAsync(request);
```

Para um arquivo recebido de terceiros, monte outra requisição, deixando `CodeFunctionResolver` vazio. O host pode reutilizar o paginador entre as duas requisições.

## Permissões e observabilidade

O C# autorizado compila e executa no processo com as permissões do host. O contexto de carregamento coletável gerencia a vida útil do assembly. Isolamento de código de terceiros exigiria outro limite de execução.

Ao iniciar a compilação de um bloco, o provedor .NET `EventSource` denominado `OmniReport-Roslyn` emite o evento 1, `EmbeddedCodeEnabled`, de nível `Warning`. Um `EventListener` ou coletor EventPipe pode observá-lo. O evento tem uma mensagem fixa e zero campos de carga. Ele identifica a ativação do avaliador, inclusive quando a compilação subsequente falha. Um resolvedor que o host reutiliza emite o evento ao ser criado.

[Política de segurança](../../SECURITY.md)
