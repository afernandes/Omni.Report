# P3.4E · GS1, etiquetas logísticas e Digital Link

**Opção C aprovada.** E.1 a E.4 implementam catálogo, validação, GS1 DataMatrix, GS1-128 e Digital Link. E.5 entrega exemplos, medições e verificação digital. O [guia de validação GS1](gs1-validacao.md) mostra os três caminhos de autoria. A legenda pode ser conferida antes da impressão. O domínio da URI é configurado na aplicação.

## Decisão de produto

O autor informa os identificadores de aplicação (AIs) uma vez. O Omni.Report valida os valores e produz a representação exigida pelo destino. Uma etiqueta pode compartilhar os dados entre um símbolo para o estoque e um QR para o consumidor. O domínio do link pertence à aplicação. A renderização funciona offline, inclusive em um serviço de impressão.

| Uso | Dados gravados | Símbolo | Primeira entrega |
|---|---|---|---|
| Rastreabilidade compacta | Cadeia de elementos GS1 | GS1 DataMatrix ECC200 | E.3 |
| Logística com leitura linear | Cadeia de elementos GS1 | GS1-128 | E.3 |
| Celular e varejo | URI GS1 Digital Link | QR Code convencional | E.4 |
| Leitor industrial com suporte a URI | URI GS1 Digital Link | Data Matrix convencional | E.4 |

GS1 QR Code com FNC1 em primeira posição é outro modo. Fica fora do primeiro recorte, assim como Digital Link comprimido, outros tipos de chave primária para URI, serviço resolvedor, verificação de titularidade, certificação e regras regulatórias por país. A [diretriz de varejo](https://ref.gs1.org/guidelines/2d-in-retail/) diferencia os portadores e a transição com dupla marcação. Preservar o EAN/UPC quando exigido. A troca depende da aplicação e dos leitores do destinatário.

## Base normativa e referências de produto

- [Especificações Gerais GS1 26.0.0](https://ref.gs1.org/standards/genspecs/26.0.0/), especialmente regras de associação, simbologias e tabelas de aplicação. Conferir as [notificações de mudança](https://ref.gs1.org/standards/genspecs/gscn/) antes de fechar os vetores.
- [GS1 Digital Link URI Syntax 1.7.0](https://ref.gs1.org/standards/digital-link/uri-syntax/1.7.0/) e [padrão do resolvedor](https://ref.gs1.org/standards/resolver/). Construir a URI e publicar/redirecionar o conteúdo web são responsabilidades distintas.
- [Dicionário e testes de sintaxe](https://github.com/gs1/gs1-syntax-dictionary), [GS1 Barcode Syntax Engine](https://github.com/gs1/gs1-syntax-engine) e [AIs publicados](https://ref.gs1.org/ai/). Congelar versão, origem, licença, avisos e hash do conjunto usado. Revisar alterações em PR, sem atualização automática durante impressão. Usar o motor de referência nos testes. Seu wrapper .NET usa biblioteca nativa.
- [Regra do FNC1](https://support.gs1.org/support/solutions/articles/43000734429-does-datamatrix-require-the-use-of-the-function-1-character-) e [guia de preparação para 2D](https://ref.gs1.org/sme-guidance/solution-provider-2d-readiness/). Confrontar resumos com a tabela normativa do perfil escolhido.

| Produto | Evidência documental | Decisão para o Omni.Report |
|---|---|---|
| FastReport .NET | [GS1 DataMatrix](https://www.fast-report.com/public_download/docs/FRNet/online/en/api/FastReport.Barcode.BarcodeGS1Datamatrix.html) dedicado e [GS1-128 no manual](https://www.fast-report.com/public_download/docs/FRNet/FRNetUserManual-en.pdf#page=81) com AIs entre parênteses | Oferecer colagem assistida com confirmação dos campos e modo GS1 explícito |
| DevExpress | [GS1 Data Matrix](https://docs.devexpress.com/XtraReports/12327/feature-guide-to-devexpress-reports/use-report-controls/use-bar-codes/gs1--data-matrix) e [GS1-128](https://docs.devexpress.com/XtraReports/11924/feature-guide-to-devexpress-reports/use-report-controls/use-bar-codes/gs1-128-ean-128-ucc) com marcador FNC1 configurável e texto legível | Gerar a legenda separadamente e exibir separadores no diagnóstico |
| Telerik Reporting | [GS1-128](https://www.telerik.com/products/reporting/documentation/report-items/barcode/1d-barcodes/1d-specifications) insere o primeiro FNC1 e deixa separadores internos para o autor. [Data Matrix](https://www.telerik.com/products/reporting/documentation/report-items/barcode/2d-barcodes/data-matrix) oferece AsciiGS1 | Automatizar os separadores segundo a tabela de comprimento predefinido |
| Stimulsoft | [Manual GS1](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Report_Internals/BarCodes/2D_Barcodes/Support_for_GS1_standard.html) apresenta GS1-128, GS1 DataMatrix e menciona Digital Link em QR | Separar a escolha de sintaxe da simbologia e mostrar a URL final |

Comparação documental. A menção a Digital Link não comprova um construtor estruturado com validação completa. Não houve execução dos produtos concorrentes.

## Vetor comum e prova de dimensionamento

Dados fictícios para teste, com GTIN de exemplo da especificação. Não representam atribuição comercial. O domínio example.org não oferece uma página de produto.

| AI | Valor | Papel |
|---|---|---|
| 01 | 09520123456788 | GTIN, chave primária |
| 17 | 271231 | Validade em 31/12/2027 |
| 10 | ABC1 | Lote |
| 21 | 12345 | Série |

A legenda apresenta os identificadores entre parênteses.

~~~text
(01)09520123456788(17)271231(10)ABC1(21)12345
~~~

O diagnóstico do símbolo pode representar os tokens funcionais desta forma.

~~~text
<FNC1>01095201234567881727123110ABC1<FNC1>2112345
~~~

Os parênteses de AI não entram na cadeia. O lote demanda separação porque há outro AI depois. O último campo dispensa separador final. Decidir pela tabela de comprimento predefinido, inclusive para campos que têm comprimento fixo mas não pertencem à tabela. Um leitor pode transmitir o separador como GS, ASCII 29. Distinguir esse byte do FNC1 inicial e do identificador de simbologia retornado pelo leitor.

Os mesmos dados produzem a seguinte URI não comprimida.

~~~text
https://example.org/01/09520123456788/10/ABC1/21/12345?17=271231
~~~

A ordem dos qualificadores segue a chave. A validade vai na consulta. Codificar cada valor uma única vez, inclusive barra, percentual e caracteres reservados. No QR e Data Matrix com URI, usar o texto da URI sem prefixo FNC1. Omitir lote ou série de um link público exige seleção explícita pelo autor, pois altera o conjunto de dados exposto.

### Medição local na área de 54 × 17 mm do exemplo 27

Teste isolado com o assembly Release da P3.4D, QR em modo byte com correção M, Data Matrix quadrado, margens padrão e 203 DPI. A URI curta termina no GTIN. O ZXing-C++ recuperou as duas URIs em quatro imagens sintéticas ampliadas a seis pixels por módulo. As medidas físicas são calculadas. A leitura das imagens não simula impressão a 203 DPI.

| URI | Portador | Módulos com margem | X em mm | Pontos por módulo |
|---|---|---:|---:|---:|
| 37 bytes | QR | 37 × 37 | 0,4595 | 3,672 |
| 37 bytes | Data Matrix | 24 × 24 | 0,7083 | 5,661 |
| 64 bytes | QR | 45 × 45 | 0,3778 | 3,019 |
| 64 bytes | Data Matrix | 34 × 34 | 0,5000 | 3,996 |

Na [tabela 5-46 da edição 26](https://ref.gs1.org/standards/genspecs/#page=412), para o cenário de varejo geral no PDV sem distribuição geral, X mínimo é 0,396 mm, alvo 0,495 mm e máximo 0,990 mm. Margem de 4X para QR e 1X para Data Matrix. O QR longo precisa de pelo menos 17,82 mm por lado na geometria contínua. A 203 DPI, quatro pontos inteiros por módulo levam a cerca de 22,52 mm. Calcular a dimensão no dispositivo e conferir arredondamento e área livre. Aumentar somente o DPI não muda X em mm. Esses limites não são universais. O alerta genérico da P3.4D de dois pontos deixa passar esse caso.

## Plano de implementação

### E.1 · Modelo compartilhado e catálogo versionado

- Manter um único BarcodeElement. Separar formato de conteúdo (comum, elementos GS1, URI Digital Link), simbologia física e perfil de aplicação. Filtrar combinações inválidas nos três caminhos de autoria. Sem inferência por aparência do texto.
- Em Reporting.Core, representar a configuração imutável, os AIs como strings, seus valores literais ou expressões e uma chave estável por linha. Evitar novos campos independentes de lote, GTIN e validade no controle. Resolver as expressões em Reporting.Layout dentro da banda.
- Em Reporting.Barcode, implementar o catálogo e as regras em C# gerenciado, sem referências ao Core, Blazor, rede ou biblioteca nativa em produção. Compartilhar o resultado entre o desenho, a inspeção e o Canvas mínimo. Reutilizar BarcodeInspector e BarcodePrintAnalysis. Organizar por funcionalidade, uma classe por arquivo.
- Fixar um subconjunto inicial com 00 (SSCC), 01 (GTIN), 10 (lote), 11 (produção), 15 (consumo preferencial), 17 (validade) e 21 (série). Distinguir AI desconhecido de AI conhecido ainda sem suporte. Expandir posteriormente para 02 + 37 com as associações exigidas, 22 e medidas como 310n. O catálogo público completo não será promessa de suporte integral.

**Aceite** · Catálogo rastreável, ensaios contra a referência, nenhum pacote nativo ou dependência do motor de bandas no Canvas. Compilar consumidores mínimos fora do repositório.

### E.2 · Validação por registro e representação legível

- Validar comprimentos, caracteres, dígitos verificadores, repetições e associações obrigatórias ou incompatíveis. Preservar zeros. AI 01 tem 14 dígitos, AI 00 tem 18. Oferecer conversão explícita de GTIN-8/12/13 válido para 14 posições. Não inventar, corrigir nem atribuir identificadores.
- Datas tipadas sem conversão de fuso, validação de calendário e representação AAMMDD conforme AI, perfil e regra de século. Tratar dia 00 apenas onde permitido. Distinguir validade e consumo preferencial. Rejeitar ausência de valor exigido, extravasamento e ambiguidades na colagem.
- Produzir dados estruturados, texto legível e tokens de codificação distintos. Não montar uma expressão concatenando dados do usuário. Diagnósticos com código, AI, controle e ocorrência, sem valores sensíveis em logs. Em erro, não gerar símbolo parcial nem substituir por código comum. Na prévia, identificar o registro e continuar. Em lote estrito, interromper antes do envio à impressora, com preparação intermediária quando necessária.

**Aceite** · Vetores válidos e inválidos, anos bissextos, zeros, dados ausentes, lote seguido de série, caracteres reservados e diferenças por cultura. Mesma saída das regras em todas as APIs.

### E.3 · GS1 DataMatrix e GS1-128 · Implementada

- Adaptar o ECC200 existente no nível de palavras-código. Inserir FNC1 em primeira posição e separadores funcionais onde exigido. Incluir sobrecarga de codificação na seleção de dimensão e na capacidade exibida. Manter a codificação comum intacta.
- Ampliar o atual subconjunto B do Code 128 para alternância B/C com tratamento funcional de FNC1 e cálculo do verificador do símbolo. Rejeitar conteúdo fora do repertório suportado. Conferir o [limite de 48 caracteres de dados e 165,10 mm com margens](https://ref.gs1.org/standards/genspecs/#page=359), além das regras do perfil. Contar AIs e FNC1 separadores. Excluir início, FNC1 inicial, verificador do símbolo e parada.
- Gerar texto legível (HRI) independentemente da cadeia codificada. Reservar área sem invadir margens. Validar dimensão X, altura linear e margens conforme aplicação. Não esticar módulos para preencher a caixa.

**Aceite** · Leitor independente deve distinguir GS1 DataMatrix e GS1-128 pelos identificadores AIM esperados, respectivamente ]d2 e ]C1, além de conferir bytes, separadores e valores. Testar orientações 0°, 90°, 180° e 270° e ausência de regressões no Code 128 e ECC200 comuns.

### E.4 · Digital Link e autoria nas três interfaces · Implementada

- Gerar URI HTTPS não comprimida, com GTIN como chave, qualificadores 10 e 21 e atributos admitidos pelo perfil. Permitir somente base configurada ou autorizada pelo host. Rejeitar credenciais, consulta ou fragmento na base. Não consultar, resolver ou abrir URLs durante geração, validação ou impressão.
- No editor existente, incluir seletor de formato e grade de AI, descrição, valor, fx e erro por linha. Colagem assistida, reordenação, remoção, desfazer/refazer, escolha de registro e prévia da legenda ou URI. Mostrar impacto da escolha dos campos na área necessária e alertar sobre dados publicados na URL. A grade vira uma lista empilhada em 393 px.
- Code First usa o mesmo modelo de autoria, com literais e expressões individuais. Canvas recebe valores resolvidos e usa o mesmo codificador e análise de impressão. Persistir configurações e vínculos no JSON nativo, pacote, REPX e REPJSON. REPDOC v4 continua armazenando o desenho pronto. RDL deve sinalizar perda em leitores externos e respeitar modo estrito.

**Aceite** · Analisar a URI com o motor GS1 de referência, comparar os AIs recuperados e ler QR e Data Matrix sem FNC1 inicial. Cobrir caracteres reservados, domínio inválido, dados privados, ordem, vínculos e reabertura. Conferir português e inglês, teclado, temas e telas estreitas.

### E.5 · Validação integrada e exemplos · Implementada

- E.5.1 · Exemplo 37 com SSCC em GS1-128.
- E.5.2 · Exemplo 38 com rastreabilidade por GTIN, lote, série, fabricação e validade em GS1 DataMatrix.
- E.5.3 · Exemplo 39 com EAN-13 e QR Digital Link do mesmo produto.
- E.5.4 · Paginação de 10 mil e 100 mil etiquetas distintas por cenário, com tempo até a primeira página, tempo total, memória, ordem e diagnósticos.
- E.5.5 · Conferência pelo motor GS1 e pelo ZXing-C++, reprodução de REPDOC, prévia, PDF, SVG, Skia, GDI e impressão virtual. Verificação a 203, 300 e 600 DPI e regressão das quatro orientações.

Consulte as [instruções, medições e limitações](gs1-etiquetas.md). A homologação física continua pendente em cada combinação de mídia, equipamento e leitor. A publicação de pacotes permanece independente.
