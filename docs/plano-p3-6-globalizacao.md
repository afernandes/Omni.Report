# P3.6 · Globalização do conteúdo dos relatórios

Etapas A, B, C, D.1, D.2, D.3, D.4 e D.5 implementadas. Consulte o [guia de globalização](globalizacao.md). E.1 a E.4 implementadas. Resta a etapa F. A globalização ocupa a P3.6. O construtor visual de consultas passou para a P3.8, mantendo a P3.7 para depuração Lua.

## Decisões

Um único modelo deve permitir emitir uma fatura em inglês com a interface em português e a operação em reais. Idioma dos textos, cultura de formatação, moeda da operação e [idioma da interface](localizacao.md) são independentes. Não alterar filtros, chaves dos dados, saldos ou a moeda ao traduzir. Preservar a semântica atual de Language no RDL e explicitar a escolha de cultura por execução, inclusive sem navegador.

| Etapa | Escopo aprovado |
|---|---|
| A · Fundação | Contratos leves, catálogo imutável, metadados de propriedades traduzíveis, persistência no .omnireport, fallback e isolamento por execução. |
| B · Motor | Resolver o catálogo antes dos parâmetros, da medição e da paginação. Paridade entre Code First, Canvas Low Level e Designer. Adaptador opcional para Omni Localization. |
| C · Designer | Editor central em Relatório, edição no PropertyGrid, filtros, cobertura, prévia, validação, histórico e componentes externos. |
| D.1 · Mensagens | Tr(), argumentos numerados, validação, editor, catálogo e persistência nativa. |
| D.2 · Integração | Lua isolado, funções C# registradas, acesso ao idioma e à cultura e exemplo 41. |
| D.3 · Componentes | Textos de Rich Text, Tablix, gráficos, medidores, indicadores, parâmetros, marcas-d’água e mapa do documento. Exemplo 42. |
| D.4 · Intercâmbio JSON | Contrato v1, exportação por idioma ou completa, validação, revisão seletiva e aplicação em uma ação do histórico. |
| D.5 · Intercâmbio Excel | Planilha XLSX v1 opcional com filtros, validação de texto e revisão compartilhada com JSON. O exemplo 42 gera as planilhas e aplica as traduções no Code First e no Canvas. |
| E.1 · Viewer | Seleção por fonte, regeneração com parâmetros e desenho Canvas. |
| E.2 · Saídas | PDF, Word, Excel em layout, SVG, HTML e impressão do documento ativo. |
| E.3.1 e E.3.2 · RDL | [Extensão opcional](rdl-import.md), cultura, catálogo, IDs persistentes e diagnósticos de interoperabilidade. |
| E.3.3 a E.3.5 · REPDOC | Idioma e cultura no manifesto, consulta nos visualizadores e reabertura sob outra cultura com exportação e impressão. |
| E.4 · Desempenho | [Medições com 10 mil, 100 mil e 1 milhão de registros](desempenho-globalizacao.md), paginação incremental e isolamento entre empresas. |
| F · Evolução | Pluralização, pseudolocalização, layout regional, comparação visual, XLIFF, escrita bidirecional e tradução assistida opcional. |

## Critérios de aceite

- Para cada mensagem consultar host e catálogo local na cultura específica, depois nas culturas-pai, por fim o original. Distinguir ausência, vazio intencional, tradução inválida e original alterado.
- Usar ID persistente e caminho de propriedade ou chave semântica estável. Preservar traduções ao renomear, mover, desfazer e reorganizar matrizes. Tratar duplicação explicitamente.
- Permitir reordenar marcadores tipados, sem introduzir scripts, expressões, URLs ou alterações de dados pelos arquivos importados. Não executar fórmulas da planilha.
- Resolver uma vez por execução, incluindo idioma, cultura, versão do catálogo e escopo do cliente na chave de cache. Conferir execuções concorrentes e quebras com textos extensos.
- O .repdoc mantém a via paginada original. Trocar o idioma da interface nunca modifica uma via preparada. O Canvas deve continuar utilizável sem Core e Blazor.

## Referências

[Editor Stimulsoft](https://www.stimulsoft.com/en/documentation/online/user-manual/reports_designer_template_globalization_editor.htm), [metadados DevExpress](https://docs.devexpress.com/XtraReports/401573/feature-guide-to-devexpress-reports/globalize-and-localize-reports/localize-reports), [culturas Telerik](https://www.telerik.com/products/reporting/documentation/globalization/localization), [integração FastReport](https://www.fast-report.com/blogs/localize-report-fastreport-net) e [formatação SSRS](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/set-the-locale-for-a-report-or-text-box-reporting-services).
