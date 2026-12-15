# ADR 0004 · Formatos de definição e de execução

**Aceito** · [Contrato 1.0](../refatoracao-r5b.md) · [Migração](../refatoracao-r5c-r5g.md)

## Contexto

A definição editável precisa viajar com recursos e scripts, permitir revisão textual e identificar a versão do contrato. Uma exportação pronta para impressão tem outro ciclo de vida.

## Decisão

Manter uma página de desenho por definição. A paginação pode gerar várias folhas físicas. Usar `.omnireport` como pacote ZIP com manifesto e recursos e `.omnireport.json` para intercâmbio textual. Ambos representam o mesmo contrato lógico. Tratar REPX e REPJSON como formatos legados e RDL como integração sujeita a perdas. Um documento preparado `.repdoc` serve para reproduzir o resultado.

## Consequências

Um formato por mecanismo de autoria duplicaria regras. Validar equivalência semântica entre formatos nativos, preservar os exemplos legados e testar diagnósticos do RDL permissivo e estrito. A presença de scripts no arquivo não concede permissão de execução. O estudo de múltiplas páginas de desenho e do escopo de seus dados depende de um caso concreto.
