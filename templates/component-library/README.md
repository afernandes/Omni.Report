# ReportComponentLibrary

A biblioteca fornece o componente SampleBadge. O identificador `vendor.sample-badge` é gravado nos relatórios. Preserve-o ao renomear a classe.

## Ícone do componente

Substitua o conteúdo de `SampleBadgeIcon.svg` pelo seu desenho, mantenha o nome e recompile a biblioteca. A toolbox, a árvore **Estrutura** e o cabeçalho de **Propriedades** usam essa imagem. O arquivo `SampleBadgeElement.resx` incorpora o SVG ao assembly. O terceiro argumento de `[ReportComponent]` define o ícone alternativo do catálogo.

## Code First

```csharp
using Reporting.CodeFirst;
using ReportComponentLibrary;

var report = ReportBuilder.Create("Orders")
    .Detail(detail => detail.Height(24).SampleBadge("Warranty active").At(8, 4))
    .Build();
```

## Designer e arquivos

Referencie esta biblioteca no aplicativo que hospeda o Designer e nos serviços que reabrem os relatórios.

```csharp
using Reporting.Components;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Serialization;
using ReportComponentLibrary;

var catalog = ReportComponentCatalog.Empty.With<SampleBadgeElement>();
var state = new DesignerState { Components = catalog };
var xml = new RepxSerializer(migrations: null, components: catalog);
var json = new RepJsonSerializer(catalog);
```

Passe o estado em `<ReportDesigner InitialState="state" />`. Na toolbox, escolha **Extensions → SampleBadge**, edite **Caption** ou use **fx**, e abra a prévia. Serviços que só leem arquivos precisam do catálogo e do serializador correspondente. O pacote do Designer pertence ao host Blazor.
