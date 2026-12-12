# Editores de componentes no Designer

As etapas A, B e C foram implementadas. Consulte o [guia do Designer](designer.md#editores-de-componentes) para os atalhos, o registro de editores externos e o contrato de abertura dos sub-relatórios.

## Objetivo e limites

O duplo clique inicia a ação de edição principal do componente. O mesmo comando deve estar disponível pelo teclado (F2) e no menu de contexto. O atalho F8 continua reservado para expressões. Preservar o editor rápido do rótulo e da caixa de texto, inclusive Enter, Esc, Shift+Enter, fx e histórico. Não mudar o formato dos documentos nem exigir uma dependência de UI no Code First.

## A. Comando e editores de conteúdo

Resolver a ação por tipo concreto do modelo. Permitir que a aplicação registre um editor de componente via DI, seguindo a convenção de AddOmniReportPropertyEditors. Preferir a personalização do host e oferecer as propriedades quando não houver editor específico. O editor de componente trata o objeto inteiro e complementa os editores individuais do PropertyGrid. Não carregar tipos de UI indicados pelo documento.

| Alvo | Ação |
|---|---|
| Rótulo e caixa de texto | Edição rápida no local com fx |
| Imagem | Origem, conteúdo e dimensionamento |
| Código de barras e QR Code | Conteúdo e opções pertinentes à simbologia |
| Componente externo | Editor registrado pela aplicação. Demonstrar com o selo de vencimento |
| Demais controles | Propriedades do item selecionado |

## B. Componentes de dados

Reaproveitar a edição de séries, linhas e medidas em diálogos específicos. O modelo usa Tablix para tabela e matriz. Escolher a interface pela configuração do Tablix, sem acrescentar um segundo tipo de tabela.

| Alvo | Ação |
|---|---|
| Gráfico | Tipo, título, legenda, séries e expressões de dados |
| Tabela | Colunas, linhas, células e vínculos |
| Matriz | Origem, grupos de linha e coluna, medidas e vínculo mestre |

## C. Sub-relatórios

O identificador do sub-relatório pertence ao catálogo da aplicação. Usar um resolvedor explícito do host para abrir o relatório associado em outra guia, reutilizando a guia já aberta. Preservar alterações do pai e manter históricos separados. Se faltar identificador ou o host não resolver o relatório, oferecer edição do vínculo, dados e parâmetros com uma mensagem clara. Nunca interpretar o identificador como caminho ou URL a abrir diretamente.

## Fluxo de edição

```mermaid
flowchart TD
    A[Duplo clique, F2 ou menu] --> B{Alvo editável?}
    B -->|Não| C[Preservar bloqueio]
    B -->|Sim| D[Resolver editor pelo modelo]
    D --> E[Edição rápida ou diálogo com rascunho]
    D --> F[Abrir sub-relatório pelo host]
    D --> G[Exibir propriedades]
    E --> H{Aplicar?}
    H -->|Não| I[Descartar e devolver o foco]
    H -->|Sim| J[Validar e registrar uma operação no histórico]
    J --> K[Atualizar página e propriedades]
```

## Critérios de aceite

- Preservar identidade, posição, ordem, seleção e propriedades que o editor não alterar. Cancelar, falhar ou fechar sem mudanças não cria entrada no histórico. Uma confirmação equivale a um Ctrl+Z.
- Não capturar atalhos durante digitação, em outro diálogo ou no Monaco. Testar itens bloqueados, edição repetida e retorno do foco.
- Validar no navegador o exemplo de vendas, imagens, códigos, gráficos, tabelas, matrizes, sub-relatório e selo externo. Conferir REPX e REPJSON com testes automatizados, inclusive expressões e vínculos.
- Interface em inglês e pt-BR, código e testes em inglês, documentação em português. Separar markup, lógica e estilos.
