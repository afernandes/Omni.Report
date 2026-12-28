# P3.4F · PDF417

**Opção B aprovada. F.1 a F.5 implementadas.** Consulte o [guia de uso e validação](pdf417.md). Entregar PDF417 completo no controle Código de barras existente. Uma implementação vetorial deve atender ao Designer, Code First e Canvas Low Level. O primeiro caso de uso será um comprovante de expedição com uma referência textual por volume. A escolha do formato depende do leitor e da integração do cliente. Para uso em celular com URL, o exemplo 39 permanece a referência.

## Comparação das referências

| Referência | O que foi confirmado | Decisão proposta |
| --- | --- | --- |
| [FastReport .NET](https://www.fast-report.com/public_download/docs/FRNet/online/en/UserManual/en-US/Fundamentals/ReportObjectsFundamentals/Barcodes/PDF417.html) e [implementação aberta](https://github.com/FastReports/FastReport/blob/master/FastReport.Base/Barcode/BarcodePDF417.cs) | Controle de barras, linhas, colunas, proporção, tamanho em pixels, página de código, compactação, correção e legenda | Usar o mesmo controle. Calcular em módulos e milímetros para preservar a geometria entre resoluções. |
| [DevExpress Reports](https://docs.devexpress.com/eud/eud-for-devexpress-reports/reporting-for-desktop/report-designer/report-designer-for-winforms/use-report-elements/use-bar-codes/pdf417) | Grade lógica, compactação, correção, relação Y/X e opção Truncate Symbol | Separar altura da linha e proporção total. Truncate Symbol altera a estrutura lateral do símbolo. Não significa cortar dados. |
| [Telerik Reporting](https://www.telerik.com/products/reporting/documentation/report-items/barcode/2d-barcodes/pdf417) | Modos Auto, Text, Byte e Numeric, correção e controle da grade. A documentação alerta para descarte de caracteres incompatíveis ou excedentes. | Oferecer os quatro modos. Rejeitar perda de dados com diagnóstico por ocorrência. |
| [Stimulsoft](https://docs.stimulsoft.com/Stimulsoft.Reports.Dashboards.User.Manual/Report_Internals/BarCodes/2D_Barcodes/PDF417) | Linhas e colunas automáticas independentes, proporção total e altura da linha em módulos | Permitir travar um eixo ou ambos e apresentar a grade efetiva na prévia. |

A comparação cobre as propriedades documentadas. Não houve teste de desempenho dos concorrentes. A referência normativa é a [ISO/IEC 15438](https://www.iso.org/standard/65502.html). Conferir os vetores antes de declarar conformidade. Referências técnicas complementares são o [manual Zint](https://zint.org.uk/manual/chapter/6/), o [Barcode4J](https://barcode4j.sourceforge.net/trunk/symbol-pdf417.html) e o [codificador ZXing](https://github.com/zxing/zxing/tree/master/core/src/main/java/com/google/zxing/pdf417/encoder).

## Arquitetura e alternativas

| Opção | Vantagem | Custo e risco |
| --- | --- | --- |
| A · Biblioteca externa obrigatória | Menor esforço inicial para codificar | Nova dependência para todos os consumidores de Reporting.Barcode. Exige adaptar escala, margens, dimensões e diagnósticos. |
| **B · Implementação gerenciada em Reporting.Barcode** | Mantém as dependências mínimas e o controle das medidas. Permite reutilizar a geometria e o fluxo de testes atuais. | Maior esforço na compactação, correção e validação dos padrões de barras. Exige revisão de licença e vetores de referência. |
| C · Provedor opcional | Isola uma biblioteca de terceiros | O registro atual não injeta provedores do host em todos os caminhos. Exigiria resolver disponibilidade no Designer, paginação, arquivos e Canvas. |

Na opção B, foi adotada uma adaptação delimitada da tabela de padrões do ZXing com revisão fixada, origem, licença e atribuição no pacote, seguindo o precedente do ECC200. Se a origem ou a licença não puder ser confirmada, interromper a incorporação e reavaliar. Nenhum servidor, fonte tipográfica especial ou componente nativo na execução. Leitores externos ficam na validação.

### O que existe e o que muda

- [Reporting.Barcode](../src/Reporting.Barcode/EncodingModel) possui `BarcodeFamily.Stacked`, ainda sem codificador registrado. Criar a pasta `Pdf417` com opções, compactação, cálculo da grade, correção e emissão de barras separados por responsabilidade. Integrar `Pdf417BarcodeEncoder` ao registro padrão. A interface atual recebe texto. Oferecer bytes na API específica sem quebrar os codificadores existentes. A correção usa aritmética módulo 929, distinta da usada no ECC200.
- [BarcodeElement](../src/Reporting.Core/Elements/Barcodes/BarcodeElement.cs) já tem `TextEncoding`, `QuietZoneModules`, `Angle` e `ShowText`. Reutilizar os nomes e definir padrões por simbologia. As propriedades `MatrixColumns` e `MatrixRows` contam módulos ECC200. Em PDF417, uma coluna de dados corresponde a uma palavra de código por linha. Usar `Pdf417Columns`, `Pdf417Rows`, `Pdf417RowHeight`, `Pdf417Compaction` e `Pdf417ErrorCorrection`. Não sobrecarregar `QrEcc`. Centralizar padrões na criação, na troca de simbologia e na leitura de arquivos.
- [BarcodeInspector](../src/Reporting.Layout/Barcodes/BarcodeInspector.cs) recebe a definição e o texto. Consolidar a resolução das opções e da área útil para que o teste por registro e o [renderizador](../src/Reporting.Layout/Internal/Barcodes/BarcodeRenderer.cs) utilizem os mesmos dados resolvidos. A legenda hoje é condicionada a linear ou GS1. Centralizar essa decisão também no editor. Usar legenda opcional de uma linha para texto, desativada por padrão em PDF417, sem imprimir bytes brutos.
- [BarcodePrintAnalysis](../src/Reporting.Barcode/EncodingModel/BarcodePrintAnalysis.cs) já preserva proporções não lineares. O limite genérico de margem atual é 1 X. Torná-lo dependente da simbologia, sem alterar o resultado dos formatos existentes. Mostrar grade, palavras de dados, preenchimento, correção, módulo X e altura de linha. Não confundir a capacidade de dados com a capacidade total.
- [CanvasPage.MatrixCode](../src/Rendering/Reporting.Canvas/Fluent/CanvasPage.cs) já recebe barras normalizadas e dimensões. Reutilizar essa entrada no Canvas mínimo. O atalho `page.Pdf417(...)` pode seguir o padrão de `CanvasDataMatrixExtensions` em Reporting.Layout. A rota mínima com Reporting.Canvas e Reporting.Barcode deve funcionar sem Core, Layout, Designer ou Skia obrigatórios.
- [BandRenderer](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs) resolve o conteúdo como texto. Para dados binários em todas as formas de autoria, propor um modo explícito Base64 com decodificação estrita para bytes. Nunca adivinhar pelo conteúdo. Separar o transporte Base64 da compactação Byte. Preservar zeros iniciais e rejeitar conversão com substituição. A API direta também aceita bytes.

## Contrato proposto

| Configuração | Comportamento |
| --- | --- |
| Forma | PDF417 completo. Deixar Compact, MicroPDF417 e Macro PDF417 para decisões separadas. |
| Grade | 1 a 30 colunas e 3 a 90 linhas. Zero representa automático em cada eixo na definição. Até 928 posições no total, incluindo descritor, enchimento e correção. |
| Compactação | Auto por padrão. Text, Numeric e Byte explícitos. Numeric aceita apenas dígitos ASCII. Preservar zeros e comparar sequências de bytes no leitor. |
| Texto | UTF-8 com indicação ECI quando necessária. ASCII e Latin-1 estritos. Testar acentos e caracteres fora de Latin-1. Binário sem ECI de texto. |
| Correção | Auto ou níveis de 0 a 8, com 2 elevado a (nível + 1) palavras de correção. Zero é válido e não significa Auto. Auto usa os níveis 2 a 5 conforme o volume de dados. Proibir redução silenciosa de nível solicitado. |
| Dimensões | Proposta inicial de altura de linha 3 X, margem livre de pelo menos 2 X nos quatro lados e rotação 0°, 90°, 180° ou 270°. X é a largura do módulo estreito. Conferir requisitos de cada aplicação. |
| Ajuste | Descontar a legenda, inverter os eixos nos quartos de volta e escolher a grade válida que maximiza X na área disponível. Desempatar por menor preenchimento e depois menor número de colunas. Na API sem caixa usar proporção alvo 3:1. Não usar o DPI para escolher a grade. |
| Falhas | Usar diagnósticos BAR do projeto, sem conteúdo sensível, com controle e ocorrência. Omitir apenas o símbolo inválido no fluxo permissivo. Em modo estrito falhar antes da primeira página, inclusive com erro tardio. No Canvas validar antes de desenhar. |

**Exemplo de conferência geométrica.** No PDF417 completo, a largura antes das margens é 17 × colunas + 69 módulos. Com quatro colunas, doze linhas, altura 3 X e margens de 2 X, a caixa mede 141 X por 40 X. A 300 DPI com quatro pontos por X, são 564 × 160 pontos, aproximadamente 47,75 × 13,55 mm. A grade possui 48 posições. No nível 2, oito são reservadas à correção e uma ao descritor, restando até 39 palavras de conteúdo antes do preenchimento. O teste deve distinguir essas palavras de caracteres.

## Sequência de implementação

### F.1 · Contrato e prova de viabilidade

1. Fixar referências, licenças, política de Auto e vetores de entrada e saída.
2. Definir opções, modos, validação, diagnósticos e metadados de capacidade.
3. Provar a seleção automática e fixa de grade com a mesma área útil nos três caminhos.
4. Provar um símbolo completo com leitura independente antes de expandir a API pública.
5. Confirmar o grafo de dependências do Canvas mínimo e a ausência de regressões em QR, ECC200 e GS1.

### F.2 · Codificador vetorial completo

1. Implementar Text, Numeric, Byte e Auto, com transições e limites, incluindo sequências de seis bytes e blocos numéricos de 44 dígitos.
2. Validar texto, ECI, Base64 e bytes, preservando caracteres de controle permitidos.
3. Emitir descritor, preenchimento e correção nos nove níveis.
4. Emitir início, indicadores das linhas, padrões de barras e parada. Construir retângulos contínuos sem bitmap intermediário.
5. Registrar o encoder e conferir vetores positivos, limites e rejeição de excesso sem truncamento. Comparar com implementação de origem distinta quando possível.

### F.3 · Autoria, paginação e persistência · Implementada

1. Adicionar `BarcodeSymbology.Pdf417` no modelo de relatório e autoria fluente `.Pdf417("Fields.Reference", ...)`. Manter o enum de simbologias lineares do codificador separado.
2. Implementar `Pdf417Encoder.Encode`, `EncodeBytes` e o atalho de Canvas. Provar equivalência das barras em uma mesma caixa e orientação.
3. Integrar expressões de conteúdo e opções, altura, dimensões, legenda, análise e modo estrito. Validar registros distintos na mesma banda.
4. Atualizar esquema, pacote nativo, JSON, REPX e REPJSON. Para RDL, usar extensão Omni com aviso explícito de perda em leitores externos e recusa no modo estrito.
5. Conferir REPDOC v4 após reabertura sem recodificar, mantendo o desenho vetorial e a independência da fonte original.

### F.4 · Designer e experiência de uso · Implementada

1. Oferecer PDF417 na simbologia do controle existente, sem duplicar a ferramenta.
2. Exibir conteúdo, compactação e correção com padrões automáticos. Agrupar linhas, colunas, altura, margem e codificação nas opções avançadas.
3. Disponibilizar `fx` em cada propriedade aplicável no PropertyGrid e no editor, com desfazer e refazer, teclado e localização en/pt-BR.
4. Mostrar a grade efetiva e os pontos por módulo para 203, 300 e 600 DPI. Testar por registro, distinguindo falha de capacidade de alerta de resolução.
5. Validar no navegador com painéis de 180, 240 e 320 px, tela de 393 × 852 px, temas claro e escuro, troca de simbologia e reabertura do relatório.

### F.5 · Aceite integrado e exemplo 40 · Implementada

1. Criar o exemplo 40 de expedição com dados fictícios, um volume por registro, disponível na galeria, no Designer e no Canvas.
2. Comparar leitura independente nas quatro orientações e em 203, 300 e 600 DPI, incluindo Viewer, SVG, PDF, Skia, GDI, REPDOC e impressão virtual. Validar escala e bytes, sem exigir barras idênticas entre encoders que usem compactações válidas distintas.
3. Cobrir falhas tardias, excesso de capacidade, limites de grade, margem, Unicode e binário. Rodar regressão das demais simbologias e consumidores independentes.
4. Medir 10 mil e 100 mil registros distintos, primeira página, tempo total, memória, alocações, retângulos e diagnósticos. Comparar os custos da grade automática e fixa.
5. Documentar exemplos, limitações e procedimento de homologação física. A leitura em software não certifica mídia, impressora ou aplicação regulada.

## Resultado de F.1 e F.2

O codificador completo está disponível em Reporting.Barcode, inclusive no registro padrão. O Canvas mínimo utiliza a geometria diretamente. A conferência local comparou os 2.787 padrões com pdf417gen 0.8.1 e validou o desenho dos nove níveis por vetores fixos. O leitor ZXing-C++ recuperou as 32 entradas nas quatro orientações. Em um consumidor externo, a projeção das barras do registro e a chamada a CanvasPage.MatrixCode produziram os mesmos retângulos nos quatro ângulos, com somente Barcode, Canvas e Drawing.

## Resultado da F.3

O controle de barras oferece PDF417, opções vinculáveis por registro, legenda e transporte Base64. O Canvas e a paginação usam o mesmo cálculo de área disponível. Os formatos nativos, REPX, REPJSON e a extensão RDL preservam a autoria. O REPDOC v4 guarda a saída pronta. O Designer incorpora a seleção de simbologia e as propriedades básicas.

## Resultado da F.4

O editor e o painel de propriedades compartilham os controles de PDF417 e o vínculo por expressão. A prévia usa o codificador e o cálculo de impressão comuns ao Code First e ao Canvas. O [guia do Designer](pdf417.md) detalha a configuração.

No Edge, o exemplo 27 convertido para PDF417 permitiu alternar registros e ler as 12 etiquetas na prévia com ZXing-C++. Para `ST-1001`, a grade automática de 2 × 7 resultou em 4,03, 5,96 e 11,92 pontos por módulo a 203, 300 e 600 DPI, respectivamente. A grade 1 × 3 acusou BAR003. A grade 30 × 20 a 203 DPI gerou um aviso de resolução com 0,74 ponto por módulo e manteve a imagem.

Foram verificados painéis de 180, 240 e 320 px, janela de 393 × 852 px, temas claro e escuro, teclado, abertura do editor de expressões, troca de simbologia, desfazer e refazer. A reabertura do pacote preservou a seleção de três colunas. Em um segundo relatório com conteúdo literal, a prévia do editor após a reabertura foi decodificada como `ST-1001`. O arquivo guarda o vínculo com a fonte em memória. O host precisa fornecer novamente os registros ao abrir outro documento.

## Resultado da F.5

O [exemplo 40 e as medições](pdf417.md#exemplo-40--etiqueta-de-expedição) cobrem a galeria, o Designer, Code First, Canvas, REPDOC e 240 leituras independentes. A paginação de até 100 mil volumes terminou sem diagnósticos nas duas grades. A regressão inclui falhas tardias de conteúdo e capacidade, Unicode, binário e consumidores externos dos pacotes Barcode e Layout. A homologação física permanece pendente.

Compact, MicroPDF417, Macro PDF417, GS1 composto e perfis setoriais estão fora desta entrega. A publicação de pacotes permanece separada.
