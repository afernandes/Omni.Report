# P1 do Hosting, da execução de C# e da interface

Plano aprovado para os itens 11, 14 e 15 do [roadmap](../ROADMAP.md). O complemento de localização acrescentou os catálogos inglês e pt-BR. [Migração do Hosting](migracao-hosting-p1.md) · [ADR do Roslyn](adr/0001-confianca-na-execucao-de-csharp.md) · [Localização da interface](localizacao.md)

## 1. Formatos escolhidos pela aplicação

Hoje, mesmo quando a aplicação chama apenas `AddReporting()`, o Hosting registra Skia, PDF e Excel e o projeto referencia também DOCX. O consumidor que usa apenas PDF acaba restaurando ClosedXML e Open XML. [Registro atual](../src/Hosting/Reporting.Hosting.AspNetCore/ServiceCollectionExtensions.cs) · [Referências atuais](../src/Hosting/Reporting.Hosting.AspNetCore/Reporting.Hosting.AspNetCore.csproj)

```mermaid
flowchart LR
    A[Aplicação] --> H[Hosting e serviços básicos]
    H --> C[IReportExporter]
    A --> P[Pacote do formato escolhido]
    P --> C
    A -->|Todos os formatos| T[Reporting.Output.All]
```

**Mudança proposta.** O Hosting manterá o paginador, o registro de fontes, os serializadores, a impressão e a configuração padrão de renderização Skia. A aplicação referenciará cada pacote de saída de que precisa. O builder terá registro genérico de exportador, com uso como `UseOutput(new SkiaPdfExporter(options))`. O tipo concreto e `IReportExporter` resolverão a mesma instância. Para quem precisa do catálogo completo, já existe `AddOmniReportExporters()`.

**Migração.** A aplicação que depende dos atuais PDF e Excel implícitos passará a registrar os dois. A revisão aprovada acrescenta `UsePdfOutput`, `UseExcelOutput` e `UseDocxOutput` como extensões nos pacotes individuais, além do registro genérico. Chamadores já compilados precisarão recompilar. Documentar no changelog e nos exemplos a migração de cada chamada, inclusive opções personalizadas e resolução de opções por DI. Verificar a compatibilidade de pacote em relação à versão publicada e registrar apenas as quebras aprovadas.

**Aceite.** Restaurar consumidores mínimos com Hosting sozinho e com PDF, Excel ou DOCX individualmente. Inspecionar o grafo restaurado e as dependências dos pacotes gerados. O consumidor com PDF deverá gerar um documento legível sem restaurar ClosedXML, Open XML, Excel ou DOCX. Para cada formato, verificar o arquivo produzido, opções personalizadas e descoberta por DI. Testar também registro repetido do mesmo formato e a composição com o catálogo completo, para evitar entradas duplicadas no consumidor.

## 2. Origem confiável para código Roslyn

**Decisão proposta.** O host será responsável por autorizar a origem antes de criar o resolvedor. O pacote Roslyn continuará optativo. Uma definição com código embutido só terá esse código executado quando a aplicação configurar o resolvedor para aquela execução. O código autorizado roda no processo, com as permissões da aplicação. Carregar um arquivo externo, habilitar o pacote para um modelo interno ou ativar a migração RDL estrita não concede confiança a outros relatórios. [Política vigente](../SECURITY.md) · [Ponto de ativação](../src/Expressions/Reporting.Expressions.Roslyn/RoslynCode.cs)

```mermaid
flowchart LR
    A[Host recebe um relatório] --> B{Origem autorizada pelo host?}
    B -->|Sim e o relatório usa C#| C[Criar o resolvedor para essa execução]
    B -->|Não| D[Usar o fluxo padrão sem resolvedor Roslyn]
```

**Entrega e aceite.** Registrar a decisão em português num ADR, alinhar o guia do integrador e a política de segurança e emitir um aviso observável na ativação explícita, sem registrar código ou dados do relatório. Usar nos testes uma função inofensiva com resultado conhecido. Conferir a configuração padrão, a execução autorizada e duas execuções consecutivas com políticas distintas. Isolamento de código de terceiros poderá ser avaliado como outra entrega caso haja necessidade do produto.

## 3. Inglês na interface padrão

O Viewer já usa chaves em inglês e aceita um `IStringLocalizer` fornecido pelo host. No Designer, textos em português chegam tanto do markup quanto de modelos de apresentação e mensagens de operação. Por exemplo, a seleção de provedor, as ações de edição e o diálogo de impressão ainda misturam idiomas. [Viewer](../src/Blazor/Reporting.Viewer.Blazor/ReportViewer.razor.cs) · [Editor de fontes](../src/Blazor/Reporting.Designer.Blazor/Features/Data/Sources/Editor/DataSourceEditorDialog.razor)

**Entrega.** Revisar menus, comandos, propriedades, diálogos, estados vazios, erros próprios do produto, mensagens JavaScript, dicas e nomes acessíveis no Designer, no Viewer e nas mensagens apresentadas pela integração de dados do Designer. O complemento aprovado usa o Omni Localization, com inglês como referência e fallback e um catálogo pt-BR selecionado pela cultura de interface. [Plano complementar](plano-localizacao-interface.md) A formatação de datas e números continuará seguindo a cultura aplicável. Textos definidos pelo autor, campos de dados, valores de parâmetros, identificadores serializados e traduções fornecidas pela aplicação conservarão seu significado.

**Aceite.** Conferir no navegador a abertura e edição de um relatório, fonte de dados, parâmetros, prévia, exportação e impressão, com atenção a foco, tooltips e rótulos acessíveis. Executar testes dos componentes em inglês e em cultura `pt-BR`, incluindo um relatório com títulos em português e valores decimais. Nos testes de integração do Viewer, conferir ainda a tradução fornecida pelo host e a saída padrão quando ela estiver ausente.

## Conclusão da P1

Executar os testes dos projetos afetados e a validação de pacotes. Atualizar o roadmap com a evidência de cada item após a respectiva entrega. O código e os testes novos ou revisados seguirão o inglês. A documentação de uso, migração e decisões será em português.
