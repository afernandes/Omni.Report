# R5A · Serialização do Tablix

A [R5 do plano arquitetural](auditoria-arquitetural-r0.md) começa pelo Tablix. A família reúne grupos, medidas, células com outros elementos, estilos, mesclagem e paginação. A referência é a main após o [PR #346](https://github.com/afernandes/Omni.Report/pull/346), commit `82a5c7d`.

## Revisão das responsabilidades

| Formato | Ponto de atenção | Decisão na R5A |
|---|---|---|
| REPX | O leitor e o escritor do documento também interpretavam atributos, grupos e células. A ausência de um atributo pode significar um valor padrão. | Separar a leitura e a escrita da família. Preservar a leitura de `TituloMedida`, a escrita de `MeasureTitle` e a omissão dos valores padrão. |
| REPJSON | O bloco do Tablix ficava dentro do despacho de todos os tipos. A leitura de coleções ignora entradas nulas. | Extrair os dois sentidos e compartilhar a leitura de listas em `RepJsonArrays`. Manter a precedência de `measureTitle` sobre `tituloMedida`. |
| RDL | O escritor escolhia o layout enquanto emitia XML. Uma relação mestre pode ser perdida mesmo quando as medidas são representáveis. | [RdlTablixProjection](../src/Reporting.Serialization/Internal/Tablix/RdlTablixProjection.cs) escolhe tabela composta, matriz de medidas ou valor único e registra a perda da relação antes dos avisos de layout. |
| Importação RDL | [TablixItem](../src/Reporting.Serialization/RdlImporter.Tablix.cs) interpreta os eixos. [ReadMatrixMeasures](../src/Reporting.Serialization/RdlImporter.Matrix.cs) combina leitura de hierarquias, tradução de valores, totais e avisos. | Preservar esse caminho como referência independente para a R5G. |

Os [leitores e escritores específicos](../src/Reporting.Serialization/Internal/Tablix) recebem a função de leitura ou escrita do elemento contido em cada célula. Assim, o leitor continua usando o catálogo da aplicação para componentes externos. Identidade, estilo comum, migrações e a política de modo estrito permanecem nos pontos de entrada existentes. As assinaturas públicas e as versões dos formatos permanecem iguais.

### Tamanho dos arquivos de origem

Linhas físicas, incluindo comentários e espaços. As classes extraídas são contabilizadas separadamente dos arquivos de origem. A tabela mede a concentração de responsabilidades.

| Arquivo ou classe parcial | Antes | Depois |
|---|---:|---:|
| RepxReader.cs | 699 | 649 |
| RepxWriter.cs | 891 | 825 |
| RepJsonReader.cs | 690 | 630 |
| RepJsonWriter.cs | 918 | 817 |
| RdlWriter, quatro arquivos | 1.777 | 1.761 |
| RdlImporter, quatro arquivos | 2.067 | 2.067 |

## Evidências e reprodução

- Os [arquivos de referência](../tests/Reporting.Serialization.Tests/Tablix/Fixtures) foram gravados antes da extração. O [teste de contrato](../tests/Reporting.Serialization.Tests/Tablix/TablixSerializationContractTests.cs) lê ambos, compara os modelos e regrava cada um no outro formato. A comparação usa as árvores XML e JSON para tolerar diferenças de indentação. Manter essas referências fixas ao alterar o serializador.
- Os três novos casos passaram antes e depois da mudança. As duas projeções com perda combinam vínculo mestre com mesclagem ou ausência de um eixo dinâmico. O modo permissivo registra os avisos e o estrito produz os mesmos diagnósticos sem escrever no destino.
- Os testes existentes cobrem o exemplo antigo 13, tabelas com linhas compostas, paginação, estilos, importação estrita e validação pelo esquema RDL. A suíte de serialização passou de 576 para 579 casos.
- [ExpiryBadgeTests](../tests/Blazor/Reporting.Designer.Blazor.Tests/Features/Creation/ExpiryBadgeTests.cs) verifica se o catálogo restaura o selo de vencimento dentro de uma célula nos dois formatos nativos. A suíte do Designer passou de 745 para 747 casos.

```powershell
dotnet test tests/Reporting.Serialization.Tests -c Release
dotnet test tests/Blazor/Reporting.Designer.Blazor.Tests -c Release
```

## Continuação proposta

A [R5B](refatoracao-r5b.md) prioriza o contrato JSON de página única. A expansão por família começa na R5C. Na R5G, separar a interpretação das hierarquias RDL da construção das medidas. Fixar arquivos de entrada com ramos paralelos, células mescladas, totais personalizados e títulos dinâmicos. Comparar a ordem e o conteúdo dos avisos nos dois modos e preservar a importação de tabelas planas. A R6 depende de aprovação própria.
