# R0 · Auditoria arquitetural e plano de refatoração

> Consulte o [encerramento da R9](inventario-arquitetural-r9.md) e as [verificações da R8](refatoracao-r8.md) para os resultados finais.

> A R0 registra o diagnóstico original. Consulte o [inventário da R4K](inventario-arquitetural-r4k.md) e a [revisão final do Designer](refatoracao-r4k.md) para o estado após a reorganização. A [R5A](refatoracao-r5a.md) registra a revisão dos formatos e a primeira extração por família. Consulte o [contrato nativo](refatoracao-r5b.md) e a [implementação da R5C à R5G](refatoracao-r5c-r5g.md) para os resultados posteriores. A [R6](refatoracao-r6b-r6d.md) documenta a extração da sessão e da emissão de bandas após a aprovação específica.

[Roadmap](../ROADMAP.md) · [Inventário de todos os projetos e métodos prioritários](inventario-arquitetural-r0.md) · [Código examinado](https://github.com/afernandes/Omni.Report/tree/222828320b2fd91a8fd79db42c539cddc84f9abf)

**Estado da auditoria** — concluída para a revisão `2228283`. **Atualização posterior** — [C1, C2 e R1 implementados](refatoracao-r1.md). As medições, reproduções e propostas abaixo registram o estado anterior ao lote. Os caminhos e linhas abaixo referem-se a essa revisão. Nenhuma correção descrita aqui foi aplicada durante a R0.

## Decisão recomendada

Preservar a divisão atual em bibliotecas, o modelo declarativo e os contratos de extensão que funcionam. Começar corrigindo duas perdas de contrato reproduzidas, proteger os fluxos com testes e separar os pontos que mudam por motivos distintos. Não há ciclo declarado entre os projetos que justifique redistribuir toda a solução. O ganho mais imediato está no Designer, onde a duplicação de estado já produz um resultado incorreto.

**Primeiro lote proposto** — correções C1 e C2 em mudanças independentes, proteção de regressão e R1. A conclusão de R1 permite decidir se a evolução de bordas pode voltar à fila antes de terminar R5–R9. O paginador exige uma aprovação de risco separada baseada nas comparações previstas em R6.

## Abrangência e método

| Medida | Resultado |
|---|---:|
| Projetos de produção, testes, exemplos, benchmark e templates | 44 + 26 + 10 + 1 + 1 = 82 |
| Referências diretas únicas de projeto, incluindo os consumidores | 289 |
| Referências diretas entre projetos de produção | 138 |
| Ciclos declarados / dependências de produção em exemplos ou testes | 0 / 0 |
| Arquivos de produção mantidos no repositório no recorte de código | 874, com 77.995 linhas físicas |
| Composição desse recorte | 733 C#, 86 Razor, 47 CSS e 8 JS |
| Arquivos de produção acima de 500 / a partir de 1.000 linhas | 30 / 8 |
| Métodos e construtores C# com corpo examinados em produção | 2.867 |
| Acima de 80 linhas / com 20 ou mais decisões / união | 52 / 36 / 59 |
| Projetos de produção referenciados diretamente / alcançáveis por projetos de testes | 38 / 43 de 44 |

### Como reproduzir e interpretar as medições

1. Usar o commit acima, `git ls-files` e os caminhos `Project/@Path` de [OmniReport.slnx](../OmniReport.slnx). São 84 arquivos de projeto versionados. O projeto de medições em `tools/diagnostics` e o molde `templates/component-library/ReportComponentLibrary.csproj` não fazem parte dos 82. O conteúdo do molde está contabilizado na pasta do projeto de templates.
2. Para cada projeto, normalizar os caminhos relativos de `ProjectReference/@Include`, deduplicar por origem e destino e ordenar topologicamente. Verificar também a transitividade por origem. O grafo agrega referências condicionais, inclusive os dois drivers da amostra MAUI. Ele não representa uma avaliação MSBuild por TFM, dependências dinâmicas, arquivos ligados por `Compile` ou a árvore de pacotes NuGet. O inventário registra separadamente os pacotes explícitos.
3. Contar linhas físicas, inclusive comentários e linhas vazias, sem inventar uma linha após a última quebra. Excluir `wwwroot/lib` (oito arquivos Monaco), artefatos de build e formatos fora do recorte. Cada arquivo entra uma vez. Os três fontes em `tests/Shared` foram lidos, mas não atribuídos a uma pasta de projeto. A contagem não é uma medida de esforço.
4. Analisar a sintaxe de 1.163 arquivos C# versionados em `src`, `tests`, `samples`, `benchmarks`, `templates` e `tools` com Roslyn do SDK 10.0.405, linguagem Preview e símbolos `RELEASE`, `NET10_0` e `NET10_0_OR_GREATER`. Sem diagnóstico sintático de erro nesse recorte. Diretivas específicas de plataforma podem selecionar outros corpos. Somente `src` alimenta as métricas de produção.
5. Medir `BaseMethodDeclarationSyntax` com corpo ou expressão, do início da declaração ao fim, incluindo atributos. Contar descendentes `if`, braços de expressão switch, cases simples e de padrão, ternários, `foreach`, `for`, `while` e `catch`. Inclui funções locais dentro do membro, sem contá-las como métodos independentes. Não inclui operadores booleanos nem acessores. Trata-se de triagem sintática, sem equivalência com complexidade ciclomática. Catálogos como `IconCatalog.GetPath` (97 decisões) não devem virar dezenas de classes só para reduzir o indicador.
6. Inspecionar manualmente os fluxos prioritários, comparar implementação e contratos, procurar blocos iguais e reproduzir hipóteses isoláveis. Para duplicação, comparar janelas de 12 linhas C# não vazias com mais de 235 caracteres, removendo espaços externos e linhas iniciadas por `//`, `using ` e `#`. Revisar correspondências manualmente. Janelas sobrepostas não são defeitos separados.

**Limites.** O inventário abrange todos os projetos. A revisão comportamental é dirigida por risco. Não houve leitura semântica de cada linha, execução integral da solução, execução do CI, teste em navegador, dispositivo ou impressora, medição de desempenho, avaliação de vulnerabilidades nem comparação visual de saídas nesta etapa. A ausência de referência direta de teste não comprova falta de cobertura. A ausência de ciclo entre projetos nada afirma sobre ciclos de objetos, eventos e serviços.

## Defeitos reproduzidos

Um programa temporário .NET 10 referenciou os projetos do Designer e do Code First. Uma DLL pré-existente indicava uma revisão anterior e foi descartada como evidência. Recompilação em Release com as dependências de projeto, zero avisos e zero erros. A versão informativa de `ElementViewModel` terminou em `+222828320b2fd91a8fd79db42c539cddc84f9abf`. O programa executou as operações abaixo fora da árvore do repositório.

### C1 · A cópia perde o gradiente da regra condicional

**Confirmado no modelo de edição.** Em [ElementViewModel.cs:1048–1058](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs#L1048), `Clone()` recria a regra copiando somente `Condition`, `ForeColor`, `BackgroundColor`, `Bold` e `Italic`. A [regra](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ConditionalFormatRule.cs#L28) também tem três propriedades de gradiente. O estilo direto do elemento é copiado nas linhas 1016–1018. O defeito é específico do caminho da regra. [SelectionCommands.cs:56 e 80](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/SelectionCommands.cs#L56) chama `Clone()` ao copiar e colar. O efeito no navegador é inferido desse caminho.

```csharp
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Styling;

var item = new ElementViewModel(DesignerElementKind.Label, "a");
item.ConditionalFormats.Add(new ConditionalFormatRule
{
    BackgroundColor = Color.Red,
    BackgroundGradientEndColor = Color.Blue,
    BackgroundGradient = BackgroundGradientType.Reflected,
    BackgroundGradientAngle = 37
});
var copy = item.Clone();
foreach (var element in new[] { item, copy })
{
    var rule = element.ConditionalFormats.Single();
    Console.WriteLine($"{rule.BackgroundGradient} / {rule.BackgroundGradientAngle} / {rule.BackgroundGradientEndColor?.ToHex() ?? "null"}");
}
```

| Original | Cópia observada | Esperado |
|---|---|---|
| `Reflected / 37 / #0000FF` | `None / 0 / null` | Mesmos três valores e instâncias mutáveis independentes |

**Correção proposta.** Concentrar a cópia na regra, incluindo todas as propriedades editáveis. Verificar independência após editar o clone, filhos, expressões, cores semânticas, desfazer/refazer e reabertura REPX/REPJSON. Testes iniciais `Clone_ConditionalGradient_PreservesIndependentRule` e `Paste_ConditionalGradient_RoundTripsBothFormats`. Não transportar assinaturas de eventos nem reutilizar a instância mutável da regra.

### C2 · A cultura invariável não atravessa o Code First

**Confirmado.** [ReportBuilderRoot.cs:150–161](../src/Reporting.CodeFirst/ReportBuilderRoot.cs#L150) faz `return Language(culture.Name);` e o destino chama `ArgumentException.ThrowIfNullOrWhiteSpace(cultureName);`. A cultura invariável tem nome vazio.

```csharp
using Reporting.CodeFirst;
using System.Globalization;

ReportBuilder.Create("R0").Culture(CultureInfo.InvariantCulture);
```

Resultado observado: `ArgumentException`, parâmetro `cultureName`. O problema é anterior à paginação. **Decisão proposta para aprovação:** representar explicitamente a cultura invariável, separando-a de cultura ausente, que mantém o padrão do contexto do motor. Manter a rejeição de `Language("")` e não substituir por `en-US`. Revisar leitura em [ReportPaginator.cs:357](../src/Reporting.Layout/ReportPaginator.cs#L357), serialização e autoria antes de escolher a codificação. Testar `Culture_InvariantCulture_PreservesFormattingAcrossHosts` com hosts pt-BR e en-US, números, datas, REPX e REPJSON. Não tratar a simples remoção da exceção como aceite.

## Concentração de responsabilidades

| Unidade | Arquivo principal | Total de C# associado | Ponto de atenção |
|---|---:|---:|---|
| ReportDesigner | 1.020 | 3.369 em 19 arquivos | 285 declarações de membros, comandos, abas, cancelamento, prévia e saída |
| ReportPaginator | 1.492 | 2.425 em 13 | 96 membros, estado de execução e quebras |
| RdlImporter | 1.417 | 2.067 em 4 | 88 membros, interpretação do formato e regras de elementos |
| RdlWriter | 1.203 | 1.774 em 4 | 65 membros, conversões e diagnósticos de perda |
| ElementViewModel | 1.227 | 1.360 em 3 | 226 membros, edição, clonagem e mapeamento |
| BandRenderer | 1.023 | 1.023 em 1 | Medição, projeção de componentes, fundo, conteúdo e ações |
| ExpressionEvaluator | 847 | 918 em 2 | Vocabulário de funções e regras de execução |

Totais por arquivos C# que declaram a classe, sem markup Razor. Membros incluem campos, métodos, propriedades e tipos aninhados. Dividir um arquivo parcial sem mover a autoridade sobre o estado não encerra a refatoração. A lista completa de 59 candidatos inclui também os métodos fora dos oito maiores arquivos.

## Avaliação OOP, SOLID e polimorfismo

| Princípio | Evidência e diagnóstico | Direção |
|---|---|---|
| Encapsulamento e coesão | [ReportDefinition.cs:17](../src/Reporting.Core/ReportDefinition.cs#L17) representa uma definição declarativa. [Unit.cs:14–32](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Reporting.Core/Geometry/Unit.cs#L14) concentra conversões. [ReportPalette.cs:11–32](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Reporting.Core/Styling/ReportPalette.cs#L11) valida chaves e copia cores. A perda C1 mostra que parte das invariantes de edição está fora de quem define a regra. | Manter dados declarativos fáceis de serializar. Aproximar validação, cópia, composição e valores padrão do tipo que conhece a regra. Não levar paginação ou UI ao Core. |
| SRP · responsabilidade única | O método [ExecutePassAsync:631](../src/Reporting.Layout/ReportPaginator.cs#L631) ocupa 346 linhas. [RenderElement:327](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs#L327) ocupa 290. A prévia inicia trabalho assíncrono e administra cancelamento em [ReportDesigner.Preview.cs:167](../src/Blazor/Reporting.Designer.Blazor/Features/Preview/ReportDesigner.Preview.cs#L167). | Separar sessão de execução, decisão de quebra, emissão de primitivas e ciclo de vida da prévia. Um proprietário por recurso descartável. |
| OCP · extensão | O catálogo imutável [ReportComponentCatalog.With:18](../src/Reporting.Core/Components/ReportComponentCatalog.cs#L18) e [PropertyGrid.razor:168](../src/Blazor/Reporting.Designer.Blazor/Features/PropertyEditing/Grid/PropertyGrid.razor#L168), com `_registry.SectionsFor(model.GetType())`, já aceitam extensão. Em contraste, [RepJsonWriter.cs:420 e 759](../src/Reporting.Serialization/Internal/RepJsonWriter.cs#L420) separa configuração e identificação por tipo. | Manter a extensão externa. Migrar regras especiais em famílias verticais, com paridade entre identificador, leitura e escrita. Conservar o caminho genérico de elementos escalares. |
| LSP · substituição | [ReportComponentElement.cs:12](../src/Reporting.Core/Components/ReportComponentElement.cs#L12) define `CreateVisual`. [BandRenderer.cs:306–310](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs#L306) rejeita projeção nula ou novamente customizada. [RenderedReportPlayer.cs:168](../src/Reporting.Document/Playback/RenderedReportPlayer.cs#L168) rejeita primitivas sem suporte. A presença dessas guardas não comprova violação de LSP. | Formalizar pré e pós-condições e executar a mesma suíte contra implementações internas e externas. Testar falha explícita, preservação de ID, geometria, ações, cancelamento e descarte. |
| ISP · segregação | [IReportDataSource.cs:5](../src/DataSources/Reporting.DataSources/IReportDataSource.cs#L5) expõe nome, esquema e leitura. [IPageReportExporter.cs:7](../src/Output/Reporting.Output/IPageReportExporter.cs#L7) trata saída incremental como capacidade adicional. [IReportPrinter.cs:10](../src/Printing/Reporting.Printing/IReportPrinter.cs#L10) agrega descoberta, capacidades e impressão. | Manter contratos pequenos. Avaliar divisão de descoberta apenas se um driver real não conseguir cumprir o contrato. Não criar uma interface por propriedade ou uma hierarquia por mecanismo gráfico. |
| DIP · direção das dependências | Core não referencia outros projetos. Layout depende de contratos e também de Barcode e Expressions. O host registra implementações em [ReportingBuilder.cs:24–33 e 66–69](../src/Hosting/Reporting.Hosting.AspNetCore/ReportingBuilder.cs#L24). O Viewer cria PDF diretamente em [ReportViewer.razor.cs:360 e 429](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs#L360). | Manter implementações na composição do host. Extrair a política de escolha da saída quando o consumidor precisar substituí-la. Preservar o padrão funcional sem configuração adicional. |

**Geometria e propriedades globais.** [ReportElement.cs:17–38](../src/Reporting.Core/Elements/ReportElement.cs#L17) já fornece `Bounds`, `Visible`, `Style`, regras e expressões. [ShapeElements.cs:10–23](../src/Reporting.Core/Elements/Shapes/LineElement.cs#L10) descreve a linha com os mesmos limites, direção e traço. Preservar uma fonte de verdade para geometria e visibilidade. Se forem oferecidos pontos inicial e final, definir conversão reversível e tratamento de largura ou altura zero antes de persistir novos dados. Uma capacidade deve representar comportamento coeso, por exemplo edição de texto ou de traço. A existência de `Style` na base não obriga todos os elementos a renderizar todos os seus membros.

## Riscos por fluxo e fronteira

As referências abaixo são observações de código. Os efeitos de manutenção e operação são riscos a validar, salvo os dois casos reproduzidos. A ordem considera alcance, frequência de mudança e possibilidade de perda silenciosa.

### A1 · Designer, ciclo de vida e edição — alta

- [designer.js:260](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer.js#L260) controla redimensionamento, [678](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer.js#L678) inicia o arraste de controles, [923](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer.js#L923) trata campos, [1539](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer.js#L1539) persiste divisores e [1716](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer.js#L1716) trata réguas. Já existem `AbortController` e descarte por raiz nas linhas 2137 e 2464. A auditoria não constatou vazamento. O risco é perder a simetria entre instalação e descarte ao alterar um gesto. Extrair por interação mantendo a entrada pública JS.
- [DesignerCommandService.cs:85](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/DesignerCommandService.cs#L85) delega comandos internos a `_run(id)`. [RunCommandAsync:29](../src/Blazor/Reporting.Designer.Blazor/Features/Commands/ReportDesigner.Commands.cs#L29) contém 73 decisões. [Align:713](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.cs#L713) ocupa 164 linhas. Mover primeiro os grupos que concentram execução e regras, mantendo um catálogo de disponibilidade para menu, teclado e paleta.
- [ElementViewModel.cs:876–899](../src/Blazor/Reporting.Designer.Blazor/ViewModels/ElementViewModel.cs#L876) faz leitura via `descriptor.Get(ToElement())` e escrita via reconstrução e `LoadFrom`. Medir custo de abrir a grade e editar uma seleção grande antes de adicionar cache. A cópia manual C1 justifica a extração independentemente de desempenho.
- [ReportDesigner.razor.cs:978–1005](../src/Blazor/Reporting.Designer.Blazor/ReportDesigner.razor.cs#L978) compara a aba e a definição e cancela a operação. O serviço proposto em R2 deve distinguir instância, aba e geração. Um singleton ou um serviço compartilhado por circuito pode misturar dois Designers do mesmo usuário.
- O Designer tem 125 arquivos diretamente em `Components/`, 48 na árvore `Features/` e 10 em `ViewModels/Facets/`. O arquivo [components.css](../src/Blazor/Reporting.Designer.Blazor/wwwroot/css/components.css) tem 1.340 linhas. Separar estilos privativos sem quebrar seletores dos popups montados por JS fora do escopo CSS isolado. Manter buscas e campos com os mesmos tokens da caixa de ferramentas e marcadores retos.

### A2 · Serialização e evolução de componentes — alta

- O maior membro medido é [RepJsonWriter.WriteElement:377](../src/Reporting.Serialization/Internal/RepJsonWriter.cs#L377), com 362 linhas e 76 decisões. [RepxWriter.cs:390](../src/Reporting.Serialization/Internal/RepxWriter.cs#L390) também seleciona por tipo. O fallback em [RepJsonWriter.cs:730](../src/Reporting.Serialization/Internal/RepJsonWriter.cs#L730) já usa `ElementSerializationRegistry.WriteJson(element)`. Uma nova propriedade exige conferência do caminho nativo, especial e externo. A análise não demonstrou perda na serialização dessas propriedades.
- [RdlWriter.cs:620–621](../src/Reporting.Serialization/Internal/RdlWriter.cs#L620) despacha Chart e Gauge para métodos do mesmo arquivo. [RdlImporter.Tablix.cs:207](../src/Reporting.Serialization/RdlImporter.Tablix.cs#L207) já separa tabelas. Mover um tipo por vez junto de testes de round-trip e perdas esperadas. O vocabulário RDL tem semântica própria. Não impor ao RDL um serializador genérico de registros internos.
- O [selo externo](../samples/Reporting.Samples.ExpiryBadge/ExpiryBadgeElement.cs#L34) é um teste de contrato útil para extensão. Acrescentar um segundo tipo da biblioteca gerada, sem referências do núcleo à biblioteca, e verificar colisão de ID, tipo ausente e diagnóstico de componente não registrado.

### A3 · Motor, expressões e geração — alta

- [ReportPaginator.Streaming.cs:24–35](../src/Reporting.Layout/ReportPaginator.Streaming.cs#L24) cria canal limitado e paginador por execução. [PreparedReport.cs:51–59](../src/Reporting.Layout/PreparedReport.cs#L51) oferece leitura integral e por páginas. Preservar contrapressão, encerramento antecipado e descarte. O risco é reter páginas ou compartilhar cursores, grupos, funções e sub-relatórios se a extração mudar o tempo de vida.
- [BandRenderer.cs:329–349](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs#L329) aplica expressões antes de verificar visibilidade e projetar componentes. [Linha 399](../src/Reporting.Layout/Internal/Bands/BandRenderer.cs#L399) inicia o despacho por elemento. Separar medição e pintura sem reavaliar funções com efeitos observáveis. [TablixRenderer.cs:249](../src/Reporting.Layout/Internal/Tablix/TablixRenderer.cs#L249) concentra a composição de um bloco de matriz. A grade fixa nas linhas 24, 212 e 417 é uma feature distinta, fora da refatoração.
- [ExpressionEvaluator.cs:440–458](../src/Expressions/Reporting.Expressions/ExpressionEvaluator.cs#L440) interpreta funções escalares com 125 decisões em 243 linhas. Migrar por família mantendo precedência, tipos, cultura, nulos, avaliação condicional e mensagens. Em [LuaReportScriptExecution.cs:13](../src/Expressions/Reporting.Expressions.Lua/LuaReportScriptExecution.cs#L13) há autorização e limite de workers. O processo Lua é uma fronteira operacional que não aparece em `ProjectReference`. Preservar isolamento e a [política do Roslyn](adr/0001-confianca-na-execucao-de-csharp.md). O escopo da R0 não certifica segurança de scripts.
- [ChartRenderer.cs:657](../src/Reporting.Layout/Internal/Charts/ChartRenderer.cs#L657) e [KpiRenderer.cs:491](../src/Reporting.Layout/Internal/Indicators/KpiRenderer.cs#L491) repetem a construção de texto e linhas. Há 16 janelas sobrepostas nessa dupla. Extrair apenas a fábrica de primitivas com estilo explícito. A delegação comum em [RowScopedContext.cs:34](../src/Reporting.Layout/Internal/Expressions/RowScopedContext.cs#L34) e [ValueScopedContext.cs:33](../src/Reporting.Layout/Internal/Expressions/ValueScopedContext.cs#L33) pode ser intencional. Manter a distinção de escopo de campo e valor.

### A4 · Saídas, Viewer, Canvas e impressão — média a alta

- [ReportExporterExtensions.cs:79–88](../src/Output/Reporting.Output/ReportExporterExtensions.cs#L79) usa `IPageReportExporter` quando disponível. O caminho geral constrói `new RenderedReport(report.Name, new(selected))`. [JsonExporter.cs:28](../src/Output/Reporting.Output.Json/JsonExporter.cs#L28) é a implementação incremental identificada. Abrir uma seleção não garante pico de memória limitado para PDF, planilhas e documentos. Medir antes de ampliar o contrato. Testar ordem, seleção esparsa, cancelamento, descarte e saída parcial. Manter a composição deliberada de `Output.All`.
- [ViewerPageCache.cs:88–95](../src/Blazor/Reporting.Viewer.Blazor/ViewerPageCache.cs#L88) cria SVG e Skia. [BrowserPrintService.cs:80](../src/Blazor/Reporting.Designer.Blazor/Features/Output/Printing/BrowserPrintService.cs#L80) e Viewer criam PDF. [WatermarkEditor.razor.cs:32](../src/Blazor/Reporting.Designer.Blazor/Features/PageSetup/WatermarkEditor.razor.cs#L32) consome SVG por dependência transitiva. Tornar o uso explícito ou encapsulá-lo no adaptador comum. Preservar SVG selecionável, raster e impressão padrão. `Hosting.AspNetCore` já dispensa referências diretas a PDF, Excel e DOCX. Não reintroduzi-las.
- [IRenderingContext.cs:48–51](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Rendering/Reporting.Rendering/IRenderingContext.cs#L48) oferece `PushClip` e `PopClip` vazios por padrão. [CanvasPage.cs:97–104](https://github.com/afernandes/Omni.Report/blob/b02403c651288a8f732f653dec006af06fee68fb/src/Rendering/Reporting.Rendering/Fluent/CanvasPage.cs#L97) executa o par e [SkiaCanvasRenderingContext.cs:72](../src/Rendering/Reporting.Rendering.Skia/SkiaCanvasRenderingContext.cs#L72) implementa o recorte. Um contexto externo pode ignorá-lo. Documentar a capacidade e testar recortes aninhados com e sem suporte antes de mudar o contrato público. Preservar o acesso via `page.Context` e a reprodução do documento gravado.
- [PrintPageSelection.cs:7](../src/Printing/Reporting.Printing/PrintPageSelection.cs#L7) é um ponto comum para testes de intervalos. [AndroidPrintFrameworkPrinter.cs:25–30](../src/Printing/Reporting.Printing.Android/AndroidPrintFrameworkPrinter.cs#L25) depende do alvo. O [CI](../.github/workflows/ci.yml#L163) separa compilação com workload. Validar contratos no alvo neutro e acrescentar uma verificação de plataforma para Android e Windows antes de afirmar equivalência física.

### A5 · Estado compartilhado e conectores — média

- [MapShapeRegistry.cs:14–26](../src/Reporting.Core/Maps/MapShapeRegistry.cs#L14) usa `_shapes[name] = geoJson` em dicionário estático. [MapRenderer.cs:65](../src/Reporting.Layout/Internal/Maps/MapRenderer.cs#L65) resolve pelo nome. A substituição é documentada. A coleção concorrente protege a operação, mas dois hosts no mesmo processo podem disputar o mesmo nome. Não houve incidente comprovado. Se mapas privados forem suportados, preferir um catálogo imutável por execução com padrões registrados pelo host. Testar execuções simultâneas com a mesma chave.
- [DesignerDataConnect.cs:251, 420 e 478](../src/Blazor/Reporting.Designer.Blazor.DataConnect/DesignerDataConnect.cs#L478) seleciona provedores concretos em vários pontos. O módulo opcional tem oito dependências diretas e alcança 20 projetos. Concentrar a criação de conexão e a descoberta do esquema por provedor, sem levar drivers ao Designer base. [AdoNetDataSource.cs:90–152](../src/DataSources/Reporting.DataSources.AdoNet/AdoNetDataSource.cs#L90) já combina descarte assíncrono com entrega por registro. Preservar esse comportamento com interrupção antecipada, exceção e cancelamento.

### A6 · Organização, consumidores e testes — média

- Core, Layout, Output, DataSources e Rendering recebem respectivamente 30, 19, 15, 13 e 10 referências de produção. Esse alcance encarece mudanças de contrato. O Viewer tem nove referências diretas e alcança 12 projetos. O Designer tem oito e alcança 14. Dependências de composição têm justificativa diferente das de uma abstração central. Proibir a entrada de UI, drivers e exportadores concretos no Core.
- A solução já está agrupada. A divisão por funcionalidade dentro dos projetos é parcial. Nos 733 arquivos C# de produção não encontrei mais de uma declaração de tipo de nível superior por arquivo no recorte Roslyn. Fora de `src` há 35 arquivos com múltiplas declarações desse tipo, 31 de testes, três de exemplos e um de benchmark. A métrica inclui enumerações e registros, exclui delegados e tipos aninhados. Conferir cada caso antes de movê-lo. Manter uma classe por arquivo e separar markup, C# e CSS nos componentes Blazor. Evitar renomear namespaces públicos por causa de mudanças físicas.
- Nove projetos de teste referenciam exemplos, oito deles o Code First, que por sua vez referencia 21 projetos. Preservar os testes de integração que validam exemplos distribuídos. Extrair dados mínimos para testes unitários que só precisem de um cenário. Validar os dois templates fora da solução ao alterar contratos de extensão. Manter o benchmark como consumidor independente e usar entradas fixas para comparar custo.
- Não há referência direta de projeto de testes a Localization, Maps, Output base, Printing base, Rendering base e Printing.Android. Só o último não é alcançado transitivamente. Por exemplo, [Rendering.Tests](../tests/Rendering/Reporting.Rendering.Tests/Reporting.Rendering.Tests.csproj#L10) passa por Layout e Skia. Conferir testes efetivos e fontes compartilhadas antes de propor projetos adicionais. Priorizar comportamento de fallback de idioma, resolução de mapas, seleção de páginas, recortes, cópias e falhas do driver.
- **Não apagar `out-novos/` em bloco.** Dos 137 arquivos versionados, [o projeto de serialização](../tests/Reporting.Serialization.Tests/Reporting.Serialization.Tests.csproj#L15) inclui `13-tabela-produtos.repx` e `13-tabela-produtos.repjson`. [PaginatedMatrixInteropTests.cs:109–113](../tests/Reporting.Serialization.Tests/PaginatedMatrixInteropTests.cs#L109) abre ambos. Migrar cópias idênticas para fixtures versionadas, verificar hashes, ajustar inclusão e testar em checkout limpo antes de decidir o destino dos outros arquivos e do protótipo HTML. Nenhum artefato foi excluído.

## Verificação executada

Testes filtrados em Release, .NET 10, `dotnet test <projeto> -c Release --no-restore -m:4 --filter "<filtro>"`. Para reproduzir, prefixar cada nome abaixo com `FullyQualifiedName~` e unir com o operador lógico OU do filtro do VSTest.

| Projeto | Classes selecionadas | Aprovados |
|---|---|---:|
| Reporting.Designer.Blazor.Tests | ConditionalFormatGradientTests, SemanticColorTests, PreviewHiDpiTests, PropertyGridDescriptorsTests | 30 |
| Reporting.Serialization.Tests | PaginatedMatrixInteropTests, GradientRoundTripTests | 26 |
| Reporting.Layout.Tests | ReportScriptScopeTests, GradientFillRenderTests | 3 |

**59 aprovados, zero falhas e zero ignorados** nesses filtros. As duas reproduções externas continuam falhando no comportamento esperado. O sucesso dos testes atuais não serve de proteção específica para C1 e C2.

## Plano para aprovação

A R0 termina com esta auditoria e o inventário. C1 e C2 são correções funcionais. R1 a R9 são propostas de evolução. O tamanho é relativo ao número de contratos e fluxos afetados. Cada linha pode exigir vários PRs pequenos. A ordem é de execução sugerida, com dependências explícitas.

| Etapa | Prioridade e porte | Mudança e dependência | Critério de saída |
|---|---|---|---|
| C1 | Imediata · pequeno | Proteger e corrigir a cópia da regra no Designer. Independente de C2. | Teste falha antes e passa depois. Copiar, colar, desfazer e refazer preservam o gradiente sem compartilhar estado. Prévia, PDF e reabertura nos dois formatos conferidos. |
| C2 | Alta · médio | Aprovar semântica de cultura e registrar a decisão antes de tocar na persistência. | Ausente, invariável e explícita distinguíveis em dois hosts, Code First, Designer e documentos reabertos. String vazia inválida. Sem regressão nos relatórios sem cultura. |
| R1 | Alta · médio | Após registrar a referência visual e de interações, extrair de `designer.js` divisores, réguas e guias. Depois zoom, seleção, arraste, toque e teclado. Separar CSS por interação preservando ordem e variáveis. | Entrada JS e recursos da RCL continuam utilizáveis. Instalar e descartar duas instâncias sem efeito cruzado nem eventos duplicados. Matriz de navegador abaixo aprovada. |
| R2 | Alta · grande | Sobre R1, extrair sessão de documento e prévia por instância, execução de comandos, alinhamento e adaptadores de exportação e impressão. Manter o Razor como composição. | Troca de aba, cancelamento e descarte durante prévia não publicam resultado antigo. Menu, teclado e barra seguem a mesma validação e histórico. Viewer continua operando sem configuração adicional. |
| R3 | Alta · grande | Após C1 e identificação das fronteiras de R2, separar estado comum, capacidades e mapeamento por família em `ElementViewModel`. Começar por texto e linha. | Mesma propriedade e expressão no PropertyGrid, Code First, clone, desfazer, serialização e saída. Selo externo e segundo componente dos templates funcionam sem novo desvio no Designer. |
| R4 | Média · médio | Com R2 e R3 estabilizados, reunir arquivos por funcionalidade no Designer. Mover um conjunto por PR, sem mudança de comportamento. | Localização en e pt-BR, recursos estáticos, CSS isolado, atalhos e uso por aplicativos externos preservados. Uma classe por arquivo. |
| R5 | Alta · grande | Após C2 e com cenários de R3 disponíveis, separar leitura e escrita REPX/REPJSON por família. Isolar tradução RDL e diagnósticos. Começar com uma família antes de generalizar. | Arquivos de referência antigos e novos reabrem com equivalência semântica. RDL estrito rejeita perdas previstas e o permissivo as informa. Preservar extensões, Tablix e estilos. |
| R6 | Alta · grande, maior risco | Após referências de R5, construir testes comparativos e **pedir aprovação específica antes da extração**. Separar sessão, quebras e emissão de bandas. Tratar funções de expressão em PR distinto. | Mesmo conteúdo, ordem, totais e geometria por página nos casos abaixo. Sem alteração silenciosa de memória, tempo ou cancelamento. Diferenças exigem explicação e aceite. |
| R7 | [Integrada pelo PR #349](https://github.com/afernandes/Omni.Report/pull/349) · [Decisões](refatoracao-r7.md) | Após estabilizar os contratos correspondentes, organizar Core e Layout por família. Tratar separadamente registro de mapas, conectores, renderização e acoplamento a saídas. | Namespaces e consumo público preservados ou decisão registrada. Verificar isolamento de mapas, descarte de conexões e comportamento de contexto externo. Preservar composição opcional. |
| R8 | Contínua · médio | Desde o primeiro PR adicionar testes de comportamento. Consolidar depois regras do grafo, qualidade incremental do CI, fixtures, exemplos e limpeza revisada. | CI detecta ciclo e dependência indevida de produção em testes. Formatação em arquivos alterados, cobertura medida antes de impor limite, fixtures presentes em checkout limpo. Nenhuma exclusão automática. |
| R9 | Encerramento · pequeno | Após os lotes aprovados, repetir inventário e confrontar evidências. Registrar decisões arquiteturais em `docs/adr` e atualizar o roadmap. | Publicar antes e depois por responsabilidade, testes, desempenho e riscos residuais. Distinguir etapas encerradas, adiadas e dispensadas com justificativa. |

### Como controlar o risco

- **Antes de cada extração**, congelar um cenário representativo, identificar a autoridade sobre o estado e registrar o contrato observável. Não misturar mudança funcional, renomeação pública, mudança de formato e movimentação de arquivos no mesmo PR. Código e testes em inglês, documentação em português e textos da interface em inglês e pt-BR.
- **Designer e Viewer** — comparar temas claro e escuro, painéis de 180, 240 e 320 px e viewport de 393 × 852. Cobrir mouse, teclado e toque, zoom, rolagem, seleção múltipla, arraste de componente e campo, edição direta, foco, desfazer/refazer, troca de aba e descarte. Verificar os fluxos pertinentes a cada alteração. Usar a Caixa de Ferramentas como referência visual.
- **Persistência e motor** — comparar modelos reabertos e páginas preparadas em casos de detalhe sem fonte, mestre, grupos, etiquetas multicoluna, CanGrow/CanShrink, Height por expressão, Tablix alto e largo, marca-d’água, gradiente, recortes e scripts habilitados e desabilitados. Conferir SVG e PDF por texto e coordenadas, XLSX por células e mesclagens e JSON por seleção e ordem. Fixar fonte, cultura, resolução e dados. Não exigir igualdade binária de arquivos com metadados variáveis.
- **Desempenho e reversão** — medir duração, alocações e pico de memória em execuções repetidas com o mesmo ambiente e dados. Definir tolerâncias com base na variação medida antes de R6. Se houver divergência imprevista, interromper a migração da família, manter a implementação anterior e reverter o PR isolado. Para C2, validar a leitura antes de habilitar a escrita de uma nova representação e guardar as entradas originais.
- **Aceite arquitetural** — verificar direção de dependências, possibilidade de testar a regra separadamente e ausência de listas paralelas para a mesma decisão. Um arquivo longo e coeso pode permanecer. Mover código entre parciais sem reduzir acoplamento não basta.

**Decisão tomada** — C1, C2, R1 e R2A a [R2E](refatoracao-r2e.md) aprovados e implementados. A [R3A](refatoracao-r3a.md) separou o estado comum dos elementos. A [R3B](refatoracao-r3b.md) separou conteúdo e tipografia após a correção da cópia de fontes herdadas. A [R3C](refatoracao-r3c.md) separou o estado das linhas e unificou o cálculo dos pontos no Designer e na paginação.

A [R4A](refatoracao-r4a.md) reuniu impressão e exportação no Designer e nos testes. A [R4B](refatoracao-r4b.md) agrupou sessão, navegação e cache da prévia. A [R4C](refatoracao-r4c.md) reuniu catálogo, paleta, itens de menu e atalhos. A [R4D](refatoracao-r4d.md) agrupou a integração de documentos e a barra de abas. A [R4E](refatoracao-r4e.md) reuniu a área de trabalho, a navegação móvel, os painéis e a barra de status. A [R4F](refatoracao-r4f.md) reuniu o desenho de bandas e os gestos do canvas e corrigiu a associação das alças ao trocar de relatório. A [R4G](refatoracao-r4g.md) agrupou o editor de expressões, a guia Código e a integração com o Monaco. A [R4H](refatoracao-r4h.md) reuniu a autoria de fontes de dados, parâmetros e variáveis. A [R4I](refatoracao-r4i.md) agrupou o PropertyGrid, os editores de propriedades e o painel de seleção múltipla. A [R4J](refatoracao-r4j.md) reuniu caixa de ferramentas, estrutura e menus contextuais e centralizou a criação e a inserção de elementos.
