# Pesquisar no ReportViewer e na prévia do Designer

Abra a lupa na barra do leitor. Com o foco na página, use **Ctrl+F** ou **Cmd+F**. Fora do leitor ou dentro de um campo editável, o atalho continua disponível para o navegador ou a aplicação.

Quando o relatório contém destinos, **Buscar** e **Seções** compartilham o painel. A consulta permanece disponível ao alternar entre as duas opções. Consulte o [mapa de seções e grupos](mapa-secoes-reportviewer.md).

## Experimente com o exemplo 22

1. Abra **Dispatch register** no aplicativo Blazor Server. Na página 1, pesquise `DS-0097` e pressione **Enter**. O leitor carrega a página 97.
2. Troque a consulta para `DS-` e clique em **Buscar**. Confira os 100 resultados. A lista mostra até 50 por vez. Use os intervalos no fim ou no início da lista para trocar de grupo.
3. Com o foco no campo, **Enter** avança e **Shift+Enter** volta. Também é possível clicar nas setas ou diretamente em um trecho. Em painéis de até 680 px, tocar no resultado recolhe a lista. Toque novamente na lupa para consultá-la.
4. **Voltar à página 1** fecha a busca e restaura a página e a rolagem de origem. **Esc** ou o botão de fechar mantém a página atual. O zoom escolhido permanece ativo.

Na prévia do Designer, abra o exemplo 20 e procure `R$ 88,00` com a cultura pt-BR. Alterne entre SVG e PNG. Em relatórios com várias páginas, use a guia [Páginas](miniaturas-reportviewer.md) para navegar visualmente. Use **Ir para a origem** para localizar um elemento no layout.

## Como a busca funciona

- A pesquisa começa com **Buscar** ou **Enter**. Compare o texto já formatado com **Diferenciar maiúsculas** e **Palavras inteiras**. A comparação usa a cultura atual, conserva os acentos e considera letras, números, marcas combinantes e sublinhados como partes da palavra.
- A lista distingue ocorrências dentro de um mesmo bloco. A página realça o bloco em amarelo e contorna o atual em laranja. Em SVG, o leitor tenta realçar também o trecho quando identifica um único texto horizontal com métricas compatíveis. Com quebras, rotações ou métricas ambíguas, use o trecho marcado na lista. No PNG o destaque é por bloco.
- É possível ir a um resultado durante a varredura. **Parar** mantém os resultados parciais identificados. Para reiniciar, pressione **Buscar**. Cada lote de navegação guarda até 1.000 ocorrências. O sinal `+` indica que há mais. **Continuar com os próximos resultados** substitui o lote pelo seguinte, a partir da última ocorrência. Para voltar ao primeiro lote, refaça a pesquisa.
- A pesquisa pertence à instância e ao documento. Ao abrir um detalhe e voltar, o relatório de origem recupera a consulta e a seleção. Trocar o documento ou aplicar parâmetros que geram outro relatório descarta a busca anterior.
- Não há OCR, expressões regulares nem junção entre blocos. É pesquisado o texto de cada instrução de desenho, inclusive em páginas exibidas como imagem. O recorte restringe o retângulo de destaque e elimina blocos inteiramente fora dele. Um bloco parcialmente cortado ainda pode conter texto além da parte visível. A busca não consulta campos brutos nem executa o relatório novamente.
- O realce pertence à interface. Não é gravado no documento nem enviado à impressão ou aos exportadores.

## Integração com Blazor

A barra do Viewer habilita a pesquisa por padrão. Carregue uma vez o script `_content/Reporting.Viewer.Blazor/reporting-viewer.js` no host para os atalhos, o foco, a rolagem e a medição do SVG. Para ocultar a lupa em uma instância, defina `ShowSearch` nas opções.

```razor
@using Reporting.Viewer.Blazor

<ReportViewer PreparedReport="@document"
              Options="@(new ReportViewerOptions { ShowSearch = false })" />
```

## Pesquisa sem interface

O [ReportTextSearch](../src/Reporting.Document/Search/ReportTextSearch.cs) pertence a `Reporting.Document`. O mesmo método aceita um `RenderedReport` em memória ou uma implementação de `IPreparedPageSource`, como `PreparedReport`. A enumeração percorre as páginas físicas sem gerar imagens intermediárias. Não há índice na abertura. O custo de uma varredura completa cresce com o conteúdo do documento.

```csharp
using Reporting.Layout;

static ReportSearchMatch? FindDispatch(IPreparedPageSource document, CancellationToken token)
{
    var search = new ReportTextSearch("DS-0097", wholeWord: true);
    return search.Find(document, cancellationToken: token)
        .SelectMany(batch => batch.Matches)
        .FirstOrDefault();
}
```

Os índices de página, primitiva e posição no texto começam em zero. Para continuar, passe a última ocorrência em `after` com o mesmo documento e a mesma consulta. `PagesScanned` conta páginas concluídas, inclusive as que não contêm resultados. Concluir ou interromper a enumeração libera o leitor. O documento continua sob responsabilidade da aplicação.
