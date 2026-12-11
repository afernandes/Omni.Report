# Exemplo 28 · Scripts Lua e C# em um relatório de pedidos

## Experiência do autor

Abrir **28 · Order scripts** no Designer, consultar os dois módulos na guia **Código**, testar uma expressão em dois registros e visualizar o pedido. O mesmo modelo será construído pelo Code First e poderá ser salvo como REPX. O guia do exemplo terá os comandos para executá-lo, as expressões usadas e os resultados esperados.

## Casos demonstrados

| Contexto | Regra | O que conferir |
| --- | --- | --- |
| Lua básico · Estoque | Uma função classifica cada linha comparando quantidade pedida e disponível. | Linhas com estoque suficiente, parcial e zero geram `Ready`, `Partial` e `Backorder`. |
| Lua básico · Apresentação | Uma função recebe um preço numérico e outra compõe um rótulo usando o campo formatado. | `{Fields.UnitPrice}` entrega o número 2,5. `{Fields.UnitPrice:C}` entrega a string `"R$ 2,50"` com a cultura `pt-BR`. |
| C# básico · Valores | O módulo financeiro calcula o valor bruto da linha com `decimal` e arredondamento ao par na precisão de centavos. | Casos de meio centavo, como 1,005 e 1,015, resultam em 1,00 e 1,02. |
| C# avançado · Desconto do pedido | Para cada linha, calcular a diferença entre os descontos acumulados até a linha atual e a anterior. Cada acumulado usa o bruto acumulado, o bruto total e o desconto do pedido. Em um pedido de valor zero e desconto zero, a parcela é zero. | Em três linhas de R$ 10,00 com desconto total de R$ 0,05, as parcelas são R$ 0,02, R$ 0,01 e R$ 0,02. O líquido do pedido é R$ 29,95. |
| Expressão composta · Resumo do cliente | Uma expressão usa a função C# para calcular o líquido, aplica `Format(..., 'C')` e passa o texto à função de apresentação em Lua. | A linha mostra o mesmo valor do cálculo financeiro com o rótulo definido pelo autor. |

## Autoria e execução

```mermaid
flowchart TD
    Model[Code First · pedidos de exemplo] --> Report[REPX · dados vinculados e dois módulos]
    Report --> Designer[Designer · Código e editor de expressões]
    Designer --> Test[Testar no registro ou abrir prévia]
    Model --> Console[Executar no console]
    Test --> Host[Host do exemplo]
    Console --> Host
    Host --> Lua[Lua · apresentação no executor isolado]
    Host --> Trusted{Definição C# autorizada pelo host?}
    Trusted -->|Sim| Roslyn[Roslyn · cálculo financeiro]
    Trusted -->|Não| Message[Diagnóstico para o autor]
    Lua --> Result[Resultado do registro]
    Roslyn --> Result
```

- **Definição e dados.** Um relatório, módulos com nomes e responsabilidades distintos e dados locais com ordem de linha estável. As funções recebem argumentos explícitos. O rateio independe do número de vezes em que a paginação avalia a linha.
- **Integração.** O console e o sandbox Blazor chamarão os dois módulos do relatório por `Code.Nome(...)`. A integração do exemplo escolherá o provedor pelo nome publicado e pela linguagem. Hoje o paginador escolhe um dos resolvedores por requisição e o Roslyn exige módulos C# na sua entrada.
- **Confiança.** A aplicação confere a definição revisada do catálogo antes de ativar o Roslyn, que executa com as permissões do host. A guia Código permite editar Lua e consultar o fonte C#. Alterar o conteúdo que autorizava o C# exige uma nova decisão do host. O guia explicará também quando registrar uma função C# na aplicação é mais adequado. [Política de C# embutido](adr/0001-confianca-na-execucao-de-csharp.md)
- **Idioma.** Identificadores, scripts, testes e textos novos da interface em inglês. Guia de uso em português.

## Critérios de aceite

1. Carregar o exemplo no Designer e encontrar os dois módulos. Conferir em **Testar** e na **Prévia** os rótulos, os tipos dos argumentos e os valores de pelo menos duas linhas.
2. Executar pelo Code First, salvar e reabrir o REPX com os dados do exemplo e comparar os resultados com os da prévia. O PDF deve mostrar os detalhes e o total conciliado.
3. Testar estoque zero, passagem de moeda como texto, arredondamento de meio centavo, rateio do desconto e pedido de valor zero. Conferir que modificar a definição do exemplo impede a execução do C# sob a autorização anterior.

## Referências do projeto

- [Exemplo 15 de C# com Roslyn](../samples/Reporting.Samples.CodeFirst/Reports/Sample15_CodigoCustomizado.cs)
- [Autoria e execução de Lua no Designer](scripts-lua-no-designer.md)
