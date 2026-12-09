# Arquivo de relatório paginado do Canvas

**Proposta para aprovação.** Uma aplicação desenha um documento uma vez e salva suas páginas em um arquivo `.repdoc`. Outra aplicação pode abrir esse arquivo para visualizar, imprimir ou gerar um PDF. Quem abre o arquivo precisa apenas do motor e do componente de saída escolhido.

```mermaid
flowchart LR
    A["Código de desenho"] --> B["RecordingRenderingContext"]
    B --> C["RenderedReport"]
    C --> D["Salvar arquivo .repdoc"]
    D --> E["Abrir em outra execução"]
    E --> F["ReportViewer"]
    E --> G["Impressora"]
    E --> H["PDF vetorial"]
```

## Formato e compatibilidade

A versão 1 terá um identificador de formato, versão explícita, nome do relatório, diagnósticos e uma sequência de páginas com a quantidade declarada. Cada página guardará seu número, papel, orientação, margens e operações na ordem de desenho. As operações terão identificadores estáveis. Textos guardarão conteúdo e estilo, imagens guardarão seus bytes e caminhos guardarão comandos, contornos, preenchimentos e recortes. Coordenadas e tamanhos conservarão as unidades do motor. As fontes serão referenciadas por família e estilo. A aparência tipográfica na máquina de destino dependerá das fontes disponíveis.

O leitor validará o formato, a versão e as páginas antes de entregar o documento. Arquivos truncados, operações desconhecidas e documentos que ultrapassem os limites de leitura produzirão erro explícito. Um arquivo de referência da versão 1 fará parte dos testes de compatibilidade. As definições editáveis em `.repx` e `.repjson` continuarão com seus fluxos atuais.

## API e saídas

Em `Reporting.Layout`, a API proposta é `RenderedReportFile.Save(report, stream)` e `RenderedReportFile.Load(stream)`, com sobrecargas para caminho de arquivo. O chamador continuará responsável por fechar os streams que fornecer. A gravação por caminho só substituirá um arquivo existente depois de concluir a escrita. A implementação aproveitará a serialização de primitivas onde ela preservar o contrato da versão 1.

O carregamento devolverá um `RenderedReport`. A aplicação poderá passá-lo à propriedade `Report` do Viewer, ao exportador de PDF ou ao serviço de impressão. A primeira versão carregará o documento em memória. O tamanho máximo aceito na abertura será explícito e configurável.

## Exemplos e dependências

| Exemplo | Fluxo proposto |
|---|---|
| `Minimal` | Continuar demonstrando o desenho direto com PDF e impressão. O guia indicará quando usar persistência e apontará para o exemplo correspondente. |
| `CanvasDocument` | Console com comandos separados para desenhar e salvar, abrir e exportar para PDF, ou abrir e imprimir no Windows. Os comandos de leitura funcionarão em outro processo e receberão apenas o caminho do documento e o destino. |
| `CanvasViewer` | Permitir baixar as páginas exibidas e abrir um arquivo local, inclusive um criado pelo console. Depois da abertura, navegação, impressão e exportação usarão o documento carregado. Se o arquivo for inválido, manter o documento anterior e mostrar o motivo. |

O exemplo de persistência ficará separado porque `Reporting.Layout` também referencia projetos de expressões e fontes de dados. O console mínimo continuará demonstrando as dependências necessárias para desenho e saída direta.

## Critérios de aceite

- Gravar um documento de várias páginas com texto, imagem, linhas, formas, curvas e recortes aninhados. Fechar o gravador, reabrir o arquivo e comparar a configuração e as operações de cada página. O contador de execuções do desenho deve permanecer em um.
- Abrir no navegador um arquivo gerado pelo console. Navegar entre páginas, selecionar texto e baixar o PDF a partir do documento carregado. Verificar também a mensagem de erro ao tentar abrir um arquivo inválido.
- Exportar em um segundo processo e verificar no PDF quantidade e dimensões das páginas, texto selecionável, imagens e desenho vetorial. Comparar o resultado visual com a exportação do documento original no mesmo ambiente.
- Imprimir o arquivo reaberto pela fila virtual do Windows e conferir o conteúdo e o papel de cada página. Registrar separadamente o que foi validado por testes e pela fila real.
- Ler a amostra fixa da versão 1, rejeitar versões desconhecidas e gravações incompletas, testar os limites de tamanho e verificar que uma falha ao salvar preserva o arquivo anterior.
- Manter código, mensagens de exemplo e testes em inglês, e os guias de uso em português.
