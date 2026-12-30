# P3.6 · Globalização do conteúdo dos relatórios

Plano aprovado, ainda sem implementação. A globalização ocupa a P3.6. O construtor visual de consultas passou para a P3.8, mantendo a P3.7 para depuração Lua.

## Decisões

Um único modelo deve permitir emitir uma fatura em inglês com a interface em português e a operação em reais. Idioma dos textos, cultura de formatação, moeda da operação e [idioma da interface](localizacao.md) são independentes. Não alterar filtros, chaves dos dados, saldos ou a moeda ao traduzir. Preservar a semântica atual de Language no RDL e explicitar a escolha de cultura por execução, inclusive sem navegador.

| Etapa | Escopo aprovado |
|---|---|
| A · Fundação | Contratos leves, catálogo imutável, metadados de propriedades traduzíveis, persistência no .omnireport, fallback e isolamento por execução. |
| B · Motor | Resolver o catálogo antes dos parâmetros, da medição e da paginação. Paridade entre Code First, Canvas Low Level e Designer. Adaptador opcional para Omni Localization. |
| C · Designer | Editor central em Relatório, edição no PropertyGrid, filtros, cobertura, prévia, validação, histórico e componentes externos. |
| D · Recursos | Tr(), Lua, C#, Tablix, Rich Text, parâmetros, gráficos e marcas-d’água. Intercâmbio JSON e Excel com revisão de diferenças. |
| E · Aceite | Regeneração no Viewer quando houver definição e dados, PDF, Word, Excel, SVG, impressão, RDL e REPDOC. Exemplos e medições com 100 mil e 1 milhão de registros. |
| F · Evolução | Pluralização, pseudolocalização, layout regional, comparação visual, XLIFF, escrita bidirecional e tradução assistida opcional. |

## Critérios de aceite

- Para cada mensagem consultar host e catálogo local na cultura específica, depois nas culturas-pai, por fim o original. Distinguir ausência, vazio intencional, tradução inválida e original alterado.
- Usar ID persistente e caminho de propriedade ou chave semântica estável. Preservar traduções ao renomear, mover, desfazer e reorganizar matrizes. Tratar duplicação explicitamente.
- Permitir reordenar marcadores tipados, sem introduzir scripts, expressões, URLs ou alterações de dados pelos arquivos importados. Não executar fórmulas da planilha.
- Resolver uma vez por execução, incluindo idioma, cultura, versão do catálogo e escopo do cliente na chave de cache. Conferir execuções concorrentes e quebras com textos extensos.
- O .repdoc mantém a via paginada original. Trocar o idioma da interface nunca modifica uma via preparada. O Canvas deve continuar utilizável sem Core e Blazor.

## Referências

[Editor Stimulsoft](https://www.stimulsoft.com/en/documentation/online/user-manual/reports_designer_template_globalization_editor.htm), [metadados DevExpress](https://docs.devexpress.com/XtraReports/401573/feature-guide-to-devexpress-reports/globalize-and-localize-reports/localize-reports), [culturas Telerik](https://www.telerik.com/products/reporting/documentation/globalization/localization), [integração FastReport](https://www.fast-report.com/blogs/localize-report-fastreport-net) e [formatação SSRS](https://learn.microsoft.com/en-us/sql/reporting-services/report-design/set-the-locale-for-a-report-or-text-box-reporting-services).
