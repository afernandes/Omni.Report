# ADR 0006 · Qualidade incremental

**Aceito** · [Reprodução e resultados](../refatoracao-r8.md)

## Contexto

Uma suíte verde pode esconder um arquivo local ausente ou uma integração ignorada. Somar as taxas de vários projetos também conta o mesmo código de produção repetidamente.

## Decisão

Verificar o grafo declarado e os hashes de entradas versionadas antes do build. Aplicar formatação aos arquivos C# do conjunto de mudanças e manter os analisadores ativos. Conferir TRX por projeto. Executar os testes de banco em processo dedicado no GitHub e aceitar somente essa dispensa no job geral do Windows.

Adotar limites globais e por módulo em [coverage.json](../../tools/quality/coverage.json), calibrados pela execução Windows da R7. Usar a união de linhas e o maior número de desvios cobertos por linha. Elevar os limites após ganhos repetíveis em execuções comparáveis. Qualquer redução exige explicação, medições antes e depois e revisão do contrato afetado.

## Consequências

Evitar reformatação geral e limites uniformes arbitrários. A agregação conservadora pode subestimar caminhos exercitados por suítes diferentes. A cobertura mede código instrumentado e precisa de testes de conteúdo e de falha. Manter cenários de integração com os exemplos publicados quando o próprio exemplo fizer parte do contrato.
