# R9 · Encerramento da revisão arquitetural

[Roadmap](../ROADMAP.md) · [Auditoria original](auditoria-arquitetural-r0.md) · [Inventário por projeto e por método](inventario-projetos-r9.md) · [Reproduzir a R8](refatoracao-r8.md)

## Resultado em 15/12/2026

A revisão reduziu a concentração de código nos pontos de entrada do Designer e da paginação. A solução cresceu em tamanho total. A maior concentração restante por arquivo está na tradução RDL. O catálogo de funções escalares continua sendo o método com mais decisões sintáticas.

Repetimos o método da [R0](inventario-arquitetural-r0.md) sobre a revisão local `f810eef`. Contamos arquivos físicos C#, Razor, CSS e JavaScript em `src`, excluindo `wwwroot/lib`. O Roslyn mediu membros com corpo ou expressão e os critérios sintáticos da auditoria. A última linha da tabela usa a união dos dois critérios anteriores.

| Indicador | R0 | R9 |
|---|---:|---:|
| Projetos da solução | 82 | 84 |
| Referências diretas | 289 | 294 |
| Referências entre projetos de produção | 138 | 137 |
| Projetos em ciclos | 0 | 0 |
| Arquivos de produção | 874 | 1.003 |
| Linhas físicas de produção | 77.995 | 80.743 |
| Arquivos acima de 500 linhas | 30 | 25 |
| Arquivos com pelo menos 1.000 linhas | 8 | 2 |
| Membros medidos | 2.867 | 3.101 |
| Acima de 80 linhas | 52 | 45 |
| Pelo menos 20 decisões | 36 | 32 |
| Membros para revisão | 59 | 52 |

Os novos projetos são a CLI e os testes portáteis de impressão. A análise Roslyn dos 1.358 arquivos C# não encontrou mais arquivos com múltiplas declarações de tipos de nível superior segundo a regra da R0. Delegados e tipos aninhados ficam fora da contagem.

## Responsabilidades

Os valores abaixo medem o arquivo indicado. Parte do conteúdo passou a colaboradores e módulos específicos.

| Responsabilidade | R0 → R9 em linhas | Mudança e limite |
|---|---|---|
| Interações e estilos | designer.js 2.495 → 317, components.css 1.340 → 11 | Entradas menores compõem módulos por interação e por estilo. |
| Designer | ReportDesigner.razor.cs 1.020 → 155 | Sessões de prévia, documentos, comandos, seleção e saídas com ciclo de vida definido. |
| Modelo de edição | ElementViewModel.cs 1.227 → 949 | Estado comum, texto e linha isolados. Outros mapeamentos continuam no modelo. |
| Conexões | DesignerDataConnect.cs 512 → 302 | Provedores registrados e drivers no módulo opcional. |
| Paginação | ReportPaginator.cs 1.492 → 81 | Sessão por execução, avanço e emissão separados. ExecutePassAsync ainda concentra a sequência de passagem. |
| Renderização | BandRenderer.cs 1.023 → 733 | Medição e desenho de texto compartilham a regra de altura. RenderElement ainda coordena várias famílias. |
| REPX e REPJSON | Leitores 699 → 655 e 690 → 636. Escritores 891 → 827 e 918 → 819 | Tablix isolado. Permanecem caminhos legados para preservar relatórios existentes. |
| RDL | RdlImporter.cs 1.417 → 1.406 e RdlWriter.cs 1.203 → 1.210 | A extração de matrizes foi dirigida pela interoperabilidade. Ambos continuam extensos. |
| Expressões | ExpressionEvaluator.cs 847 → 847 | A troca do despacho de funções ficou fora da mudança de paginação. |

Uma busca por janelas coincidentes de 12 linhas C# de produção, com mais de 235 caracteres incluindo separadores, encontrou 39 janelas entre arquivos de nomes diferentes em cada revisão. Dezesseis envolvem ChartRenderer e KpiRenderer. As janelas se sobrepõem e apontam possíveis regras compartilháveis. Não há evidência de redução global de duplicação.

## Testes e fidelidade

A R0 não executou uma suíte integral comparável. A [R7](inventario-arquitetural-r7.md) registrou 2.964 testes locais. Na R8, dois clones independentes permitiram verificar a independência das pastas de saída. O primeiro detectou uma asserção de texto aplicada indevidamente ao teste de WebP. Após a correção, o segundo compilou em Release sem avisos ou erros e executou **2.972 testes em 27 projetos, todos aprovados**. Os oito casos adicionais cobrem seleção e cópias, fallback Android e substituição local de mapa. Outros 11 testes verificaram as ferramentas Python.

A cobertura foi de 27.507/31.861 linhas e 17.453/24.312 desvios. A execução incluiu 36 testes com SQL Server, PostgreSQL e MySQL, 11 de Lua e 25 do spooler do Windows. O driver Android compilou com o workload próprio. A execução local usou impressão virtual e bUnit. Não houve prova em impressora física, dispositivo Android nem nova sessão interativa no navegador. Os oito checks do [PR da R7](https://github.com/afernandes/Omni.Report/pull/349) passaram. A configuração posterior da R8 foi verificada localmente.

A comparação com a referência da R6 para os exemplos 01, 13, 17, 18, 19, 20, 21, 23, 26, 27 e 28 preservou as 18 páginas. Conferimos os arquivos SVG e JSON, 8.775 registros de letras e posições dos PDFs, além de planilhas, textos compartilhados e estilos dos XLSX. Metadados binários variáveis ficaram fora da comparação.

## Desempenho

A R0 não dispõe dessa medição. Usamos o binário de referência da [R6](refatoracao-r6b-r6d.md) e a compilação do segundo clone. No Windows, cada cenário processou 1.000 registros em Release com `--pagination-baseline single --steady` ou `--pagination-baseline double --steady`. Alternamos a ordem das versões e usamos a mediana de três processos por cenário, cada um com 30 lotes de aquecimento e 25 amostras.

| Cenário | Páginas | Tempo R6 → R9 | Alocação em bytes | Pico residente em bytes |
|---|---:|---:|---:|---:|
| Uma passagem | 23 | 4,975 → 5,157 ms | 3.264.776 → 3.265.196 | 70.471.680 → 70.361.088 |
| Duas passagens | 24 | 7,531 → 7,590 ms | 9.540.848 → 9.541.104 | 76.193.792 → 76.681.216 |

O tempo aumentou cerca de 3,7% e 0,8%. A variação absoluta relativa das alocações ficou abaixo de 0,02% e a do pico abaixo de 0,7%. Nenhum aumento ultrapassou os limites locais de investigação da [R6A](refatoracao-r6a.md), de 20%, 1% e 5%. Consulte as [12 medições](evidencias/r9-paginacao.csv). Não extrapole os resultados para outros volumes, fontes ou equipamentos.

## Decisões e riscos

- **Encerrados** C1 e C2, R1 a R4K, R5 de página única, R6 de paginação, R7A a F, R8A a F e o inventário R9. Os critérios de aceite e as respectivas evidências estão no [roadmap](../ROADMAP.md).
- **Adiados para necessidades independentes** o estudo de mais de uma página de desenho, o despacho de funções escalares e a decomposição adicional dos caminhos legados. Alterações nesses contratos pedem casos de uso e testes próprios. Uma nova família RDL deve incluir equivalência de leitura, escrita e diagnósticos de perda.
- **Dispensados** excluir em massa as saídas antigas, criar projetos para toda dependência transitiva ou dividir cada arquivo ao atingir 500 linhas. O [inventário de artefatos](evidencias/r8-artefatos.csv), os testes de comportamento e as fronteiras por responsabilidade permitem decisões específicas. A mudança de testes não alterou o contrato público dos templates.
- **Riscos residuais** incluem a escolha de contexto externo sem recorte, a materialização da seleção em exportadores não incrementais e as diferenças entre drivers. A cobertura não comprova equivalência visual nem cobre o Android real.

As decisões estão nos registros de [confiança](adr/0001-confianca-na-execucao-de-csharp.md), [cultura](adr/0002-cultura-invariavel.md), [extensibilidade](adr/0003-composicao-e-extensibilidade.md), [formatos](adr/0004-formatos-de-relatorio.md), [isolamento](adr/0005-isolamento-da-execucao.md) e [qualidade](adr/0006-qualidade-incremental.md).
