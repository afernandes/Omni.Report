# Distribuição local do Omni.Report 0.2.0

A versão dos pacotes é `0.2.0`, sem sufixo. Este procedimento gera artefatos de teste local. A publicação é uma etapa separada. As [notas da versão](../CHANGELOG.md) detalham o conteúdo e a [matriz de pacotes](https://github.com/afernandes/Omni.Report/wiki/Matriz-de-pacotes-NuGet) orienta a escolha por aplicação.

## Gerar e verificar os arquivos

Use PowerShell no Windows, SDK .NET 10, workloads `maui-windows` e `android` e Python 3.10 ou posterior. Execute na raiz do repositório com uma pasta nova. Interrompa se algum comando falhar.

```powershell
$version = "0.2.0"
$root = Join-Path $PWD "artifacts/0.2.0"
$feed = Join-Path $root "feed"
$project = "src/Printing/Reporting.Printing.Android"

dotnet build OmniReport.slnx -c Release -warnaserror -p:Version=$version
if ($LASTEXITCODE) { throw "Solution build failed." }
dotnet test OmniReport.slnx -c Release --no-build --logger trx --results-directory "$root/results"
if ($LASTEXITCODE) { throw "Solution tests failed." }
dotnet pack OmniReport.slnx -c Release --no-build -o $feed -p:Version=$version
if ($LASTEXITCODE) { throw "Solution pack failed." }

$options = @("-c", "Release", "-p:OMNIREPORT_BUILD_ANDROID=true", "-p:Version=$version",
             "-p:ContinuousIntegrationBuild=true", "--artifacts-path", "$root/android")
dotnet build $project @options
if ($LASTEXITCODE) { throw "Android build failed." }
dotnet pack $project @options --no-build -o $feed
if ($LASTEXITCODE) { throw "Android pack failed." }
python -B tools/quality/distribution.py --packages $feed --version $version --android
if ($LASTEXITCODE) { throw "Distribution validation failed." }
```

Para executar também os testes de integração, deixe o Docker em modo Linux disponível e aponte `OMNIREPORT_TEST_LUALS` para o executável do servidor LuaLS. Confira os testes ignorados nos TRX. Em uma máquina com a fila virtual Microsoft Print to PDF instalada, acrescente `--print-pdf` ao verificador. Consulte o [escopo detalhado da R10F](refatoracao-r10f.md).

| Conjunto | Resultado esperado |
|---|---|
| Distribuição convencional | 46 pacotes, incluindo CLI e Templates |
| Impressão Android | Um pacote com o assembly do alvo Android real |
| Símbolos | 46 arquivos `.snupkg`. Templates contém apenas os modelos |
| Consumo externo | Versão única, dependências internas disponíveis e nenhum `ProjectReference` |
| Templates | Criar biblioteca, incluir outro componente e compilar com CodeFirst 0.2.0 |

## Usar o feed em uma aplicação

Para um projeto de teste novo, mantenha o diretório de cache separado de outras compilações locais de mesma versão. Use um caminho absoluto para o feed. Em `NuGet.Config`, associe o prefixo `AndersonN.Omni.Report.*` somente ao feed local, conforme a [matriz](https://github.com/afernandes/Omni.Report/wiki/Matriz-de-pacotes-NuGet). As dependências externas continuam vindo do NuGet.org.

```powershell
dotnet add package AndersonN.Omni.Report.Rendering.Skia --version 0.2.0 --no-restore
dotnet restore --configfile NuGet.Config --packages .packages
dotnet list package --include-transitive --no-restore
```

Para o PDF direto, as únicas bibliotecas do Omni.Report devem ser Drawing, Canvas e Rendering.Skia. Veja o [exemplo Minimal](../samples/Reporting.Samples.Minimal/README.md) e o [tutorial dos templates](template-biblioteca-componentes.md).

## Critérios para a publicação futura

O [workflow de release](../.github/workflows/release.yml) confere a versão e as notas antes de compilar. Empacota o Android separadamente, reúne os arquivos e executa a validação completa antes da autenticação nos feeds. Um erro nessa validação impede o envio aos dois destinos.

Use os artefatos gerados pelo workflow a partir da revisão aprovada. Não reutilize o feed local de ensaio. A validação de um consumidor Android comprova a compilação para a plataforma. Impressão física e execução em aparelho exigem ensaios próprios.
