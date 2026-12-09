# Plano de localização da interface do Omni.Report

A P1 mantém o inglês como idioma de referência e padrão. Este complemento propõe distribuir também o catálogo pt-BR e permitir que o host acrescente idiomas ou substitua traduções com o pacote `AndersonN.Omni.Localization`. O motor de localização é independente de Blazor. [Documentação do Omni Localization](https://github.com/afernandes/Omni.Blazor/blob/main/docs/localization.md)

## Contextos e fluxo

```mermaid
flowchart LR
    Host[Aplicação e cultura da requisição] --> R[Recurso tipado do Omni.Report]
    Host --> T[Traduções adicionais do aplicativo]
    T --> R
    EN[Catálogo de referência em inglês] --> R
    PT[Catálogo pt-BR] --> R
    R --> V[Viewer e painel de parâmetros]
    R --> D[Designer, propriedades e mensagens de operação]
    F[Definição e dados do relatório] --> P[Paginação e exportadores]
```

| Contexto | Mudança | Critério de aceite |
|---|---|---|
| Catálogo e integração | Recurso tipado público do Omni.Report, chaves estáveis e catálogos en e pt-BR. Registrar no ponto de entrada dos componentes. O núcleo de relatórios e o Hosting mínimo permanecem independentes da localização. | O validador do Omni confirma a cobertura e os argumentos de formatação nos dois idiomas. Uma tradução fornecida pelo host sobrepõe o padrão. Uma cultura sem catálogo recorre ao inglês. |
| Viewer e Designer | Resolver textos no momento da exibição, inclusive títulos acessíveis, diálogos, mensagens, propriedades e controles de prévia, impressão e exportação. Conservar o contrato existente dos hosts que fornecem `IStringLocalizer<ReportViewer>`. Separar a identidade de menus e comandos de seus rótulos. | Exercitar os mesmos fluxos em inglês e pt-BR. Alternar a cultura entre duas instâncias, verificar ausência de vazamento e confirmar a criação e a reabertura do mesmo relatório nos dois idiomas. |
| Integração do aplicativo | A aplicação define as culturas suportadas e a persistência. Documentar a configuração no Blazor Server, o registro de traduções adicionais e a distinção entre `CurrentUICulture` e `CurrentCulture`. | Validar no navegador rótulos, mensagens, foco e nomes acessíveis. Verificar que títulos autorais em português, valores decimais, expressões, chaves de dados e identificadores serializados conservam seus valores. |

Para o consumidor, a seleção de idioma é responsabilidade da aplicação. Com cultura de interface `pt-BR` o usuário recebe o catálogo em português; o catálogo inglês atende a cultura padrão e o fallback. A execução de Roslyn e o registro de exportadores seguem seus contratos próprios.
