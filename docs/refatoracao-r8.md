# R8 · Qualidade e reprodução dos testes

[Roadmap](../ROADMAP.md) · [ADR 0006](adr/0006-qualidade-incremental.md) · [Inventário final](inventario-arquitetural-r9.md)

## A · Dependências

O [verificador](../tools/quality/architecture.py) lê a solução e as referências declaradas nos projetos, inclusive condicionais. Ele rejeita ciclos, destinos desconhecidos, projetos versionados de produção ou teste ausentes da solução e caminhos de produção para exemplos, testes ou ferramentas. Core permanece independente. Layout e Rendering não dependem da interface, de saídas nem de impressão. Hosting preserva a escolha de exportadores e os componentes Blazor não incorporam drivers de banco.

Na revisão final há 84 projetos, 294 referências distintas na origem e 137 entre projetos de produção. A análise estática não resolve referências dinâmicas por reflexão ou importadas por alvos MSBuild.

## B · Organização

[Directory.Build.props dos testes](../tests/Directory.Build.props) importa as regras da raiz e centraliza projetos de teste não empacotáveis e cinco referências comuns. A versão continua em Directory.Packages.props. Foram separados tipos de nível superior em 31 arquivos de testes, três de exemplos e um de benchmark. Tipos aninhados permanecem junto ao proprietário.

Nove projetos mantêm integração com os exemplos publicados. Quando a regra depende apenas de um desenho, construa a entrada mínima. O teste `Export_TextOnlyPage_EmitsNoDrawings` usa uma página com texto. O teste da tabela de vendas ainda valida o exemplo completo.

## C · Arquivos de referência

O [inventário](evidencias/r8-artefatos.csv) registra tamanho, hash, verificação estrutural e destino de cada um dos 151 arquivos encontrados em `out-novos/` e da referência HTML do Designer. A R0 contava 137 arquivos no diretório. Preservamos os originais como histórico e a referência HTML como material de consulta. A verificação de assinatura ou estrutura não atesta fidelidade visual.

Os quatro relatórios REPX dos testes de fidelidade do Designer e o par REPX/REPJSON de produtos estão em [tests/Fixtures](../tests/Fixtures/sha256.json). Os seis hashes conferem com os originais. O build copia essas entradas para o diretório de testes. Os 16 casos do Designer falham se faltar a entrada. Nenhum deles requer saídas locais de uma execução do Code First.

Para trocar uma referência, documente a diferença pretendida, revise o conteúdo e atualize apenas o hash correspondente no manifesto com `Get-FileHash -Algorithm SHA256`. O CI compara o conjunto de caminhos e os bytes.

## D · Cobertura

Antes de fixar [limites](../tools/quality/coverage.json), processamos os 26 relatórios distintos do [Windows na R7](https://github.com/afernandes/Omni.Report/actions/runs/49452321019). Havia 52 arquivos contando anexos repetidos. Cada par representa porcentagens de linhas e desvios.

| Escopo | R7 no GitHub | Limite | R8 local |
|---|---:|---:|---:|
| Total | 85,54 / 71,36 | 85 / 71 | 86,33 / 71,79 |
| Core | 95,11 / 77,54 | 94 / 76 | 95,11 / 77,54 |
| Layout | 91,16 / 78,49 | 90 / 77 | 91,16 / 78,49 |
| Serialization | 95,29 / 79,35 | 94 / 78 | 95,31 / 79,37 |
| Designer | 76,17 / 61,99 | 75 / 61 | 76,33 / 62,17 |

O [agregador](../tools/quality/measure_coverage.py) aceita arquivos instrumentados versionados em `src`, agrupa por assembly, caminho e linha e descarta anexos idênticos. Para desvios usa máximos por linha, pois Cobertura não fornece identificadores estáveis. O total soma os numeradores e denominadores. A R7 mediu 43 assemblies no Windows e a R8 local mediu 44, incluindo o destino portátil Android. Os conjuntos diferem também pela execução dos bancos e LuaLS. Evite atribuir toda variação a novos testes.

## E · Integração contínua

O [CI](../.github/workflows/ci.yml) mantém análise do SDK com `AnalysisLevel=latest`, nulabilidade e build com avisos como erros. Os arquivos C# adicionados, copiados, renomeados ou modificados passam por `dotnet format whitespace`. Para corrigir o conjunto local, use `--fix` no script abaixo. Inclua arquivos novos no índice antes de verificar. A lista deriva da diferença para a base do PR ou do push.

O job Windows instala LuaLS 3.19.4 com hash fixado, confere os resultados e publica o resumo de cobertura. A suíte Lua roda antes das demais, com cobertura e diagnóstico de travamentos. A validação dos resultados continua exigindo os projetos da solução original. Somente os testes SQL podem ser ignorados nesse job. O [workflow de banco](../.github/workflows/db-integration.yml) exige execução real quando mudam os conectores, DataConnect ou configurações compartilhadas. A suíte portátil inclui o fallback Android no Linux. O job Android compila separadamente a implementação real.

## F · Reprodução

Em um clone limpo no Windows, use Python 3.11 ou superior, SDK .NET 10, workloads MAUI Windows e Android, Docker com contêineres Linux e Microsoft Print to PDF. Defina `OMNIREPORT_TEST_LUALS` com o caminho absoluto para o executável do LuaLS. Use uma pasta de resultados nova por execução para evitar misturar TRX.

```powershell
python -B -m unittest discover -s tools/quality
python -B tools/quality/architecture.py
python -B tools/quality/format_changed.py 3654ff8
$env:OMNIREPORT_DB_TESTS = "1"
dotnet build OmniReport.slnx -c Release -warnaserror
dotnet test OmniReport.slnx -c Release --no-build --collect:"XPlat Code Coverage" --results-directory artifacts/r8/results --logger trx
python -B tools/quality/check_results.py artifacts/r8/results
python -B tools/quality/measure_coverage.py artifacts/r8/results
dotnet build src/Printing/Reporting.Printing.Android -c Release -p:OMNIREPORT_BUILD_ANDROID=true --artifacts-path artifacts/r8/android -warnaserror
```

A validação incluiu localização no Designer e Viewer, registro de saídas no host, catálogo de mapas isolado, recorte em contexto externo, cópias e intervalos de impressão, driver indisponível, impressão virtual, bancos em contêiner e LuaLS. Consulte o [resultado integrado](inventario-arquitetural-r9.md).
