# Localização do Viewer e do Designer

O recurso público `Reporting.Localization.ReportResource` reúne os textos dos controles, diálogos e mensagens do Omni.Report. Os catálogos distribuídos são inglês (`en`, referência e fallback) e português do Brasil (`pt-BR`). O pacote `AndersonN.Omni.Report.Localization` usa o motor `AndersonN.Omni.Localization`. Aplicações que usam somente o Hosting, o Canvas ou os exportadores podem continuar sem essa dependência.

Para traduzir os textos impressos sem trocar o idioma da interface, consulte [Globalização do relatório](globalizacao.md).

## Habilitar no Blazor Server

O registro do Viewer, da impressão do Designer ou da integração de dados do Designer já inclui o recurso, uma única vez por contêiner. Ao usar o Designer isoladamente, chame `builder.Services.AddOmniReportLocalization()` com o namespace `Reporting.Localization`.

```csharp
using Reporting.Designer.Blazor.Services;
using Reporting.Viewer.Blazor;

builder.Services.AddOmniReportViewer();
builder.Services.AddOmniReportDesignerPrinting();

var app = builder.Build();

app.UseRequestLocalization(options => options
    .SetDefaultCulture("en")
    .AddSupportedCultures("en", "en-US", "pt-BR")
    .AddSupportedUICultures("en", "en-US", "pt-BR"));
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
```

A aplicação escolhe a cultura da requisição e controla sua persistência. O exemplo Blazor Server aceita as preferências do navegador e o provedor de cookie do ASP.NET Core. Ao mudar a cultura global em um circuito aberto, persista a preferência no host e recarregue a página para iniciar o circuito com a cultura selecionada. Em WebAssembly, restaure a preferência e configure os dados ICU necessários antes de iniciar a aplicação.

`CurrentUICulture` determina o idioma dos controles. `CurrentCulture` determina a formatação de valores. Um relatório escrito como “Vendas por região” continua com esse título quando a interface está em inglês. O mesmo vale para nomes de campos, textos de parâmetros, expressões e conteúdo exportado.

## Substituir um texto ou oferecer outro idioma

Use as chaves do catálogo de referência e conserve os índices dos argumentos. O host registra suas próprias traduções com a prioridade padrão do Omni Localization. Elas têm precedência sobre o catálogo distribuído do mesmo idioma. Culturas derivadas consultam o catálogo do idioma pai. Para um idioma sem tradução, o recurso recorre a inglês.

```csharp
using Omni.Localization;
using Reporting.Localization;

builder.Services.AddOmniTranslations<ReportResource>("pt-BR", new Dictionary<string, string>
{
    ["Run report"] = "Gerar relatório",
    ["Page {0} of {1}"] = "Página {0} de {1}"
});
```

Aplique o mesmo registro a outra cultura e inclua-a na lista de culturas suportadas do host. As chaves em inglês são identificadores públicos de tradução. Para revisar uma frase de referência, preserve a chave usada pelos aplicativos e altere o valor no catálogo. Para extensões do Viewer existentes, um `IStringLocalizer<ReportViewer>` registrado pelo host continua tendo precedência nas chaves que ele traduz.

O validador `OmniTranslationCatalogValidator<ReportResource>` permite conferir cobertura e marcadores com `requireCompleteCatalog: true`. [Catálogo de referência](../src/Reporting.Localization/Catalogs/en.json) · [Catálogo pt-BR](../src/Reporting.Localization/Catalogs/pt-BR.json) · [Documentação do Omni Localization](https://github.com/afernandes/Omni.Blazor/blob/main/docs/localization.md)
