# Evolução integral do Designer

Base da revisão em 12/12/2026 — main em 1358968. Escopo dos itens 5.1–5.4, 6.1, 7.2, 7.3, 9, 9.1 e 9.2. Uma aprovação cobre a sequência inteira. As etapas são pontos de integração e verificação.

Consulte o [guia de uso, Code First e extensibilidade](designer-espaco-de-trabalho.md).

## Arquitetura e dependências

O Designer mantém o estado de cada documento em DocumentTab. O próprio ReportDesigner coordena ações de menu, edição, preparação e exportação. A barra de ferramentas, a árvore e o teclado têm caminhos de execução diferentes. O CSS esconde a aplicação em telas de até 1023 px. PreviewMode exibe PNG e o ReportViewer já recebe PreparedReport. Essas condições orientam a ordem abaixo.

```mermaid
flowchart TD
 A[1. Comandos e extensibilidade] --> B[2. Espaço responsivo]
 B --> C[3. Estrutura e navegação]
 C --> D[4. Propriedades e seleção múltipla]
 D --> E[5. Formatação contextual]
 C --> F[6. Problemas e diagnóstico]
 F --> G[7. Prévia com ReportViewer]
 E --> H[8. Assistente de criação]
 G --> H
 H --> I[9. Validação integrada]
```

### Contextos e responsabilidades

Organizar por funcionalidade e extrair responsabilidades dos componentes atuais conforme cada fluxo migrar. Manter uma classe por arquivo, separar Razor, C# e CSS, preservar o modo interativo do host e usar o mesmo catálogo de localização em inglês e pt-BR. Código e testes em inglês, documentação em português. O núcleo de análise e geração deve funcionar no Code First sem Blazor. Preferências visuais pertencem ao usuário e ficam fora de REPX e REPJSON.

| Região | Ação e estado | Componentes menores previstos |
|---|---|---|
| ReportDesigner | Reduzir à composição por instância, aba e seleção | Documentos, comandos, preparação e exportação em serviços por responsabilidade |
| Workspace | Criar composição responsiva e gerenciar foco e medidas | Painéis, divisores, menu de excesso, preferências, barra de status |
| OutlineTree | Evoluir a navegação hierárquica | Busca, linha de objeto, indicadores e movimentação |
| PropertyGrid e MultiSelectionPanel | Compartilhar descritores e escrita de valores | Grupos, filtros, origem, valores mistos e redefinição |
| ContextToolbar | Criar composição por capacidades da seleção | Texto, borda, cor, formato, imagem, Tablix e extensões |
| ProblemsPanel | Manter filtros e item selecionado | Contadores, resultado, recomendação e correção |
| PreviewMode | Integrar o ReportViewer | Comandos do Designer, miniaturas e navegação à origem |
| NewReportWizard | Manter rascunho temporário | Galeria, dados, agrupamentos, cálculos, página, estilo e prévia |

Os componentes filhos herdam a interatividade. Cada região recebe somente o contexto necessário e envia intenções por callbacks ou pelo serviço de comandos. Dividir painéis complexos em componentes focados, com cerca de 50–150 linhas de marcação por responsabilidade como referência. Descartar observadores, listeners e recursos por instância. Não compartilhar seleção, documentos ou dados entre circuitos.

```mermaid
flowchart LR
 UI[Menu, atalhos, árvore, grade, toolbar, paleta e canvas] --> Cmd[Comando e contexto da aba]
 Host[Extensões autorizadas pelo host] --> Cmd
 Cmd --> Guard{Disponível e permitido?}
 Guard -->|Não| Why[Motivo acessível]
 Guard -->|Sim| Tx[Aplicar operação]
 Tx --> Doc[Documento e histórico da aba]
 Doc --> UI
 Doc --> Analyze[Analisadores compartilhados]
 Analyze --> Issues[Problemas]
 Issues --> Select[Localizar e focar origem]
 Select --> UI
 Doc --> Prepare[Preparar com parâmetros e dados]
 Prepare --> Viewer[ReportViewer]
 Viewer --> Select
```

## Sequência de implementação e aceite

### 1. Arquitetura, comandos e extensibilidade — 9, 9.1 e 9.2

- Extrair por funcionalidade documentos, seleção, área de transferência, formatação, preparação, diagnósticos e assistentes. Evitar transferir o componente monolítico para um serviço monolítico.
- Centralizar identificação, rótulo, atalho, disponibilidade, permissões, motivo de indisponibilidade e execução. Menu, paleta, toolbar, atalhos, Estrutura, grade e contexto devem respeitar as mesmas regras. Preservar atalhos locais em campos, Monaco e diálogos. Bloqueio, limites de banda e seleções heterogêneas devem ser avaliados antes da alteração.
- Uma intenção de edição gera uma operação reversível por aba, inclusive excluir, recortar, colar, duplicar, mover e formatar vários itens. Cancelamento, falha e operação sem efeito preservam estado e histórico.
- Formalizar e integrar comandos, provedores de toolbar, painéis, armazenamento de relatórios, analisadores, assistentes, modelos, recursos e preferências. Reaproveitar os registros de componentes e editores. Registrar por DI com precedência determinística e extensão demonstrada pelo host externo. Implementar cada contrato com um consumidor e testes no respectivo contexto. O documento não escolhe classes executáveis.
- Separar salvar, salvar como e baixar cópia no contrato de armazenamento. Uma falha de persistência mantém o estado alterado. Proteger a troca destrutiva de documento. Preservar o uso local sem serviço remoto.

### 2. Espaço de trabalho responsivo — 5.2

- Layout orientado à largura e altura do contêiner com CSS e ResizeObserver onde necessário. Remover o bloqueio por largura de janela. Redimensionar, recolher, restaurar e sobrepor painéis. Maximizar canvas, oferecer tela cheia quando disponível e restaurar o foco. Persistir preferências por usuário e instância com opção de restaurar padrões.
- Oferecer zoom manual, à largura, à página, à seleção e no cursor. Configurar unidade, grade, distância, tolerância das guias, margens, limites, réguas e elementos invisíveis. As coordenadas físicas e o documento impresso permanecem estáveis.
- Oferecer guias Layout, Código e Prévia, status e área inferior recolhível com Problemas, Histórico e Saída. Preservar o acesso a comandos pelo menu de excesso. Recalcular o canvas ao abrir ou fechar regiões.
- Em área larga, exibir painéis lado a lado. Em largura intermediária, reduzir comandos visíveis e recolher painéis conforme necessário. Em área estreita, usar um painel sobreposto por vez e diálogos adaptados à área disponível. Nenhum comando essencial pode desaparecer. Aplicar as mesmas regras a todas as entregas seguintes.

### 3. Estrutura — 7.2

- Exibir nome amigável separado da identidade técnica, resumo do conteúdo e hierarquia real dos contêineres. Renomear com F2 na árvore, mantendo F2 para editar no canvas. Preservar referências e validar nomes.
- Buscar, expandir ancestrais, sincronizar seleção, rolagem e destaque do canvas. Mostrar expressões, bloqueio, visibilidade e diagnósticos. Ações alinhadas e acessíveis por teclado e toque.
- Reordenar e transferir objetos entre bandas compatíveis com indicação do destino, alternativa por teclado e desfazer. Rejeitar destinos incompatíveis sem perder a seleção.

### 4. Propriedades e seleção múltipla — 7.3

- Compartilhar metadados entre seleção simples, múltipla e barra contextual. Distinguir valor misto, herdado, padrão, expressão e literal. Preservar fx, editores personalizados, objetos compostos e filtros atuais. Permitir edição coletiva com validação atômica e sem substituir expressões silenciosamente.
- Favoritos, filtro de alteradas, descrição, ordem alfabética ou por categoria, redefinir propriedade ou categoria, restaurar herança, paleta recente e corporativa, unidades e precisão. Tratar propriedades incompatíveis e seleções parcialmente bloqueadas de forma explícita.

### 5. Formatação contextual — 5.1

- Compor grupos pelas capacidades do modelo. Texto com fonte, tamanho, negrito, itálico, sublinhado, cores, alinhamentos, bordas, formatos numéricos e datas, estilo, limpar, pincel e fx. Imagem com substituição, dimensionamento, proporção, alinhamento e expressão. Tablix com dados, linhas, colunas, medidas, totais, estilo e editor conforme o modo.
- Expor ações de componente externo sem condições específicas no Designer. Compartilhar a escrita e o histórico com o PropertyGrid. Garantir uso por teclado, foco visível, indicação de estado misto e comandos em excesso acessíveis em telas estreitas.

### 6. Diagnósticos — 5.3

- Reutilizar validações existentes de expressões, scripts e paginação. Produzir diagnósticos estruturados com código, gravidade, origem, propriedade e orientação. Incluir layout, área imprimível, colunas, dados, relações, parâmetros, scripts, Tablix, componentes, recursos e exportação. Distinguir sobreposições intencionais e evitar duplicação.
- Oferecer execução manual e atualização incremental com cancelamento de resultados obsoletos. Não executar scripts ou consultas para análise estática. Permitir regras externas também pelo Code First.
- Filtrar por gravidade e origem. Ao ativar um item, selecionar e revelar o objeto, propriedade ou trecho de código. Correções automáticas somente quando determinísticas, confirmadas e reversíveis.

### 7. Prévia unificada — 5.4

- Compartilhar PreparedReport com o ReportViewer, definindo proprietário e descarte. Preservar dados, parâmetros, scripts autorizados, sub-relatórios, diagnósticos, cancelamento, exportadores registrados e impressão. Manter SVG selecionável, PNG opcional e carregamento sob demanda.
- Oferecer zoom e ajustes, seções, ir à página, localizar texto, miniaturas, alterar parâmetros e atualizar dados. Levar da ocorrência impressa ao objeto de origem, inclusive em detalhes repetidos. Validar mudança rápida de aba e impedir a exibição ou exportação de resultado antigo.

### 8. Assistente de novos relatórios — 6.1

- Galeria com em branco, tabular, agrupado, matriz, etiquetas, mestre/detalhe, térmico de 80 mm e fatura. Integrar assistentes, modelos e recursos do host.
- Selecionar fonte, campos e ordem, grupos, filtros, classificação, totalizadores, papel, orientação e estilo. Oferecer passos específicos por modelo, retorno sem perder valores e prévia real. Validar antes de avançar. Cancelar preserva o documento original.
- Gerar uma definição editável, também pelo Code First, e abrir em nova aba. Verificar reabertura em REPX e REPJSON, prévia e PDF para cada modelo.

```mermaid
flowchart LR
 New[Novo] --> Gallery[Escolher modelo]
 Gallery --> Data[Dados e estrutura]
 Data --> Design[Papel e estilo]
 Design --> Check[Diagnósticos]
 Check --> Preview[Prévia real]
 Preview -->|Voltar| Data
 Preview -->|Criar| Tab[Nova guia editável]
 Preview -->|Cancelar| Original[Documento original]
```

## Validação integrada

- Verificar serviços, contratos externos, serialização, Code First, testes de componentes e suíte de regressão do Designer e do Viewer. Exercitar o host de exemplo e os fluxos de impressão e exportação sem enviar a uma impressora física.
- No navegador, medir o contêiner real em 320, 390, 600, 768, 800, 1024, 1200, 1280, 1440 e 1600 px, com a janela fixa e também redimensionando o navegador. Conferir alturas reduzidas, zoom do navegador, temas, inglês e pt-BR. Exercitar painéis de 180, 240, 280 e 320 px onde aplicável.
- Verificar teclado, mouse e toque, foco de retorno, nomes acessíveis, atalhos, leitura de textos longos e ausência de controles cortados ou sobrepostos. A rolagem interna do papel em zoom manual é esperada. A página hospedeira não deve exigir rolagem horizontal para acessar comandos.
- Cobrir edição em lote, itens bloqueados, desfazer/refazer, falhas do host, validação e navegação, troca de aba, prévia com parâmetros e relatórios extensos. Validar com vendas, matriz por loja, etiquetas, scripts, selo externo e sub-relatório.
- Registrar resultados, limites e exemplos de integração na documentação em português. Encerrar somente após confrontar cada entrega com o comportamento observado.

## Resultado da validação local

- Compilação Release do Designer e do host BlazorServer sem erros nem avisos na conferência final. Passaram 578 testes do Designer, 79 do Viewer, 25 do DataConnect, 106 do Core, 237 de Layout, 576 de serialização e 220 de Code First. As suítes foram executadas separadamente. Os catálogos em inglês e pt-BR têm as mesmas 1.370 chaves.
- No Chromium, o contêiner e a janela foram redimensionados nas dez larguras previstas. As barras verificadas couberam sem transbordamento horizontal. Foram exercitados os painéis nas quatro larguras, o tema claro e escuro, a escala CSS de 125% e a abertura de preferências por toque emulado a 390 px. A escala CSS não reproduz integralmente o zoom nativo do navegador.
- A seleção de dois componentes foi mantida ao arrastar. Um único Ctrl + Z restaurou as duas posições. A busca, a renomeação, a ordenação na árvore, o comando externo do selo e a edição coletiva também foram exercitados.
- Os oito modelos passaram pela prévia no navegador. A reabertura em REPX e REPJSON e a geração de PDF foram verificadas em testes automatizados. A prévia permitiu localizar uma ocorrência e voltar à caixa de texto, trocar o formato da página, navegar nas etiquetas, baixar o PDF da matriz e abrir e cancelar a impressão.
- O ensaio usou o host de demonstração e dados de exemplo. Não houve envio a impressora física nem homologação em dispositivos móveis reais ou outros motores de navegador.
