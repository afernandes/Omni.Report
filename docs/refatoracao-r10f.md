# R10F · Validação da distribuição do Omni.Report

A [R10D](refatoracao-r10d.md) separou os adaptadores do motor de paginação. A R10F verifica se essa separação se mantém quando uma aplicação instala os pacotes NuGet. O [verificador](../tools/quality/distribution.py) cria os consumidores em uma pasta temporária externa ao repositório e remove os arquivos ao terminar.

## O que é verificado

A lista esperada vem dos projetos de produção em `OmniReport.slnx`, mais CLI e Templates. O processo isolado de Lua é um executável sem pacote próprio. O Android tem uma compilação separada. Hoje a distribuição convencional tem 46 pacotes e a validação combinada tem 47. Cada pacote precisa do README, da mesma versão e de referências internas disponíveis no conjunto. Os pacotes com código precisam dos símbolos em `.snupkg`. O pacote Templates inclui apenas modelos.

O cache de pacotes começa vazio em cada execução. Os consumidores compartilham esse cache temporário. O `NuGet.Config` restringe `AndersonN.Omni.Report.*` à pasta candidata. A fonte externa fornece as dependências de terceiros. Cada aplicação usa `PackageReference` com versão exata. O verificador compara as dependências restauradas com as esperadas, rejeita referências a projetos e confere as DLLs do Omni.Report publicadas nos consoles.

| Consumidor | Critério |
|---|---|
| Templates | Criar uma biblioteca, adicionar outro componente e compilar com o Code First da versão candidata. |
| Document | Gravar a nota de expedição e a folha de estoque do Minimal em um `.repdoc` de duas páginas sem o motor de bandas. Conferir o manifesto v4 e os lotes vetoriais de doze retângulos em outro pacote com trechos formatados. Validar a pesquisa e a seleção fora de ordem com materialização bloqueada. O consumidor independente do Viewer confere as coordenadas após a reabertura. |
| Viewer.Blazor | Abrir o segundo pacote por `PreparedReport` em um host externo, verificar o SVG inicial, o seletor de saída e a imagem da segunda página. O Viewer inclui o motor de bandas. |
| Output.Json | Reabrir o arquivo em outro processo e conferir o conteúdo e a ordem das páginas pelo leitor indexado. Exportar só a segunda página e verificar seu texto. |
| Output.Pdf | Gerar o documento completo e a seleção da segunda página. Conferir cabeçalho, marcador de fim e quantidade de páginas em ambos. |
| Output.All | Registrar nove formatos distintos e exportar conteúdo em todos eles. |
| Printing.EscPos | Gerar comandos para as duas páginas em memória, sem enviar dados a um dispositivo. |
| Printing.WindowsSpooler | Carregar o driver no Windows. Com `--print-pdf`, imprimir as duas páginas na fila virtual Microsoft Print to PDF. |
| Minimal | Executar os modos direto e fluente com três bibliotecas do Omni.Report. No Windows, repetir com a quarta biblioteca, GDI. |
| Printing.Android | Com `--android`, verificar o pacote real e compilar uma biblioteca que instancia o driver com `Android.Content.Context`. |

Os [consumidores de teste](../tools/quality/consumers) são programas de verificação. A execução usa os desenhos do [Minimal](../samples/Reporting.Samples.Minimal/README.md). A verificação estrutural de PDF não mede fidelidade visual. Impressão física e execução em aparelho Android exigem validação no equipamento.

## Como reproduzir no Windows

Use o SDK .NET 10, Python 3.10 ou posterior e o workload `maui-windows`. Para incluir o driver Android, instale também o workload `android`. Execute na raiz do repositório com um diretório novo por versão. O exemplo gera uma versão local de teste. Nenhum comando publica em servidores.

```powershell
$version = "0.2.0-r10f.1"
$feed = "artifacts/r10f/packages"
dotnet build OmniReport.slnx -c Release -warnaserror -p:Version=$version
dotnet pack OmniReport.slnx -c Release --no-build -o $feed -p:Version=$version
python -B tools/quality/distribution.py --packages $feed --version $version
```

Para validar o conjunto completo, acrescente o pacote Android à mesma pasta. A pasta de compilação separada impede que o alvo portátil substitua o driver real.

```powershell
$project = "src/Printing/Reporting.Printing.Android"
dotnet build $project -c Release -p:Version=$version -p:OMNIREPORT_BUILD_ANDROID=true --artifacts-path artifacts/r10f/android
dotnet pack $project -c Release --no-build -o $feed -p:Version=$version -p:OMNIREPORT_BUILD_ANDROID=true --artifacts-path artifacts/r10f/android
python -B tools/quality/distribution.py --packages $feed --version $version --android
```

Adicione `--print-pdf` somente em uma máquina com a fila virtual instalada. Para usar pacotes de terceiros previamente baixados, acrescente `--external-source "$HOME/.nuget/packages"`. Sem `--version` o script lê a versão de `Directory.Build.props`. Sem `--android` ele exige uma pasta contendo apenas o conjunto convencional.

## Integração contínua e release

O [CI](../.github/workflows/ci.yml) reúne os artefatos convencionais e os do Android em um job separado. A [release](../.github/workflows/release.yml) confere as notas da versão, compila o driver real em diretório separado e verifica o conjunto completo com `--android` antes de autenticar e enviar os pacotes. Uma falha na validação bloqueia os dois destinos de publicação. O Android continua como artefato separado de CI. A validação local não cria tags, não publica pacotes e não inicia uma release.
