# Estilos reutilizáveis e formatação condicional

O motor percorre a cadeia de `BasedOn` da base até o estilo mais específico. Sobre essa base aplica os valores locais do elemento, incluindo propriedades avaliadas por expressão. Em seguida aplica as regras verdadeiras na ordem de declaração. Quando duas regras alteram a mesma propriedade, prevalece a última alteração explícita. O atributo que nenhuma camada define usa o padrão do motor.

## Designer

1. Selecione um elemento de texto e escolha o estilo base em **Estilo nomeado**.
2. Edite uma propriedade para definir um valor local. Até esquerda, topo e quebra de linha ativada podem substituir valores herdados.
3. Em **Ajustes locais**, escolha a propriedade. **Herdar** remove o ajuste e volta a acompanhar o estilo base. **Padrão** ignora o valor herdado e restaura o padrão do motor. Em **Cor de fundo**, isso remove também o gradiente. A imagem de fundo tem controle separado.
4. Use Ctrl+Z para desfazer cada operação. Para uma propriedade vinculada a uma expressão, edite ou remova primeiro o vínculo.

O canvas mostra a herança estática. Use a prévia para conferir as condições por registro.

## Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Geometry;
using Reporting.Styling;

var report = ReportBuilder.Create("Amounts")
    .NamedStyle("Number", s => s with
    {
        Font = new Font("Inter", 12, FontStyle.Italic),
        HorizontalAlignment = HorizontalAlignment.Right,
        WordWrap = false,
        Border = Border.Uniform(BorderLineStyle.Solid, 0.2.Mm(), Color.Black)
    })
    .Detail(d => d.Height(10)
        .Text("-42").At(0, 0).Size(50, 8).BasedOn("Number")
        .Border(Border.None, BorderEdges.Top)
        .ConditionalFormat("-42 < 0", new Style(ForeColor: Color.Red))
        .ConditionalFormat("-42 < -10", Style.Default.WithFontStyle(FontStyle.Bold)))
    .Build();
```

O exemplo usa constantes para funcionar sem fonte de dados. Com um detalhe vinculado, use `Fields.Amount` no texto e nas condições. O número permanece à direita, vermelho, em itálico e negrito. Apenas a borda superior desaparece.

| Intenção | Declaração |
|---|---|
| Remover fundo herdado | `.ResetStyle(StyleReset.BackgroundColor)` |
| Voltar a herdar a cor | `.InheritStyle(StyleReset.BackgroundColor)` |
| Ativar a quebra explicitamente | `.WordWrap()` |
| Desativar apenas negrito em uma regra | `Style.Default.WithFontStyle(FontStyle.Bold, false)` |
| Trocar só o tamanho | `.FontSize(14)` |

Para estilos nomeados e regras, use `Style.RestoreDefaults` ou `Style.Inherit` com os mesmos indicadores. Uma fonte completa declara todos os atributos. Use `WithFont` com `FontParts` ou `WithFontStyle` para modificar apenas alguns. `WithBorder` define quais lados substituir. `LocalHorizontalAlignment`, `LocalVerticalAlignment` e `LocalWordWrap` nulos indicam herança.

## Persistência e diagnóstico

Omni JSON, pacote Omni, REPX e REPJSON preservam as declarações parciais. A ausência de alinhamento ou quebra representa herança. `fontParts`, `borderEdges` e `reset` registram as alterações seletivas. O RDL não reproduz toda essa composição. Consulte as [limitações da exportação](#exportar-para-rdl).

O analisador sinaliza referências ausentes com `STYLE001`. Um ciclo como `A → B → A` gera `STYLE002` e impede a paginação. Corrija um dos vínculos `BasedOn`.

## Cobertura da etapa A

- A.1 preserva alinhamento e quebra nas regras de cor.
- A.2 compõe alterações de fonte e borda.
- A.3 diferencia herança, valor explícito e restauração do padrão.
- A.4 centraliza a resolução e diagnostica ciclos.
- A.5 verifica o percurso Code First → Designer → persistência → paginação.

## Editor de regras

No exemplo **01 · Vendas**, selecione o total na banda Detalhe. Em **Propriedades → Formatação condicional → Regras**, clique em **Editar regras**.

1. Adicione uma regra com `Fields.Total > 20` e ative o negrito. Use **fx** para consultar os campos e testar a condição. A condição deve produzir um resultado lógico.
2. Duplique a regra, troque a condição para `Fields.Total > 30`, volte o negrito para **Herdar** e escolha uma cor para o texto. Use as setas para alterar a ordem. A lixeira exclui a regra selecionada.
3. Clique em **Testar**. Selecione o registro com total 35,70. Compare **Antes** e **Depois** e confira as duas regras aplicadas. Com o total 12,50, nenhuma dessas regras se aplica.
4. Marque **Parar se verdadeira** na primeira regra e teste novamente. Para 35,70, a avaliação termina após o negrito. Desative a primeira regra para avaliar apenas a segunda. Uma regra desativada não executa sua expressão.
5. Clique em **Aplicar** para confirmar a lista inteira. Ctrl+Z desfaz a alteração e Ctrl+Y a refaz. **Cancelar** descarta o rascunho.

**Herdar** mantém o valor que chegou à regra. **Desativado** remove um atributo mesmo que uma regra anterior o tenha ativado. Para retirar o preenchimento anterior, escolha **Limpar fundo**. Para mudar apenas um lado da borda, selecione o lado antes de abrir **Estilo da linha**.

A prévia usa as primeiras 100 ocorrências visíveis do elemento e mostra uma amostra tipográfica. Ela usa o contexto de paginação do relatório, incluindo parâmetros e funções do host. Esse limite controla a lista de registros e não limita as linhas que o motor precisa ler para paginar. Após editar, teste novamente. Para células de matriz, escolha a ocorrência por tipo de linha e valor agregado. Confira a paginação na prévia completa.

### Mesmas regras no Code First

```csharp
var report = ReportBuilder.Create("Amounts")
    .Detail(d => d.Height(10)
        .Text("35.70").At(0, 0).Size(50, 8)
        .ConditionalFormat("35.70 > 20", Style.Default.WithFontStyle(FontStyle.Bold),
            stopIfTrue: true)
        .ConditionalFormat("35.70 > 30", new Style(ForeColor: Color.Red),
            enabled: true))
    .Build();
```

Use `Fields.Total` em lugar de `35.70` quando o detalhe estiver vinculado aos dados. `ConditionalFormat` e `CellConditionalFormat` aceitam `enabled` (padrão `true`) e `stopIfTrue` (padrão `false`). A lista mantém a ordem nos quatro formatos nativos. Para testar por código, `ReportPaginator.TestConditionalFormatsAsync` recebe a requisição de paginação, o ID do elemento, a lista candidata e o índice do registro a partir de zero. O resultado contém `BaseStyle`, `EffectiveStyle`, `Records` e os índices `MatchedRules`.

O [gerenciador de estilos](#gerenciador-de-estilos) atua no relatório atual. Os [temas por empresa](#temas-por-empresa) fornecem valores para cada execução.

## Regras em bandas e células

### Relatório zebrado

No exemplo 01, clique com o botão direito na faixa **DT** e abra **Propriedades da banda → Aparência → Editar regras**. Adicione uma regra e abra **Montar comparação**. Selecione `RowNumber() % 2`, o operador `=`, o tipo numérico e o valor `0`. Clique em **Usar comparação**. A expressão resultante pode ser editada diretamente ou pelo botão **fx**.

Escolha uma cor de fundo clara. Em **Testar**, compare o primeiro e o segundo registros. Aplique as regras, confirme as propriedades da banda e abra a prévia. A numeração começa em 1 e a condição colore os registros pares. Para reiniciar por grupo, use `RowNumber('Group') % 2 = 0` em uma banda de detalhe agrupada.

```csharp
var rows = new[] { new { Amount = 15m }, new { Amount = -5m } };
var report = ReportBuilder.Create("Amounts")
    .DataSource("Items", rows)
    .DetailDataSet("Items")
    .Detail(b => b.Height(8)
        .Band.ConditionalFormat("RowNumber() % 2 = 0",
            new Style(BackgroundColor: Color.FromHex("#EAF2FA")))
        .Text("Fields.Amount").Bounds(0, 0, 40, 6).AlignRight()
        .ConditionalFormat("Fields.Amount < 0", new Style(ForeColor: Color.Red)))
    .Build();
```

`Band.ConditionalFormat` define a regra da banda. `ConditionalFormat` depois de `Text` altera apenas o componente. A banda resolve o fundo literal ou a expressão de cor antes das regras. O fundo e a borda acompanham a altura efetivamente ocupada, inclusive quando o texto cresce. Um componente com fundo opaco pode cobrir a cor da banda. Cabeçalhos e rodapés têm regras próprias. Para destacar a tipografia, edite as regras dos componentes de texto.

### Comparação e expressão livre

O editor gera uma condição com um dos operadores `=`, `<>`, `>`, `>=`, `<` ou `<=`. Escolha número, texto ou lógico. O botão **Usar comparação** substitui a condição da regra selecionada. Para combinar condições, edite a expressão gerada. Uma regra desativada não participa da avaliação.

### Testar um valor da matriz

No exemplo 20, abra a edição da matriz com dois cliques e selecione a medida **Units**. Em **Propriedades → Formatação condicional**, crie uma regra `Value > 0` com negrito e outra `Fields.Value >= 9` com itálico. Teste os valores 7, 9 e 10. A primeira regra afeta os três valores e a segunda afeta o subtotal 9 e o total 10.

Na tabela simples, as condições usam o registro da linha. Na matriz, `Value` e `Fields.Value` representam o resultado agregado da medida naquela interseção, inclusive nos subtotais e totais. Uma medida de contagem usa a contagem. O alias não cria uma coluna no conjunto de dados. Fora da medida, `Fields.Value` exige um campo real.

```csharp
var sales = new[]
{
    new { Store = "A", Month = "Jan", Units = 7 },
    new { Store = "A", Month = "Feb", Units = 2 },
    new { Store = "B", Month = "Jan", Units = 1 }
};
var matrix = ReportBuilder.Create("Sales")
    .DataSource("Sales", sales)
    .Detail(b => b.Height(20).Tablix(t => t
        .RowGroup("Fields.Store").ColumnGroup("Fields.Month")
        .RowSubtotals().ColumnSubtotals()
        .Measure("Units", "Fields.Units", conditionalFormats:
        [
            new ConditionalFormat("Value > 0", Style.Default.WithFontStyle(FontStyle.Bold)),
            new ConditionalFormat("Fields.Value >= 9", Style.Default.WithFontStyle(FontStyle.Italic))
        ])).Bounds(0, 0, 150, 20))
    .Build();
```

### Qual regra definiu a aparência?

Os botões abaixo de **Antes** e **Depois** apontam para a última regra aplicada por atributo. Clique em um deles para ir à regra. Se duas regras mudam a cor, a segunda vence. Se a primeira também definiu negrito, ela continua responsável pelo negrito. A opção **Parar se verdadeira** interrompe a avaliação das próximas regras naquela ocorrência.

No Code First, `ExpressionTestResult.WinningRules` mapeia caminhos como `ForeColor`, `Font.Bold` e `Border.Top` para índices a partir de zero. O Designer exibe a numeração a partir de um. Esse diagnóstico acompanha o teste e não é gravado em cada célula do documento final.

## Gerenciador de estilos

Abra **Relatório → Gerenciar estilos…** ou use o atalho em **Propriedades → Estilo nomeado**. As alterações ficam em um rascunho até **Aplicar**. **Cancelar** descarta a sessão inteira. Depois de aplicar, **Ctrl+Z** desfaz o conjunto e **Ctrl+Y** o refaz.

### Criar e reutilizar

1. No exemplo 01, selecione o campo de total e abra o gerenciador. **Da seleção** copia a aparência efetiva do componente ao abrir o diálogo, sem vincular o novo estilo à base original. **Novo estilo** começa sem valores locais.
2. Crie `Amount`, ajuste o formato para `N2` e confira a amostra de texto, cores e bordas. O formato numérico deve ser conferido na prévia do relatório com dados.
3. Crie `Highlight` com **Novo estilo** e escolha `Amount` em **Estilo base**. Ative o negrito. **Herança** distingue valores locais e herdados por propriedade. **Herdar** remove a alteração local daquele atributo. **Restaurar padrões** permite ignorar a base nesse atributo.
4. Aplique e escolha `Highlight` em **Estilo base** do componente. Se houver valores locais, eles têm precedência. A criação de um estilo por si só não muda o vínculo da seleção.
5. Reabra o gerenciador e busque `amount`. **Referências** lista estilos derivados, componentes e regras. **Localizar** seleciona o componente. Para uma célula, seleciona o Tablix que a contém. **Aplicar e localizar** confirma o rascunho antes de selecionar.

**Duplicar** copia a declaração, incluindo sua base. Para acompanhar futuras alterações do original, use um novo estilo que o tenha como base. **Renomear** redireciona os vínculos declarados e mantém as cadeias indiretas. A busca de referências considera os vínculos `BasedOn` declarativos. Nomes calculados em expressões ou montados em scripts exigem revisão manual.

Ao excluir, escolha **Preservar aparência** para gravar os valores efetivos nos vínculos diretos ou **Substituir por** para apontá-los para outro estilo. A segunda opção mantém alterações locais e pode mudar o resultado. O próprio estilo e seus descendentes ficam fora da lista de substitutos para evitar ciclos.

### Code First

```csharp
using Reporting.CodeFirst;
using Reporting.Styling;

var report = ReportBuilder.Create("Sales")
    .NamedStyle("Amount", s => s with { Format = "N2" })
    .NamedStyle("Highlight", s => s with { BasedOn = "Amount" })
    .ReportHeader(h => h.Text("42").BasedOn("Highlight"))
    .Build();

var edited = report.WithStyles(styles =>
{
    styles.Set("Highlight", new Style(BasedOn: "Amount").WithFontStyle(FontStyle.Bold));
    foreach (var usage in styles.FindUses("Amount"))
        Console.WriteLine(usage.Path);
    styles.Rename("Amount", "Price");
    styles.Duplicate("Price", "Alternative");
    styles.Replace("Price", "Alternative");
    styles.Remove("Alternative");
});
```

`WithStyles` retorna outro relatório com as mesmas fontes, funções e mapas. O original permanece intacto. No exemplo, `Highlight` termina com negrito e formato `N2` sem depender da base excluída. Para editar diretamente uma definição, use `new Reporting.Layout.ReportStyleEditor(definition)` e leia `Definition` ao concluir. `FindUses` informa o caminho, o identificador do componente quando aplicável e se a dependência é indireta.

## Temas por empresa

Um tema fornece valores para estilos nomeados. O nome do estilo é o vínculo entre o modelo e o tema e diferencia maiúsculas de minúsculas. Use nomes estáveis como `Amount` ou `Title`. Um componente sem vínculo continua com a aparência do modelo.

O motor resolve primeiro os padrões do tema, depois a cadeia de estilos do relatório, os ajustes locais e as expressões. Por último, aplica as regras condicionais. Assim, se o tema indicar fundo azul e texto branco, mas o relatório já definir texto preto, o resultado será texto preto sobre fundo azul. Para liberar uma propriedade para o tema, escolha **Herdar** em vez de **Restaurar padrões**.

### Experimentar no Designer

1. Abra o exemplo **17 · Temas do relatório** no Designer do Blazor Server.
2. Em **Relatório → Temas do relatório…**, compare `Ocean` nas versões 1 e 2 e `Sunrise` na versão 1. A galeria mostra o estilo efetivo e as referências alteradas em relação ao relatório sem tema. Essa comparação é das declarações, antes de avaliar expressões e regras de cada registro.
3. Selecione **Aplicar** e abra **Prévia**. O fundo do subtítulo “Vendas por cliente × produto” muda. A fonte, o alinhamento e a cor do texto definidos pelo exemplo continuam prevalecendo.
4. Para voltar, selecione **Somente estilos do relatório** e aplique. **Cancelar** mantém a última escolha confirmada.

A seleção vale para a guia aberta, a prévia e as saídas preparadas a partir dela. Salvar o modelo não incorpora o tema, nem a identidade da empresa. Ao trocar o catálogo, o Designer limpa a seleção das guias abertas. Mantenha a instância do catálogo estável enquanto a empresa e suas permissões forem as mesmas.

### Integrar pelo host e pelo Code First

O host identifica a empresa pela sessão autenticada, carrega apenas as versões autorizadas e fornece um catálogo por empresa. A chave é o par exato de identificador e versão. O identificador da empresa é definido pela aplicação. Nunca use o nome de um arquivo enviado para decidir a empresa.

```csharp
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Serialization;
using Reporting.Styling;

var theme = new ReportTheme("Ocean", "2", new Dictionary<string, Style>
{
    ["Title"] = new Style(BackgroundColor: Color.FromHex("#B6D9FF"))
});
var catalog = new ReportThemeCatalog("North", [theme]);

var template = ReportBuilder.Create("Sales")
    .NamedStyle("Title", s => s with { HorizontalAlignment = HorizontalAlignment.Center })
    .ReportHeader(h => h.Height(12).Text("42").Bounds(0, 0, 80, 10).BasedOn("Title"))
    .Build();

var execution = template.WithTheme(catalog, "Ocean", "2");
var document = await execution.PaginateAsync();
var bytes = ReportThemeSerializer.Save(theme);
var imported = ReportThemeSerializer.Load(bytes);
```

No Blazor, passe o catálogo ao componente. Habilite a importação local apenas quando desejado.

```razor
<ReportDesigner ThemeCatalog="@catalog" AllowThemeImport="true" />
```

`execution.Definition` contém os estilos resolvidos para a execução. Para salvar ou editar o modelo original, use `execution.TemplateDefinition`. Outra chamada a `WithTheme` parte desse modelo. Para uma definição carregada diretamente use `catalog.Resolve(definition, "Ocean", "2")`. O cache pertence à instância do catálogo e separa cada versão e cada instância de definição por referência fraca. Para atualizar a coleção ou trocar de empresa, forneça um novo catálogo.

Por padrão, uma versão ausente produz `KeyNotFoundException`. Para registrar o diagnóstico e seguir com o modelo original, informe explicitamente o tratamento de ausência.

```csharp
var executionWithFallback = template.WithTheme(catalog, "Ocean", "3",
    onMissing: message => Console.Error.WriteLine(message));
```

### Compartilhar arquivos de tema

**Exportar tema** grava o tema escolhido em `report.theme.json`. **Exportar estilos do relatório** usa as declarações locais e gera o identificador `Report` na versão `1`. A aplicação pode escolher outros identificadores ao criar `ReportTheme`. O arquivo transporta estilos e suas bases. Ele não transporta componentes, fontes de dados, credenciais ou scripts.

```json
{
  "format": "omni-report-theme",
  "schemaVersion": 1,
  "id": "Ocean",
  "version": "2",
  "styles": {
    "Title": { "backgroundColor": "#B6D9FF" }
  }
}
```

A versão do esquema é independente da versão do tema. A importação aceita arquivos de até 1 MiB e de 1 a 512 estilos. As bases devem existir no próprio tema. Ciclos, chaves duplicadas, campos desconhecidos, imagens de fundo e expressões não fazem parte do contrato. A importação local permite experimentar o arquivo na guia. Ela não registra o tema no catálogo corporativo. Para disponibilizá-lo a outros usuários, a aplicação deve validar o arquivo, autorizar sua inclusão e fornecer o novo catálogo.

## Exemplo 35 · Contas a receber

Abra **35 · Contas a receber** no Designer. Use **Relatório → Temas do relatório…** e aplique **Ocean v2**. Na prévia, confira a coluna de saldo. A cor de fundo vem do tema, o alinhamento vem de `Number` e o formato numérico de `Amount`. O exemplo usa dados sintéticos e não depende de serviços externos.

| Fatura | Condição | Resultado esperado |
|---|---|---|
| 1 | Saldo positivo em dia | Texto regular |
| 3 | Saldo positivo em atraso | Negrito |
| 4 | Saldo negativo em dia | Vermelho |
| 12 | Saldo negativo em atraso | Vermelho e negrito |

Em **Regras**, teste o registro 12. A primeira condição altera apenas a cor e a segunda acrescenta o negrito. Ative a parada na primeira regra para ver o efeito sobre a segunda. Para editar por código, use a mesma fábrica do exemplo.

```csharp
using Reporting.Layout;
using Reporting.Samples.CodeFirst.Reports;
using Reporting.Styling;

var ocean = Sample35_Receivables.Theme("Ocean", "2", Color.FromHex("#B6D9FF"));
var catalog = new ReportThemeCatalog("Demo", [ocean]);
var report = Sample35_Receivables.Build(12).WithTheme(catalog, "Ocean", "2");
var prepared = await report.PaginateAsync();
```

Salve `report.TemplateDefinition` para continuar a edição. Para distribuir o resultado já calculado, salve `prepared` com `RenderedReportFile.Save`. A reabertura do REPDOC dispensa a consulta e o catálogo. O Excel no modo visual recebe o valor numérico e a formatação resolvida. Uma regra do relatório não se transforma em regra dinâmica da planilha.

### Exportar para RDL

O exportador sinaliza `RDL_NAMED_STYLES` para a tabela de estilos e `RDL_STYLE_RULES` para condições que não converte em expressões nativas do SSRS. Metadados privados em caixas de texto podem auxiliar a leitura pelo OmniReport. Outros leitores podem ignorá-los. Para exigir fidelidade, use `new RdlExporter { StrictMode = true }`. Quando há perda, a gravação lança `RdlMigrationException` antes de escrever bytes. Em modo permissivo, consulte `Warnings`. Para preservar a autoria, use os formatos nativos.

## Desempenho da paginação incremental

O cenário `--styles` usa o exemplo 35 com três campos por registro, estilos herdados e o mesmo tema nas duas variantes. `baseline` desliga as regras e `rules` ativa as duas. O teste percorre as páginas e confere o total de linhas, saldos negativos e vencimentos. Não acumula as páginas nem inclui gravação de arquivos ou tempo do navegador.

```powershell
dotnet build benchmarks/Reporting.Benchmarks -c Release
foreach ($count in 10000, 100000, 1000000) {
    foreach ($mode in "baseline", "rules") {
        dotnet benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll --styles $mode $count
    }
}
```

Resultados locais em Windows com .NET 10 e configuração Release. A tabela usa a mediana de três processos por cenário. Descarte a primeira linha de 1.000 registros de cada execução, usada para aquecimento. O pico corresponde ao conjunto de trabalho do processo, incluindo o aquecimento. O volume alocado por registro inclui objetos já liberados.

| Registros | Regras | Páginas | Primeira página | Total | Pico | Bytes alocados por registro |
|---:|---|---:|---:|---:|---:|---:|
| 10.000 | Sem | 278 | 17,22 ms | 0,518 s | 58,9 MiB | 8.900 |
| 10.000 | Duas | 278 | 18,91 ms | 0,657 s | 63,4 MiB | 13.361 |
| 100.000 | Sem | 2.778 | 15,91 ms | 1,937 s | 63,2 MiB | 8.852 |
| 100.000 | Duas | 2.778 | 19,37 ms | 2,420 s | 68,1 MiB | 13.309 |
| 1.000.000 | Sem | 27.778 | 15,03 ms | 8,913 s | 61,7 MiB | 8.824 |
| 1.000.000 | Duas | 27.778 | 15,67 ms | 14,287 s | 66,2 MiB | 13.278 |

Com um milhão de registros, os tempos variaram entre 8,124 e 15,348 s sem regras e entre 13,004 e 22,526 s com regras. As medianas indicam custo adicional de cerca de 60% nesse cenário. A variação entre execuções impede tratar o resultado como garantia de latência.

O renderizador reutiliza até 128 combinações de declarações imutáveis por instância. Cada condição continua sendo avaliada no registro correspondente. Na medição inicial com um milhão de registros e duas regras, antes do reaproveitamento, foram alocados 13.694 bytes por registro. A mediana depois da mudança foi de 13.278 bytes, cerca de 3% a menos. Não foi demonstrado ganho de tempo com essa otimização.
