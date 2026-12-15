# R5B · Contrato nativo do Omni.Report

**Contrato 1.0 implementado localmente.** Consulte o [guia de uso e migração](refatoracao-r5c-r5g.md) para o Designer, o Code First, a CLI e os limites de leitura.

## Decisão de autoria

Cada definição tem **uma página de design**. Há uma configuração de papel, uma banda de detalhe e no máximo um cabeçalho e um rodapé de cada escopo. O paginador pode produzir qualquer quantidade de páginas físicas. Não há coleção `pages`, guias extras ou política de reutilização entre páginas. O [item 57](../ROADMAP.md) registra o tema para estudo futuro.

O [esquema da definição](../schemas/omni/1.0/report.schema.json) e o [esquema do manifesto](../schemas/omni/1.0/manifest.schema.json) usam JSON Schema 2020-12. O leitor seleciona o contrato pelo par formato e versão. A validação não depende de chamadas à internet.

| Representação | Identificação | Uso |
|---|---|---|
| `.omnireport.json` | `format = omni.report` | JSON autossuficiente com fontes dos scripts e recursos incorporados |
| `.omnireport` | ZIP com `manifest.json` e `report.json` na raiz | Distribuição com arquivos de recursos separados |
| Diretório de projeto | Mesmo manifesto e mesmos caminhos do pacote | Edição com Git |

O formato interno é identificado pelo conteúdo. Um REPJSON com `schemaVersion = 1.0` continua sendo outro contrato. O documento preparado do Canvas (`.repdoc`) e a tradução RDL têm ciclos de vida próprios.

## Definição mínima

```json
{
  "format": "omni.report",
  "schemaVersion": "1.0",
  "name": "Blank",
  "pageSetup": {
    "unit": "mil",
    "paper": { "name": "A4", "width": 8268, "height": 11693 },
    "orientation": "portrait",
    "margins": { "top": 787, "right": 787, "bottom": 787, "left": 787 }
  },
  "detail": { "height": 0, "elements": [] }
}
```

- `pageSetup` usa inteiros em milésimos de polegada. A orientação aplica-se às dimensões originais do papel. Altura de papel zero indica bobina contínua. Uma coluna e espaçamento zero são os padrões. Etiquetas e marca-d’água pertencem à configuração da página.
- `reportHeader`, `pageHeader`, `groups`, `detail`, `pageFooter` e `reportFooter` têm posições explícitas. Grupos seguem a ordem do mais externo para o mais interno. O campo `pageBreak` representa a quebra efetiva. Listas opcionais ausentes equivalem a listas vazias.
- `dataSources` descreve os campos, relações, filtros, ordenações e campos calculados. Cada consumidor usa `dataSetName` explícito. O detalhe sem fonte recebe uma linha virtual mesmo quando o relatório declara outras fontes. O Tablix pode consumir sua própria fonte dentro dele. O [exemplo de vendas](../schemas/omni/1.0/examples/Sales.omnireport.json) exercita essa distinção.
- `parameters`, `variables`, `scripts`, `namedStyles`, `metadata` e `resources` pertencem à definição. Preservar `metadata.Language` ausente e a cadeia vazia como estados distintos. Consultas resolvidas, registros, cursores, credenciais e sessões de execução não fazem parte do contrato. O host resolve as conexões.
- Usar UTF-8 sem BOM na escrita, recuo de dois espaços, LF, ordem estável de propriedades e ordem ordinal para mapas. Preservar a ordem das coleções, a identidade dos elementos e o texto dos scripts. Rejeitar chaves JSON duplicadas antes de construir a árvore. Não gerar data de salvamento, ID novo ou versão do aplicativo a cada gravação.

## Valores, expressões e tipos

| Entrada | Significado |
|---|---|
| Propriedade ausente | Padrão do contrato ou herança de estilo |
| `false`, `0`, `""` | Literais explícitos, inclusive quando diferentes do valor herdado |
| `null` | Somente em campos que aceitam nulo, como o valor padrão de um parâmetro anulável |
| `{"$expr":"Fields.Active","$literal":true}` | Expressão vinculada com o literal que volta ao remover o vínculo |
| `{"$resource":"main"}` | Referência a uma entrada local do catálogo |

O literal preservado não substitui uma expressão com erro durante a execução. Campos intrinsecamente calculados, como a expressão de uma caixa de texto, usam apenas `$expr`. A CLI e o motor verificam os tipos, ciclos, fases e a disponibilidade de campos com as regras existentes do motor. Preservar o valor e a expressão separadamente evita perder o estado de edição ao remover o `fx`.

| Identificador | Representação de valor |
|---|---|
| `boolean`, `int32`, `double` | Booleano, inteiro de 32 bits e número JSON finito. Reservar `double` para grandezas não monetárias |
| `int64`, `decimal` | Texto numérico invariante sem expoente, sem separador de milhares e com ponto decimal quando aplicável. Exemplo `"12.50"` |
| `date`, `time`, `dateTime`, `dateTimeOffset` | Texto ISO 8601. Preservar a natureza da data e o deslocamento quando presente |
| `guid`, `binary`, `string` | GUID com hífens, Base64 e texto UTF-8 |
| `object` | Escalar JSON sem resolução de tipos CLR. Exigir um tipo específico quando a precisão for relevante |

O leitor deve verificar limites e precisão sem arredondamento implícito. Valores de parâmetros múltiplos preservam a ordem. Um valor padrão calculado usa `$expr`. Conjuntos de opções dependentes precisam de referências resolvíveis e sem ciclos.

## Componentes e extensões

`id` é estável e único no documento. `kind` identifica o componente e independe do nome da classe e do assembly. Os campos comuns ficam no elemento e o conteúdo específico fica em `properties`. Tipos externos usam um identificador qualificado, como `sample.expiry-badge`, e `componentVersion`. O catálogo autorizado pelo host resolve o tipo, inclusive nas células de matriz. Nenhuma definição pode instalar ou carregar um assembly por nome.

O esquema cobre a estrutura das famílias de elementos. O leitor .NET usa contratos tipados locais. A CLI também verifica as expressões de layout. A validação estrutural por si só não autoriza execução.

O campo `extensions` reserva objetos por identificador de extensão. Preservar seu conteúdo sem interpretação. Se faltar um componente ou propriedade, conservar o JSON original sem perda ou bloquear a gravação. Impedir execução incompleta e indicar o caminho JSON e o identificador afetado.

## Pacote e recursos

O [exemplo de recibo](../schemas/omni/1.0/examples/Receipt/) representa um pacote aberto em diretório. O manifesto indica `packageVersion`, `schemaVersion`, o ponto de entrada fixo `report.json`, capacidades obrigatórias e componentes externos. Um recurso tem `id`, `mediaType` e exatamente uma origem, `base64` ou `path`. O JSON independente só admite recursos incorporados. O pacote pode usar arquivos em `resources/`, `scripts/`, `subreports/` e `localization/`.

O leitor de pacotes verifica a correspondência das versões, existência e unicidade dos recursos, referências circulares, conteúdo Base64 e limites de tamanho e quantidade. Recusar caminhos absolutos, travessia, colisões após normalização e entradas duplicadas. Resolver entradas dentro do pacote sem extrair em caminhos escolhidos pelo arquivo. Ler ou validar nunca executa código, abre conexões ou busca recursos externos. A autorização de scripts pertence ao host.

## Compatibilidade e migração

| Situação | Comportamento esperado |
|---|---|
| Formato ou versão não reconhecidos | Diagnóstico e bloqueio de gravação. Preservar o arquivo original |
| Versão anterior suportada | Migrar uma cópia em memória por passos crescentes, sem ciclos ou lacunas. Validar antes de substituir o destino |
| Versão futura | Bloquear edição nesta primeira versão. Só admitir escrita após comprovar preservação integral |
| Capacidade obrigatória ausente | Indicar a dependência e bloquear execução e sobrescrita |
| REPX e REPJSON atuais | Converter separadamente usando os leitores da R5A. Comparar modelos, propriedades, saídas e recursos antes de retirar os leitores |
| RDL | Manter importação e exportação separadas, com os diagnósticos estritos e permissivos existentes |

A versão do pacote, da definição, de cada módulo de script e dos componentes evoluem de forma independente. A versão do produto não participa da escolha do esquema. As migrações registradas pelo aplicativo atuam em memória.

## Como verificar

Os testes de contrato usam Python e `jsonschema` apenas para validar a especificação, sem dependência no produto .NET. Executar na raiz em um ambiente virtual de desenvolvimento.

```powershell
python -m pip install jsonschema==4.26.0
python -B tests/Serialization.Contracts/test_native_schema.py
```

Para liberar o formato, exigir leitura e escrita com equivalência semântica, saída determinística, preservação de propriedades desconhecidas ou bloqueio explícito, testes de falhas de migração sem alteração do original e comparação com as referências da [R5A](refatoracao-r5a.md). Validar Designer e Code First antes de trocar o padrão de salvamento.
