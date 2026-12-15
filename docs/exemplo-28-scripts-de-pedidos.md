# Exemplo 28 · Pedidos com Lua e C#

O mesmo relatório de seis itens pode ser aberto no Designer ou gerado pelo Code First. O módulo Lua `Presentation` transforma disponibilidade e valores formatados em rótulos. O módulo C# `Finance` calcula o bruto, distribui o desconto do pedido e devolve o líquido de cada item. Os scripts acompanham a definição. [Abrir JSON](../out-novos/28-order-scripts.omnireport.json) · [Abrir REPX](../out-novos/28-order-scripts.repx) · [Ver o PDF](../out-novos/28-order-scripts.pdf)

## Explorar por registro no Designer

1. Na raiz do repositório, execute `dotnet run --project samples/Reporting.Samples.BlazorServer --launch-profile http`. Abra `http://localhost:5217/designer` e clique em **28 · Order scripts** na faixa **Sandbox**.
2. Abra a guia **Código**. Selecione **Presentation** para ler ou editar o Lua. Selecione **Finance** para consultar o C# revisado pela aplicação. Para seguir o exemplo até a exportação, use a definição original.
3. Volte a **Layout**. Na banda de detalhe, selecione a caixa da coluna **Customer total** e pressione **F8**. Clique em **Testar** e alterne o seletor **Registro**. Os dois primeiros itens do pedido têm o mesmo bruto e líquidos diferentes. Os resultados esperados são `Payable R$ 9,98` e `Payable R$ 9,99`.
4. Repita na coluna **Status**. Para as três primeiras linhas, a quantidade disponível produz `Ready`, `Partial` e `Backorder`. Abra **Prévia** para ver as seis linhas agrupadas em três pedidos. Use **PDF** para exportar a página.
5. Para experimentar a reabertura, salve o pacote `.omnireport`, recarregue o Designer e use **Arquivo → Abrir**. O arquivo contém o esquema da fonte e os scripts. A aplicação de exemplo fornece novamente as seis linhas em memória da fonte `OrderScriptLines` ao abrir o arquivo.

## Gerar pelo Code First

```powershell
dotnet run --project samples/Reporting.Samples.CodeFirst -- --sample 28 ./out
```

O comando grava `28-order-scripts.omnireport`, `28-order-scripts.omnireport.json` e o REPX de referência, reabre o pacote, vincula os dados, executa os scripts durante a paginação e gera `28-order-scripts.pdf`. A cultura `pt-BR` definida no relatório controla os formatos de moeda independentemente do idioma dos rótulos. [Definição Code First](../samples/Reporting.Samples.CodeFirst/Reports/Sample28_OrderScripts.cs) · [Geração e reabertura](../samples/Reporting.Samples.CodeFirst/Reports/OrderScripts/OrderScriptExample.cs)

## Escolher o tipo do argumento

| Expressão | O que a função recebe | Resultado na primeira linha |
|---|---|---|
| `Code.PriceCategory({Fields.UnitPrice})` | O número original, que Lua pode comparar com zero | `Standard` |
| `Code.PriceLabel({Fields.UnitPrice:C})` | O texto da moeda já formatado | `Unit price R$ 2,50` |
| `Code.ShippingStatus(Fields.Ordered, Fields.Available)` | Duas quantidades inteiras | `Ready` |
| `Code.LineGross(Fields.Ordered, Fields.UnitPrice)` | Quantidade e preço para o cálculo em C# | Decimal de valor 10 |

No detalhe, o preço unitário usa `C3` quando a terceira casa é significativa. Assim, quem lê o relatório consegue conferir por que duas linhas de uma unidade a R$ 1,005 e R$ 1,015 produzem brutos diferentes. A coluna **Customer total** compõe as linguagens na mesma expressão. Primeiro C# devolve o líquido em `decimal`, depois `Format(..., 'C')` aplica a cultura do relatório e por fim Lua recebe o texto em `Code.PayableLabel(...)`. [Fonte Lua](../samples/Reporting.Samples.CodeFirst/Reports/OrderScripts/Presentation.lua) · [Fonte C#](../samples/Reporting.Samples.CodeFirst/Reports/OrderScripts/Finance.csx)

## Conferir os cálculos

| Pedido | Caso demonstrado | Resultado esperado |
|---|---|---|
| SO-1001 | Três itens de R$ 10,00 dividem R$ 0,05 de desconto | Descontos de R$ 0,02, R$ 0,01 e R$ 0,02. Líquido de R$ 29,95. |
| SO-1002 | Arredondamento bancário de dois preços com meio centavo | R$ 1,005 vira R$ 1,00 e R$ 1,015 vira R$ 1,02. Líquido de R$ 2,02. |
| SO-1003 | Brinde, com bruto e desconto iguais a zero | Lua exibe `Complimentary`. O rateio devolve zero e o líquido é R$ 0,00. |

Para adaptar o rateio, forneça em `GrossBefore` a soma dos brutos já arredondados dos itens anteriores, em uma ordem estável dentro do pedido. `DiscountShare` calcula a diferença entre os descontos acumulados até o fim e até o início do item, arredondados com `MidpointRounding.ToEven`. O último acumulado coincide com o desconto integral. Cada chamada depende apenas dos argumentos, de modo que testar uma linha isoladamente ou paginá-la outra vez produz o mesmo resultado.

## Autorizar o C# na aplicação

O sandbox executa o exemplo em ambiente `Development`, com `Reporting:Lua:EnablePreview` habilitado por padrão. Lua roda em um processo separado. Roslyn executa com as permissões da aplicação, por isso o host compara toda a definição recebida com a versão revisada do catálogo e com a representação dessa versão salva pelo Designer.

Uma edição de código, expressão ou layout que mude essa definição exige nova autorização do host. Para experimentar, altere um rótulo, solicite a prévia e depois recarregue **28 · Order scripts** para recuperar a versão revisada. Para disponibilizar regras C# compartilhadas a relatórios que os usuários editam livremente, registre as funções na aplicação. [Política de confiança em C#](adr/0001-confianca-na-execucao-de-csharp.md) · [Guia de Lua no Designer](scripts-lua-no-designer.md)
