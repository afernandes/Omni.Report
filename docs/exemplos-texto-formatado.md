# Texto formatado em recibos, contratos e tabelas

Use o exemplo 32 para destacar valores dentro de uma frase, o 33 para distribuir um texto longo entre páginas e o 34 para repetir um modelo de célula com dados e ações diferentes. Todos usam dados locais fictícios. Os valores monetários são calculados em `decimal` e exibidos em pt-BR.

## Abrir no navegador

Na raiz do repositório, execute o aplicativo de demonstração.

```powershell
dotnet run --project samples/Reporting.Samples.BlazorServer --no-launch-profile --urls http://127.0.0.1:5187
```

No menu **Rich Text**, escolha um dos três relatórios. Para editar, abra [Designer](http://127.0.0.1:5187/designer?culture=pt-BR&ui-culture=pt-BR), escolha o botão numerado na barra de exemplos e abra **Prévia**. Para voltar à autoria, escolha **Layout**. Uma caixa com vários trechos pode ser editada em **Propriedades → Dados → Texto formatado**. Consulte também o [guia do editor](designer.md#texto-formatado).

| Exemplo no Viewer local | O que conferir |
|---|---|
| [32 · Rich receipt](http://127.0.0.1:5187/report/rich-text/rich-receipt) | Pesquise `Receipt #1041`. A ocorrência atravessa o texto normal e o número em negrito. Confira o desconto de R$ 20,00 e o total de R$ 139,90. |
| [33 · Rich contract](http://127.0.0.1:5187/report/rich-text/rich-contract) | Siga a cláusula 6 até a página seguinte e clique em **Back to parties** ao final. Com Arial e Skia, a referência local tem duas páginas. |
| [34 · Rich Tablix](http://127.0.0.1:5187/report/rich-text/rich-tablix) | Compare **Discount applied** e **Full price**. Abra **Open receipt #1042**, confira Leo Silva e R$ 34,90, volte e abra o recibo 1045 de Ina Costa. |

## Gerar os arquivos pelo console

```powershell
dotnet run --project samples/Reporting.Samples.CodeFirst -- --sample rich-text out
```

Substitua `rich-text` por `32`, `33` ou `34` para gerar apenas um exemplo. O [gerador](../samples/Reporting.Samples.CodeFirst/Reports/RichText/RichTextExample.cs) salva cada definição em `.omnireport`, reabre o pacote, associa os dados locais e gera `.repdoc`, PDF e XLSX. Abra o pacote no Designer para editar. O aplicativo reconhece as fontes de demonstração pelo nome. Em uma aplicação própria, forneça os registros e autorize os destinos de navegação no host.

O arquivo `.repdoc` contém o desenho já paginado. A versão Canvas gera os três arquivos de saída com o sufixo `-canvas`. Ela não cria uma definição de bandas editável.

## 32 · Destacar apenas o valor

No [recibo em Code First e Canvas](../samples/Reporting.Samples.CodeFirst/Reports/Sample32_RichReceipt.cs), `Subtotal` e `Discount` vêm do registro. A propriedade `Total` calcula a diferença antes da formatação. No Code First, use `Format` no campo e `Bind` na propriedade que varia por registro.

```csharp
var report = Sample32_RichReceipt.BuildFor(1042);
var document = await report.PaginateAsync();
```

Para experimentar no Designer, selecione o valor do desconto e abra a expressão da cor do trecho. A mesma regra em C# fica assim dentro de `Text`.

```csharp
t => t.Literal("Discount   ")
    .Expression("Fields.Discount", r => r.Format("C2")
        .Bind("Style.ForeColor", "IIf(Fields.Discount > 0, '#047857', '#475569')"))
```

No Canvas Low Level, o código resolve os valores antes de desenhar. O método `Record` usa `page.FormattedText` e grava o documento. Para salvar e exportar a mesma composição, use os namespaces `Reporting.Layout`, `Reporting.Output`, `Reporting.Output.Pdf`, `Reporting.Rendering.Skia` e `Reporting.Samples.CodeFirst.Reports`.

```csharp
using var metrics = new SkiaRenderingContext();
var receipt = Sample32_RichReceipt.Record(metrics);
RenderedReportFile.Save(receipt, "receipt.repdoc");
new SkiaPdfExporter().ExportToFile(receipt, "receipt.pdf");
```

## 33 · Permitir a continuação de uma cláusula

O [contrato](../samples/Reporting.Samples.CodeFirst/Reports/Sample33_RichContract.cs) usa uma única caixa com `ElementCanGrow()` e `ElementCanBreak()`. Cada parágrafo define recuo, entrelinha e espaço antes e depois. O primeiro trecho registra `Bookmark("parties")`. O último aponta para ele com `ElementAction.ToBookmark("parties")`. Cabeçalho e rodapé se repetem fora do texto.

Para comparar quebras entre prévia e PDF, use a mesma família de fonte instalada e o mesmo medidor. O aplicativo Blazor registra o serviço abaixo antes de construir o host. O Designer resolve o medidor em um escopo de paginação e libera os recursos ao final. Sem registro, a estimativa padrão pode alterar a quantidade de linhas e páginas.

```csharp
builder.Services.AddTransient<Reporting.Rendering.ITextMeasurer>(
    _ => new Reporting.Rendering.Skia.SkiaRenderingContext());
```

## 34 · Abrir o recibo da linha selecionada

No [Tablix](../samples/Reporting.Samples.CodeFirst/Reports/Sample34_RichTablix.cs), edite a linha de detalhe uma vez. A fonte `ReceiptIndex` fornece cinco registros. Cada linha avalia o nome, o item, o total, a cor e o destino com seu próprio contexto.

```csharp
new FormattedTextBuilder()
    .Template("Open receipt #{Fields.Id}", r => r.Underline()
        .Action(ElementAction.ToDrillthrough("Receipt",
            new DrillthroughParameter("Id", "Fields.Id"))))
    .Build()
```

O [host do exemplo](../samples/Reporting.Samples.BlazorServer/Components/Pages/RichTextPreview.cs) recebe o destino por `OpenDetailAsync` no Viewer e no Designer. Ele aceita apenas `Receipt` com identificador de um pedido conhecido. Em produção, verifique também o acesso do usuário ao pedido. Essa ação depende do host interativo. No Excel, a frase composta é uma célula de texto. Para fazer cálculos na planilha, reserve uma célula com expressão numérica isolada.

Veja as [medições de paginação, memória e exportação](benchmarks.md#texto-formatado) antes de usar formatação por trecho em grandes lotes.
