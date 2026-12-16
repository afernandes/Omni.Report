# Miniaturas sob demanda no ReportViewer

Em relatórios com mais de uma página, abra **Miniaturas** na barra do Viewer ou escolha **Páginas** no painel de navegação. A guia compartilha o espaço com [Buscar](pesquisa-reportviewer.md) e [Seções](mapa-secoes-reportviewer.md). A página atual aparece destacada.

## Experimente com mil páginas

1. Execute `dotnet run --project samples/Reporting.Samples.BlazorServer` e abra **22 · Dispatch register (1,000 pages)** em `/report/dispatch-register/large`. A versão original de 100 páginas permanece disponível.
2. Abra **Páginas** e arraste a barra de rolagem até a página 900. O documento principal permanece na página atual enquanto você percorre a lista.
3. Selecione **Página 900** e confira a referência `DS-0900`. Em painéis de até 680 px, a lista se recolhe ao selecionar a página. Abra a guia novamente para localizar a página atual.
4. Com foco na lista, use ↑ e ↓ para mover o foco, Home e End para ir ao primeiro ou último item, e Enter ou Espaço para abrir a página. **Esc** fecha o painel na página atual. **Voltar à página** restaura o ponto de leitura anterior.
5. Se uma imagem falhar, **Tentar novamente** repete apenas a geração da miniatura afetada.

Na prévia do Designer, escolha o exemplo **31 · Store directory**. Abra a página desejada pelas miniaturas. Use **Ir para a origem** e escolha um elemento para selecioná-lo no layout. Abrir o seletor de origem não gera imagens.

## Configuração do host

A guia é habilitada por padrão. Para ocultá-la, configure a instância do componente.

```razor
@using Reporting.Viewer.Blazor

<ReportViewer PreparedReport="@document"
              Options="@(new ReportViewerOptions { ShowThumbnails = false })" />
```

A implementação opera sobre `RenderedReport` e `PreparedReport`. O componente carrega o módulo JavaScript da lista ao abrir a guia. O host deve servir os recursos estáticos do pacote Blazor. Se o host registrar um `IPagePreviewRenderer`, o Viewer usa o método `RenderPng` desse serviço para as miniaturas, inclusive quando a página principal usa SVG.

## Limites e cancelamento

- A abertura do documento não gera miniaturas. A lista monta as páginas visíveis e até um item extra de cada lado. A altura da linha é fixa, mas a imagem mantém a proporção do papel. A resolução solicitada cabe em aproximadamente 320 × 248 pixels, sujeita ao arredondamento do renderizador.
- A fila espera 45 ms para a rolagem estabilizar. Uma geração síncrona por vez evita chamadas simultâneas ao renderizador personalizado. Mudar a janela ou fechar a guia cancela o trabalho pendente. Uma chamada síncrona já iniciada termina normalmente.
- O cache do Viewer mantém até 24 miniaturas ou 8 MiB de URLs de imagem codificadas em Base64, o que ocorrer primeiro. O descarte prioriza a miniatura usada há mais tempo. Fechar a guia permite reaproveitar o cache ao reabrir. Trocar de documento ou descartar o Viewer libera suas referências. O cache de leitura continua separado e limitado a três páginas.
- O teto em bytes representa o conteúdo codificado em ASCII. A memória das strings .NET, os objetos da interface e as imagens decodificadas no navegador têm custos adicionais.

## Medição local no Edge

Em uma execução local do Blazor Server com janela de 1440 × 920 px e o exemplo de mil páginas, a guia fechada não montou imagens. A tabela mostra as janelas observadas durante a navegação.

| Operação | Páginas montadas | URLs de imagens | Pixels decodificados, estimativa RGBA | Dados recebidos via WebSocket |
|---|---|---:|---:|---:|
| Abrir a guia | 1 a 5 | 19.914 bytes | 1.091.400 bytes | 32.350 bytes |
| Rolar até a página 900 | 899 a 904 | 25.036 bytes | 1.309.680 bytes | 35.917 bytes |

A estimativa usa a largura e a altura naturais de cada imagem multiplicadas por quatro bytes por pixel. Os dados recebidos somam os conteúdos das mensagens WebSocket no intervalo da ação, antes de selecionar a página principal. Incluem atualizações da interface. Esses números variam com o conteúdo, a tela e o ambiente. Os testes automatizados também verificam as chamadas ao renderizador, os limites dos dois caches, a troca de documento, o cancelamento e a recuperação após erro.
