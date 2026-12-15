# R6A · Referência do motor de paginação

A referência de produção é o [merge da R5](https://github.com/afernandes/Omni.Report/commit/110f59d98739c9614c844b04d34b8ecda688142f). Este incremento acrescenta testes e medição. A aprovação específica prevista na [auditoria R0](auditoria-arquitetural-r0.md) foi concedida após esta etapa. Consulte os [resultados da R6B a R6D](refatoracao-r6b-r6d.md).

## Contrato observável

[PaginationSessionContractTests](../tests/Reporting.Layout.Tests/PaginationSessionContractTests.cs) fixa a divisão de três registros em duas páginas, o cabeçalho de grupo repetido, a contagem total e o subtotal 6. A referência foi obtida antes da extração. As nove primitivas têm texto, origem, ordem e retângulos explícitos em milésimos de polegada. O teste compara a saída completa com leitura em ordem inversa no documento preparado e em ordem de emissão no fluxo de páginas.

Um segundo teste reutiliza o paginador depois de exceder o limite de páginas, cancelar uma solicitação e testar uma expressão no terceiro registro. A paginação seguinte deve coincidir com a primeira. A suíte de layout também cobre a [concorrência entre solicitações](../tests/Reporting.Layout.Tests/PaginatorConcurrencyTests.cs) e a [liberação da fonte ao interromper o fluxo](../tests/Reporting.Layout.Tests/SequentialPaginationTests.cs).

## Medições antes da extração

O [medidor](../benchmarks/Reporting.Benchmarks/PaginationMeasurement.cs) reutiliza os cenários de [uma e duas passagens](../benchmarks/Reporting.Benchmarks/PaginationBenchmarks.cs) com 1.000 registros e cultura invariável. A versão com `Page.Total` reserva um rodapé de 8 mm. Compare cada variante com ela mesma no mesmo computador. O pico inclui o processo inteiro e as alocações abrangem todas as threads.

No Windows com SDK .NET 10.0.405, em Release, foram executados três processos independentes por variante. Cada processo verifica a contagem inicial, aquece por cinco lotes e mede 15 lotes de dez paginações. Os números abaixo são os intervalos observados entre processos.

| Cenário | Páginas | Mediana por relatório | Mediana de bytes alocados | Pico de memória residente em bytes |
| --- | ---: | ---: | ---: | ---: |
| Uma passagem | 23 | 4,257 a 4,992 ms | 3.305.564 a 3.305.608 | 66.453.504 a 68.222.976 |
| Duas passagens | 24 | 16,538 a 17,846 ms | 9.887.926 a 9.904.558 | 73.998.336 a 74.821.632 |

Para comparar a próxima revisão, use a mediana dos três processos. A dispersão relativa entre extremos ficou abaixo de 17% no tempo, 1% nas alocações e 3% no pico. Investigue aumentos acima de 20%, 1% e 5%, respectivamente, repetindo a referência e a revisão em condições iguais. São limites locais de investigação. Não use tempos absolutos para reprovar um agente de CI. Divergência de páginas, conteúdo, geometria ou cancelamento bloqueia a extração até ser explicada.

```powershell
dotnet test tests/Reporting.Layout.Tests -c Release
dotnet build benchmarks/Reporting.Benchmarks -c Release
$bench = "benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll"
1..3 | ForEach-Object {
    foreach ($mode in "single", "double") {
        dotnet $bench --pagination-baseline $mode
    }
}
```

## Ordem proposta para a refatoração

1. **R6B · Sessão de execução.** Manter os métodos públicos e o cache do compilador em [ReportPaginator](../src/Reporting.Layout/ReportPaginator.cs). Isolar avaliador, renderizador de modelos, teste da expressão, cancelamento, orçamento, destino de páginas, contadores, fontes preparadas, sub-relatórios resolvidos e cabeçalhos repetidos por execução. Preservar o compartilhamento deliberado do orçamento com sub-relatórios e a simulação de `KeepTogether`. Confirmar concorrência e descarte nos três modos.
2. **R6C · Quebras e colunas.** Separar decisões de espaço e avanço físico da emissão. Cobrir detalhe sem fonte, mestre/detalhe, grupos, etiquetas, altura calculada e crescimento dos controles.
3. **R6D · Emissão de bandas.** Isolar a emissão normal e dividida com referências para matrizes altas e largas, marcas-d’água, gradientes, recortes e scripts. Comparar texto e coordenadas em SVG e PDF, células e mesclagens em XLSX e seleção e ordem em JSON.

Repetir os testes e as medições a cada incremento. Manter alterações funcionais em entregas separadas. Para cada cenário novo, registrar a referência antes de mover a lógica correspondente.
