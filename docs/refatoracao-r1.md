# Primeiro lote de refatoração · C1, C2 e R1

[Roadmap](../ROADMAP.md) · [Diagnóstico anterior](auditoria-arquitetural-r0.md) · [Decisão sobre cultura](adr/0002-cultura-invariavel.md)

## Resultado

- **C1** — a regra condicional usa as próprias conversões para produzir uma cópia independente. O histórico de colagem preserva gradiente, ângulo, cor final e estilo de fonte. [Teste de colagem](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Commands/SelectionCommandTests.cs) e [teste de filho com cor semântica e expressão](../tests/Blazor/Reporting.Designer.Blazor.Tests/ConditionalFormatGradientTests.cs).
- **C2** — a leitura da cultura passou para a definição do relatório. A cultura invariável sobrevive à edição e à serialização. Uma chave ausente continua usando o padrão do motor. [Testes de cultura](../tests/Blazor/Reporting.Designer.Blazor.Tests/ReportCultureTests.cs).
- **R1** — a aplicação continua referenciando [designer.js](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer.js) e [components.css](../src/Blazor/Reporting.Designer.Blazor/wwwroot/css/components.css). O primeiro passou de 2.495 para 317 linhas e o segundo de 1.340 para 11. Os 15 módulos JS e as sete folhas CSS novas têm, respectivamente, até 310 e 334 linhas. A contagem de arquivos de produção acima de 500 linhas caiu de 30 para 28 e a de arquivos com pelo menos mil linhas caiu de oito para seis.

## Integração e ciclo de vida

Preservar a estrutura de diretórios ao distribuir os recursos da biblioteca. Quem publica os recursos estáticos padrão do Blazor não precisa incluir novas tags. Quem copia arquivos manualmente também precisa distribuir as pastas `js/designer/` e `css/components/`. Invalidar o cache do conjunto ao trocar de versão. A primeira chamada de uma interação pode aguardar a importação. Ao integrar diretamente por JavaScript, usar `await` nos métodos de instância.

[instance.js](../src/Blazor/Reporting.Designer.Blazor/wwwroot/js/designer/instance.js) compõe os módulos de tela, gestos e área de trabalho para uma raiz. O registro repetido preserva os manipuladores instalados e atualiza a referência .NET. O descarte interrompe os ouvintes, limpa os marcadores de ligação, observadores e guias. Uma importação pendente não recria uma sessão descartada.

## Como repetir a validação

1. Executar em Release as suítes Designer.Blazor, Core, Serialization, CodeFirst, Layout e Golden. Verificar especialmente os testes acima, o SVG de prévia e a presença do sombreamento no PDF após a colagem. Conferir o aviso de conversão RDL e a rejeição no modo estrito.
2. Iniciar `dotnet run --project samples/Reporting.Samples.BlazorServer`, abrir `/designer` e carregar o exemplo 01. Usar um contexto novo para cada idioma, en e pt-BR. Conferir os painéis em 180, 240 e 320 px e alternar entre os temas claro e escuro.
3. Arrastar uma guia horizontal, mover e redimensionar o título, selecionar dois elementos com Ctrl, arrastar um controle e um campo para o detalhe e desfazer. Conferir o zoom com Ctrl e roda. Em 393 × 852, testar ajuste automático e pinça.
4. Em duas raízes independentes, registrar duas vezes, enviar um gesto a uma delas, descartar e registrar novamente. Conferir uma única chamada para a raiz ativa e nenhuma para a outra ou a descartada.
5. Empacotar o Designer em Release e conferir no NuGet a presença dos módulos e das folhas de estilo. A comparação com a base 0.1.1 informou cinco referências antigas de exportadores não resolvidas. A criação do pacote local foi concluída.

No Edge, a comparação das capturas antes e depois no tema claro em pt-BR mostrou zero pixel diferente em 180 px e em 393 × 852. Em 240 e 320 px houve cinco pixels diferentes por captura na mesma pequena região do painel esquerdo. O teste de pinça usou emulação. A validação das duas raízes utilizou referências .NET simuladas. Não houve teste em dispositivo físico nem em WebView MAUI.

## Próxima decisão

A [R2A](refatoracao-r2a.md) foi aprovada e implementada. A [R2B](refatoracao-r2b.md) entregou o gerenciamento de documentos e abas. Manter os comandos e adaptadores de saída em mudanças separadas.
