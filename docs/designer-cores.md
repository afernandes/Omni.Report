# Cores e preenchimentos no Designer

## Formatar um relatório

Abra **01 · Vendas** na amostra Blazor e selecione o título. Na barra, use a seta ao lado do **A** para escolher a cor do texto. A seta do balde abre a paleta de fundo. O botão principal reaplica a última cor escolhida para esse uso na sessão. Enquanto ainda não há uma escolha, ele usa o valor da seleção ou abre a paleta.

Em **Propriedades → Aparência**, clique na amostra ao lado do hexadecimal. O tooltip informa a opacidade. A grade continua oferecendo favoritos, restauração e **fx**. Para mudar uma expressão existente, abra **fx**. A barra protege a seleção se houver uma expressão conflitante ou um item bloqueado.

1. Passe o mouse sobre uma amostra para visualizar a alteração. Com o teclado, abra o seletor, pressione ↓ e percorra as opções com as setas. Home e End levam aos extremos.
2. Clique ou pressione Enter para aplicar. Esc ou um clique fora descarta o rascunho. A prévia de texto e fundo ocorre no navegador e não executa o relatório.
3. Em **Personalizar cor…**, arraste o ponto no campo de saturação e brilho, ajuste a matiz e use o controle de opacidade. Os campos RGB permitem informar a cor pelo teclado. Compare as amostras anterior e nova. **Aplicar** confirma a mudança.
4. Use **Ctrl+Z** para desfazer e **Ctrl+Y** para refazer uma alteração na seleção. Nos editores com rascunho próprio, confirme também o diálogo que contém a propriedade.
5. Na prévia, confira o resultado com dados reais. Expressões e formatação condicional podem mudar a cor conforme o registro.

O conta-gotas depende da disponibilidade de `EyeDropper` no navegador. A cópia usa a área de transferência do navegador. Quando esses recursos não estão disponíveis, use o campo HEX para copiar e colar manualmente.

## Transparência e herança

| Valor | Efeito |
| --- | --- |
| `#FF0000` | Vermelho RGB. Ao editar os canais RGB de uma cor existente, o editor conserva a opacidade atual. |
| `#80FF0000` | Vermelho com alfa 128 de 255, aproximadamente 50,2%. |
| `#00FF0000` | Vermelho explicitamente transparente. Continua sendo uma cor definida. |
| Limpar | Remove o valor local de uma propriedade anulável. O resultado pode vir de um estilo nomeado ou da paleta automática de um gráfico. |
| Sem preenchimento na barra | Remove o fundo local e o gradiente da seleção quando a edição do conjunto está disponível. Um estilo herdado pode voltar a aparecer. |

O formato de oito dígitos é **#AARRGGBB**. O Designer faz a conversão para a ordem usada pelo CSS. Para forçar opacidade total ao colar uma cor, informe o prefixo `FF` no formato de oito dígitos ou leve a opacidade a 100%. O quadriculado indica transparência. A diagonal indica ausência de valor e a amostra dividida representa valores mistos.

## Gradientes

Abra a seta do fundo na barra e escolha **Gradiente**. Selecione uma direção, alterne entre as duas cores e confira a faixa de prévia. Além das direções horizontal, vertical, radial central e diagonais, há três modos com ângulo ajustável. **Sólido** remove o gradiente ao confirmar. A alteração conjunta entra em uma única operação no histórico.

Também é possível usar os campos individuais de cor inicial, cor final, direção e ângulo no painel. Quando uma dessas propriedades tem expressão, use os campos individuais. O editor de preenchimento conjunto fica indisponível para preservar a expressão. Retângulos e elipses usam a própria cor de preenchimento.

## Paletas da aplicação

Em um host Blazor, registre a configuração em `Program.cs` antes de construir a aplicação.

```csharp
using Reporting.Designer.Blazor.Features.Formatting.Colors;

builder.Services.Configure<DesignerColorOptions>(options =>
{
    options.RecentLimit = 8;
    options.AddPalette("Corporate", palette => palette
        .Add("Primary", "#1E3A5F")
        .Add("Secondary", "#0F766E")
        .Add("Highlight", "#80EA580C"));
    options.AddPalette("Status", palette => palette
        .Add("Success", "#16A34A")
        .Add("Warning", "#F59E0B")
        .Add("Error", "#DC2626"));
});
```

- **Recentes** guarda as escolhas confirmadas no seletor, inclusive a opacidade. O limite padrão é oito e pode variar de zero a 64. Zero desativa a lista.
- **Neste relatório** reúne valores literais da definição, incluindo bandas, elementos, estilos e marca-d’água. A coleta não avalia scripts ou expressões de registros.
- **Cores da aplicação** usa também os provedores `IReportResourceProvider` já registrados. Os grupos personalizados mantêm os nomes informados pelo host.
- **Cores padrão** fornece a grade básica. O valor escolhido é gravado no relatório. Essas amostras literais mantêm o valor salvo mesmo se o host mudar de paleta.

Para componentes externos, exponha uma propriedade pública editável de tipo `Reporting.Styling.Color` ou `Color?` nos metadados do componente. A grade seleciona o editor pelo tipo. Use `Color?` quando o usuário puder limpar o valor.

## Code First e Canvas

O Designer usa os tipos existentes do motor. No Code First, aplique as mesmas cores ao elemento.

```csharp
using Reporting.CodeFirst;
using Reporting.Styling;

var start = Color.FromHex("#80FF0000");
var end = Color.FromHex("#FFFFFF");
var report = ReportBuilder.Create("Colors")
    .Detail(d => d.Height(12)
        .Label("Total").At(1, 1).Size(50, 10)
        .Color(Color.Black)
        .BackgroundGradient(start, end, BackgroundGradientType.LeftRight))
    .Build();
```

Em uma página Canvas, use `page.Context.DrawRectangle(bounds, null, new BrushStyle(start, end, BackgroundGradientType.LeftRight))` com `Reporting.Rendering`. Para um preenchimento sólido, use `new BrushStyle(start)`. Valide a composição sobre o fundo desejado no SVG, no PDF e no destino de impressão. Os dispositivos podem rasterizar as bordas de maneiras diferentes.

## Ajustar o ângulo e o tipo de preenchimento

Selecione um rótulo ou uma caixa de texto. Na barra de formatação, abra a seta da cor de fundo e escolha **Gradiente**. Escolha as cores inicial e final e um dos modos abaixo. Ajuste o controle deslizante ou digite o ângulo em graus inteiros de 0 a 359. Confira a amostra e clique em **Aplicar**. **Esc** descarta a edição. **Ctrl+Z** desfaz a alteração de toda a seleção.

| Modo | Resultado |
|---|---|
| Linear por ângulo | Transição da cor inicial para a final ao longo do eixo |
| Espelhado | Cor inicial nas duas extremidades e cor final no centro |
| Bicolor | Duas áreas de cor uniforme, divididas no centro |

O ângulo cresce no sentido horário. A 0° o eixo aponta para a direita, a 90° para baixo, a 180° para a esquerda e a 270° para cima. O comprimento do eixo é calculado pela projeção dos cantos. Em um retângulo largo, 45° difere da diagonal entre cantos opostos.

Em **Propriedades**, ajuste as cores, o modo e **Ângulo do gradiente (°)**. O ângulo só afeta esses três modos. Uma expressão vinculada a uma propriedade do preenchimento protege o conjunto contra alterações acidentais pela barra.

```csharp
using Reporting.CodeFirst;
using Reporting.Rendering;
using Reporting.Styling;

var start = Color.Semantic("Primary", Color.FromHex("#1E3A5F"));
var end = Color.FromHex("#CCE5FF");
var report = ReportBuilder.Create("Gradient")
    .Detail(d => d.Height(12).Label("Sales").At(1, 1).Size(50, 10)
        .BackgroundGradient(start, end, BackgroundGradientType.Reflected, angle: 37))
    .Build();

var brush = new BrushStyle(start, end, BackgroundGradientType.Reflected, GradientAngle: 37);
```

No Canvas use `page.Context.DrawRectangle(bounds, null, brush)`. Os valores do código são periódicos a cada 360°. REPX e REPJSON preservam a configuração. O RDL usa uma direção aproximada e perde a divisão ou o espelhamento. Para preservar a aparência prefira SVG ou PDF. A exportação tabular para Excel não reproduz esses preenchimentos.

## Usar um relatório com as cores de várias empresas

Registre uma paleta no host do Designer. No exemplo Blazor Server, a fábrica recebe o provedor de serviços do escopo atual. Em produção, obtenha os valores da empresa autenticada nesse escopo.

```csharp
using Reporting.Styling;

builder.Services.AddScoped(_ => new ReportPalette(new Dictionary<string, Color>
{
    ["Primary"] = Color.FromHex("#1E3A5F"),
    ["Secondary"] = Color.FromHex("#007D80"),
    ["Success"] = Color.FromHex("#137547"),
    ["Warning"] = Color.FromHex("#AD5100")
}));
```

1. Abra a cor de texto ou de fundo na barra de formatação ou em **Propriedades**.
2. Em **Cores do tema**, escolha **@Primary**. O nome indica que a cor acompanha a empresa. A dica mostra o valor usado. Uma cor personalizada fixa o valor escolhido.
3. Salve em REPX ou REPJSON. Abra o arquivo em outra instância do Designer com um valor diferente para `Primary` e confira a prévia. Sem a chave, o relatório usa a cor de reserva gravada na escolha original.

Cada instância do Designer lê a paleta na inicialização. Ao trocar de empresa, recrie o escopo e a instância. Em Blazor Server o escopo normalmente dura todo o circuito. A paleta aceita cores literais e ignora diferenças de maiúsculas e minúsculas nas chaves. Use até 64 caracteres, começando por uma letra ASCII, seguidos de letras ASCII, números, ponto, hífen ou sublinhado.

### Code First e geração fora do Designer

```csharp
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Styling;

var primary = Color.Semantic("Primary", Color.FromHex("#1E3A5F"));
var report = ReportBuilder.Create("Sales")
    .Detail(d => d.Height(12).Label("Sales").At(1, 1).Size(50, 10).Color(primary))
    .Build();

var palette = new ReportPalette(new Dictionary<string, Color> { ["Primary"] = Color.Blue });
using var scope = palette.Use();
using var prepared = await new ReportPaginator().PrepareAsync(new PaginationRequest
{
    Definition = report.Definition,
    DataSources = report.DataSources
});
```

Mantenha o escopo durante toda a paginação, inclusive ao consumir páginas sob demanda. Cada fluxo assíncrono pode usar sua própria paleta. As páginas preparadas guardam cores concretas e podem ser exportadas depois. Para mudar a identidade visual, gere as páginas novamente a partir da definição. Inclua a empresa e a versão da paleta na chave de qualquer cache de páginas.

No Canvas, abra o mesmo escopo antes de desenhar e mantenha-o até fechar a página. Use `page.Context.DrawRectangle(bounds, null, new BrushStyle(primary))` com `Reporting.Rendering`. Em um renderizador próprio, use `primary.Resolve()` antes de consultar os canais. Para armazenar a referência use `primary.ToDefinition()` (por exemplo, `@Primary:#1E3A5F`). O método `ToHex()` retorna a reserva literal.

## Conferir o contraste do texto

Ao selecionar um rótulo ou uma caixa de texto, procure a razão de contraste na barra de formatação. O painel **Problemas** reúne avisos `COLOR001` com um atalho para o componente. O aviso não impede a geração do relatório.

O cálculo usa a luminância relativa das cores sRGB após combinar a transparência do texto, do fundo e da banda sobre papel branco. Considera os estilos nomeados e adota como referência o [critério de contraste mínimo das WCAG 2.2](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html). A referência é 4,5:1 para texto comum e 3:1 para texto com pelo menos 18 pt ou 14 pt em negrito. A comparação utiliza o valor sem arredondamento.

A análise é uma estimativa estática para textos diretamente na banda. Ela omite casos com formatação condicional, trechos de texto formatados, expressões de estilo, gradientes ou imagens de fundo. Se o fundo não for opaco, também omite bandas com cor dinâmica ou página com marca-d’água. Confira a prévia para textos sobrepostos a outros objetos e para valores que dependem de dados.

## Substituir uma cor no relatório

1. Selecione um elemento com a cor desejada e abra **Relatório → Substituir cores…**. A busca de comandos também encontra essa ação.
2. Confira **Cor atual** e **Nova cor**. Para definir valores exatos use o seletor avançado. A comparação considera os quatro canais, incluindo a opacidade. Duas cores com o mesmo RGB e opacidades diferentes são distintas.
3. Marque os grupos que deseja alterar. O número ao lado de cada grupo indica as ocorrências disponíveis. O total considera apenas os grupos habilitados. Cada lado visível da borda e cada extremidade de gradiente são contados separadamente.
4. Clique em **Substituir cores**. Um único Ctrl+Z desfaz a operação inteira e Ctrl+Y a refaz. **Cancelar** fecha o diálogo sem modificar o relatório.

A ação cobre a cor do texto, fundos, gradientes, preenchimento de formas, bordas visíveis, séries de gráficos, bandas, estilos nomeados e texto da marca-d’água. Também inclui os valores de cor das regras condicionais. Não reescreve fórmulas, scripts, dados, cores de imagens ou propriedades específicas de componentes externos.

As alterações diretas ignoram itens bloqueados, seus filhos e propriedades controladas por expressão. **Estilos nomeados** começa desmarcado. Ao habilitá-lo, você altera a definição compartilhada uma única vez por propriedade, o que pode mudar a aparência de todos os elementos que a herdam, inclusive os bloqueados.
