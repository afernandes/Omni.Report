# Criar uma biblioteca de componentes de relatório

O modelo **Omni.Report · Report Component Library** gera uma biblioteca C# para .NET 10 com um elemento editável, uma extensão de Code First e um README com o registro do tipo na aplicação. A biblioteca gerada referencia o pacote Code First e pode ser usada também pelo serviço que exporta o relatório em PDF.

## Preparar os pacotes

Na raiz do repositório, execute:

```powershell
dotnet pack templates/Omni.Report.Templates.csproj -c Release -o artifacts/templates
dotnet new install ./artifacts/templates/AndersonN.Omni.Report.Templates.0.2.0-alpha.nupkg
dotnet new list omni-report-componentlib
```

O pacote de templates contém os fontes do modelo. Para compilar o projeto gerado, o NuGet também precisa dos pacotes de execução do Omni.Report **0.2.0-alpha**. Extraia o artefato **nupkgs** do CI correspondente à revisão do motor em uma pasta local (ou, no ambiente de build do repositório, execute `dotnet pack OmniReport.slnx -c Release -o artifacts/feed`). Configure essa pasta como origem de pacote **na solução consumidora**. Mantenha o nuget.org habilitado para as dependências de terceiros. A versão 0.1.1 do motor é anterior à API de componentes.

## Visual Studio

1. Use uma instalação do Visual Studio com suporte a .NET 10. Após instalar o pacote, abra **Criar um novo projeto** e procure **Omni.Report · Report Component Library**.
2. Nomeie o projeto, por exemplo, `Acme.Reporting.Components`. Em **Component name**, informe um identificador C# simples como `WarrantyBadge`. Em **Persistent component ID**, informe `acme.warranty-badge`. Esse valor precisa ser único entre os componentes registrados no mesmo catálogo.
3. Compile a biblioteca e acrescente uma referência a ela no host. O README gerado contém os nomes concretos que devem ser usados na criação do relatório, na toolbox e nos serializadores.

O campo **Persistent component ID** é obrigatório na tela **Informações adicionais**. Se a instalação ocorreu com a janela de modelos aberta, feche e reabra **Criar um novo projeto** e pesquise por `Omni.Report` com os filtros de linguagem, plataforma e tipo de projeto limpos.

## Linha de comando

A partir de uma pasta fora do repositório:

```powershell
dotnet new omni-report-componentlib -n Acme.Reporting.Components --component-name WarrantyBadge --component-id acme.warranty-badge
dotnet build ./Acme.Reporting.Components -c Release
```

No arquivo `WarrantyBadgeElement.cs`, a propriedade `Caption` aparece na grade e aceita expressão pelo botão **fx**. O método `CreateVisual` devolve um rótulo com o texto avaliado. Em `WarrantyBadgeExtensions.cs`, o método `WarrantyBadge(...)` permite encadear posição e vínculos. Preserve o identificador persistente quando renomear os arquivos ou a classe.

## Adicionar um segundo componente à biblioteca

Execute o comando **na pasta que contém o arquivo de projeto**. Por exemplo, se a biblioteca `Acme.Reporting.Components` já possui `WarrantyBadge`, acrescente um selo de renovação:

```powershell
dotnet new omni-report-component -n RenewalStamp --namespace Acme.Reporting.Components --component-id acme.renewal-stamp
dotnet build -c Release
```

O item cria somente `RenewalStampElement.cs` e `RenewalStampExtensions.cs`. O SDK inclui esses fontes na compilação da biblioteca. Use um nome de tipo válido em C#, o namespace real da biblioteca e um identificador persistente diferente para cada componente. Use `--dry-run` para conferir os caminhos antes da geração. Se já houver arquivos que seriam sobrescritos, a CLI interrompe a operação.

Registre os dois tipos no catálogo usado pela toolbox e pelos leitores REPX e REPJSON:

```csharp
using Acme.Reporting.Components;
using Reporting.Components;

var catalog = ReportComponentCatalog.Empty
    .With<WarrantyBadgeElement>()
    .With<RenewalStampElement>();
```

No Code First, ambos ficam disponíveis na mesma banda:

```csharp
using Acme.Reporting.Components;
using Reporting.CodeFirst;

var report = ReportBuilder.Create("Contracts")
    .Detail(detail =>
    {
        detail.Height(32);
        detail.WarrantyBadge("Original warranty").At(0, 0);
        detail.RenewalStamp("Renewed contract").At(0, 15);
    })
    .Build();
```

## Conferir a integração

### Ícone exibido pelo Designer

O template de biblioteca gera `WarrantyBadgeIcon.svg` no primeiro exemplo. O template de item acrescenta `RenewalStampIcon.svg` no segundo. Ambos começam com um desenho de camadas. Substitua o conteúdo do SVG desejado, mantenha o nome, recompile a biblioteca e recarregue o aplicativo que hospeda o Designer. A toolbox, a árvore **Estrutura** e o cabeçalho da grade usam a mesma imagem.

Prefira um SVG autossuficiente com `viewBox` e cores legíveis em temas claros e escuros. A imagem aparece com 12 a 16 pixels e não herda o CSS do host. Em hosts com política de conteúdo restrita, permita imagens `data:` em `img-src`.

O arquivo `RenewalStampElement.resx` ao lado da classe vincula a chave de texto `ToolboxIcon` ao SVG em UTF-8. O SDK incorpora a imagem no assembly da biblioteca. Para adaptar um componente existente, copie esses dois arquivos do template, dê ao `.resx` o mesmo nome-base do arquivo da classe e ajuste o nome do SVG dentro dele. Mantenha a inclusão padrão de recursos do SDK. Quando o recurso está ausente, o Designer usa o ícone do catálogo declarado no atributo `ReportComponent`. O identificador persistente e os relatórios REPX e REPJSON independem do ícone.

### Verificações

- **Code First** — use o exemplo do README gerado e confira o texto *Warranty active* na prévia.
- **Designer** — adicione o elemento pela toolbox, altere **Caption** e abra a prévia novamente.
- **Persistência** — salve uma cópia REPX e outra REPJSON. Abra ambas com o catálogo configurado, confira a propriedade na grade e exporte para PDF.
- **Tipo desconhecido ao abrir** — confira se a aplicação que lê o arquivo registrou o mesmo tipo e identificador da aplicação que o criou.

[Guia de propriedades e componentes externos](property-grid-metadata-design.md) · [Tutorial do selo de vencimento](https://github.com/afernandes/Omni.Report/wiki/Criar-componentes-de-relatorio)
