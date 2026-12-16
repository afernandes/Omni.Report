# Mapa de seções e grupos no ReportViewer

O mapa permite ir diretamente a uma região, loja ou categoria sem carregar imagens das páginas intermediárias. Na barra do leitor, abra **Mapa do documento**. Se a [pesquisa](pesquisa-reportviewer.md) estiver aberta, escolha **Seções** no mesmo painel. Em relatórios com mais de uma página, a guia [Páginas](miniaturas-reportviewer.md) permite navegar pelas miniaturas.

## Experimente com o exemplo 31

Execute o projeto `Reporting.Samples.BlazorServer` e escolha **31 · Store directory**. O exemplo também está na barra de amostras do Designer.

1. Abra **Seções** e expanda **East** e **West**. Ambas têm uma loja **Central**. Cada loja leva à ocorrência da região correspondente.
2. Escolha **West → Central → Books**. O leitor posiciona o foco na categoria. A página também pode conter o final da loja anterior.
3. Em **Buscar**, procure `Books`. Volte a **Seções** e confira o item ativo. A pesquisa pode encontrar cabeçalhos repetidos na página de continuação. O mapa mantém um destino por ocorrência do grupo, no primeiro cabeçalho.
4. Em um painel estreito, toque em um destino para recolher a lista. Abra o mapa novamente para consultar o caminho. **Voltar à página** recupera a posição inicial. **Esc** fecha o painel na página atual.

| Tecla | Ação com o foco no mapa |
|---|---|
| ↑ e ↓ | Percorrer os destinos visíveis |
| ← | Recolher o grupo ou ir ao pai |
| → | Expandir o grupo ou ir ao primeiro filho |
| Home e End | Ir ao primeiro e ao último destino visível |
| Enter ou Espaço | Acionar o botão em foco, seja a seta de expansão ou o destino |
| Tab e Shift+Tab | Percorrer os comandos do painel |

## Como definir a estrutura

No Designer, selecione o texto do cabeçalho do grupo e preencha **Mapa do documento** (`DocumentMapLabel`) com um rótulo ou uma expressão de modelo, por exemplo `{Fields.Region}`. Repita nos cabeçalhos dos grupos internos. O mapa usa a ordem dos grupos do relatório. Um marcador (`Bookmark`) também serve como destino quando não existe rótulo.

No Code First, use os mesmos atributos nos elementos da banda. O trecho abaixo faz parte do [exemplo completo](../samples/Reporting.Samples.CodeFirst/Reports/Sample31_StoreDirectory.cs).

```csharp
.Group("Region", "Fields.Region", g => g.RepeatHeader()
    .Header(h => h.Height(11)
        .Text("Region: {Fields.Region}").At(0, 0).Size(140, 10).Bold()
        .DocumentMapLabel("{Fields.Region}")))
.Group("Store", "Fields.Store", g => g.RepeatHeader()
    .Header(h => h.Height(9)
        .Text("Store: {Fields.Store}").At(4, 0).Size(136, 8).Bold()
        .DocumentMapLabel("{Fields.Store}")))
```

- O primeiro destino de um cabeçalho representa o grupo para os níveis internos. Outros destinos do mesmo cabeçalho aparecem no mesmo nível. Grupos sem destino deixam os filhos ligados ao ancestral nomeado mais próximo.
- A banda de detalhe só contribui quando há destinos explícitos. Marcadores iguais com o mesmo rótulo dentro do mesmo grupo compartilham a entrada.
- O relatório preparado, o documento em memória e a reabertura de um `.repdoc` preservam a ordem física e as coordenadas. Os identificadores opcionais `OccurrenceId` e `ParentOccurrenceId` de `ReportSection` valem dentro do documento. Ao receber um identificador repetido, o índice mantém o primeiro destino. Só aceita pais já encontrados para evitar ciclos.
- Sem metadados de parentesco, os destinos formam uma lista simples. Barras, espaços e nomes repetidos não criam níveis. Se não houver destinos, o comando e a guia **Seções** ficam ocultos.

## Modo compacto

Para manter o seletor de seções na barra em vez do painel hierárquico, configure a instância do Viewer.

```razor
@using Reporting.Viewer.Blazor

<ReportViewer PreparedReport="@document"
              Options="@(new ReportViewerOptions { UseCompactSectionPicker = true })" />
```

O mapa também funciona sem a pesquisa quando `ShowSearch = false`. Carregue o script `_content/Reporting.Viewer.Blazor/reporting-viewer.js` no host para os atalhos e a gestão de foco.
