# P2.3D.5 · Aceite da proteção PDF

O objetivo é avaliar o caminho de servidor. O ensaio usa dados sintéticos, com credenciais públicas exclusivas de teste. A configuração de uma aplicação real deve seguir o [guia de proteção](protecao-pdf.md).

## Método

A entrada é um REPDOC v4 de Rich Text com 100.000 pedidos e 2.273 páginas. O consumidor abre o pacote com limite de materialização de um byte. A medição inclui a abertura do índice, a exportação e o fechamento da saída em disco. A preparação prévia do REPDOC, a rede, a fila da aplicação e o navegador ficam fora desse intervalo.

O ensaio compara dois executáveis compilados fora do repositório. O primeiro referencia apenas o projeto de PDF comum. O segundo referencia o módulo opcional de proteção. Neste último medimos tanto a chamada comum a `SkiaPdfExporter` quanto a operação autorizada pelo provedor. O controle com módulo mede a presença da dependência, sem executar a política de download do Blazor.

Cada cenário tem um processo de aquecimento descartado e três processos medidos, em ordem alternada. Cada processo começa com seu próprio runtime e inclui o custo de inicialização do código. O relógio é monotônico. A primeira escrita indica quando o destino aceitou os primeiros bytes. O pico gerenciado e os bytes privados são amostrados a cada 25 ms e no fim da operação. Os picos podem perder eventos breves. A alocação acumulada inclui objetos já coletados. O volume dos temporários é a soma dos tamanhos lógicos ao selar os arquivos, sem contabilizar metadados do sistema de arquivos.

## Resultado local

Windows x64, Intel Core i7-12700H, SDK .NET 10.0.405, Release, `DOTNET_PROCESSOR_COUNT=6`, PDFsharp 6.2.4. A entrada de 4.623.464 bytes foi gerada pelo benchmark do repositório. Os [dados brutos](benchmarks/pdf-protection.json) identificam o aquecimento pela rodada zero. Tempos em milissegundos e volumes em bytes no arquivo. Nas linhas comuns, zero nas fases de proteção indica ausência de instrumentação separada.

| Mediana | Comum isolado | Comum com módulo | Protegido |
|---|---:|---:|---:|
| Total | 33,362 s | 33,575 s | 36,722 s |
| Primeira escrita | 14,218 s | 14,736 s | 36,689 s |
| Pico privado amostrado | 44,92 MiB | 45,83 MiB | 68,18 MiB |
| Pico gerenciado amostrado | 18,38 MiB | 18,31 MiB | 38,33 MiB |
| Alocação acumulada | 3,26 GiB | 3,26 GiB | 3,44 GiB |
| Temporários selados | 0 | 0 | 2 |
| Volume temporário | 0 | 0 | 8.496.336 bytes |
| PDF entregue | 4.216.381 bytes | 4.216.381 bytes | 4.279.955 bytes |

A presença do módulo variou o tempo do caminho comum em +0,64% e o pico privado em +2,02%. Nenhuma das métricas de controle ultrapassou o limiar de investigação. Os oito PDFs comuns coincidiram byte a byte. Nenhum dos 12 processos deixou temporários do provedor.

Com proteção ativa, o total mediano aumentou 10,07% sobre o comum isolado e 9,37% sobre o comum com módulo. O limiar de regressão do caminho comum não se aplica ao trabalho adicional solicitado. O maior impacto para o usuário é esperar pela validação antes de receber qualquer byte. Para esse volume, mostrar progresso durante a geração e dimensionar os tempos de espera do host para a operação completa.

| Fase protegida | Mediana |
|---|---:|
| Abertura, configuração, autorização e espera inicial | 0,230 s |
| Geração e fechamento do temporário de origem | 34,795 s |
| Proteção e fechamento do segundo temporário | 0,975 s |
| Reabertura e verificação | 0,407 s |
| Entrega em disco e finalização | 0,326 s |

As medianas das fases são independentes e não precisam somar a mediana total. A entrega variou de 0,188 s a 2,785 s. Ela inclui a preparação da cópia, a liberação dos temporários e o fechamento do destino. A dispersão em máquina compartilhada impede tratar os números como garantia de latência.

## Concorrência e cancelamento

Dois trabalhos independentes usaram a mesma instância com duas vagas. A prova sincronizou os dois no início da geração para assegurar a ocupação. O terceiro foi cancelado na fila. Os dois documentos válidos terminaram em 61,21 s no conjunto, com pico privado amostrado de 81,05 MiB e gerenciado de 44,40 MiB no processo compartilhado. O tempo inclui a sincronização inicial. É uma prova de concorrência, não uma estimativa de vazão sustentada.

Um quarto trabalho foi cancelado na transição para a verificação, após a gravação do temporário protegido. Os dois cancelados entregaram zero bytes. Não restaram arquivos de estágio. O PDFium reabriu os dois documentos concorrentes e encontrou 2.273 páginas em cada um.

## Leitura e fidelidade

| Verificação | Resultado |
|---|---|
| PDFium no Windows | Conferiu revisão 6 e quantidade de páginas nos seis PDFs protegidos. No terceiro processo medido, recusou abertura sem senha e com senha incorreta, conferiu as permissões, o texto das 2.273 páginas, os pedidos de 1 a 100.000 sem lacunas e os pixels das páginas 1, 1.137 e 2.273 a 144 dpi. |
| Poppler 24.02.0 no Ubuntu via WSL | Recusou abertura sem senha e leu os 100 mil pedidos na ordem esperada no mesmo arquivo protegido. |
| Microsoft Edge 159.0.4402.78 | O leitor integrado, baseado em Adobe Acrobat, solicitou a senha, abriu o exemplo de duas páginas com etiquetas PDF417 e indicou permissões limitadas. |
| Corpus funcional | Conferência de abertura, permissões, texto e pixels em saídas do relatório, preparado, Canvas e variantes de permissões. Contrato com Rich Text, matriz e expedição passaram na seleção de duas páginas, inclusive decodificação de PDF417. |

Os leitores e decodificadores são ferramentas externas de conferência, sem distribuição nos pacotes. O teste do Edge não homologa o aplicativo Acrobat Reader independente. Faltam esse leitor, os leitores realmente usados no PDV e o serviço instalado sob conta dedicada no Windows. Registrar versão do leitor, abertura com senha correta e incorreta, impressão, cópia, edição e fidelidade visual antes de liberar o ambiente de destino.

## Decisão arquitetural

Manter o provedor opcional no servidor e o caminho comum independente. Os consumidores externos .NET 10 e .NET 10 Windows executaram a fila sem Core, Layout, Hosting ou Blazor. A variante Windows exerceu `ServiceBase` em processo. As dependências adicionais passaram na auditoria MIT, inclusive PDFsharp 6.2.4. Nenhum pacote foi publicado.

O aceite local permite avançar com a revisão da integração. A liberação em produção continua condicionada às homologações externas e à medição no hardware de destino. Não usar o tempo de entrega em disco como estimativa do download em rede.

## Critérios de operação

- O PDF sem proteção deve permanecer idêntico byte a byte com ou sem a referência opcional. Investigar aumento acima de 10% nas medianas do caminho comum.
- Uma solicitação protegida precisa de autorização e de senha de abertura. A saída só começa após a conferência da revisão e das permissões. O leitor continua responsável por aplicar as restrições.
- O limite de tamanho vale separadamente para cada temporário. Reservar até duas vezes o limite por trabalho ativo, além dos destinos finais, do REPDOC e dos demais arquivos da aplicação. Dois trabalhos com limite de 32 MiB por arquivo exigem planejar até 128 MiB para esses temporários.
- O provedor limita a concorrência por instância. As réplicas do serviço não compartilham o semáforo. O limite não é uma cota de RAM. O PDFsharp trabalha com o documento durante a regravação. Não extrapolar o consumo de um relatório de texto para documentos com imagens grandes.
- O cancelamento é cooperativo entre fases. Uma chamada síncrona já iniciada pode terminar antes do descarte. O consumidor deve descartar qualquer destino parcial caso a transferência seja interrompida.

## Reprodução

Use uma pasta de saída nova fora do repositório e um caminho de entrada ainda inexistente. Execute na raiz com o SDK da solução e o ambiente de conferência visual já usado no projeto.

```powershell
dotnet build benchmarks/Reporting.Benchmarks -c Release
dotnet benchmarks/Reporting.Benchmarks/bin/Release/net10.0/Reporting.Benchmarks.dll --repdoc rich 100000 ../large.repdoc
python -B tools/quality/pdf_protection_benchmark.py ../large.repdoc ../pdf-protection-check
artifacts/fidelity-env/Scripts/python.exe -B tools/quality/check_protection_benchmark.py ../pdf-protection-check
```

O primeiro script compila os consumidores, verifica as licenças adicionais, grava os 12 resultados e executa a prova de carga. O segundo usa a ferramenta externa PDFium para conferir a sequência dos pedidos, o texto de todas as páginas, três amostras visuais a 144 dpi, a revisão e as permissões. A pasta de saída contém os PDFs sintéticos, os dados intermediários e `pdf-protection.json`. Não use documentos de clientes nesse procedimento.
