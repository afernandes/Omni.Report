# P0.2 · Fidelidade de renderização e impressão

## Como avaliar a saída

A suíte compara o mesmo documento posicionado em quatro destinos. O [catálogo de referência](../tests/Rendering/Reporting.Rendering.Gdi.Tests/FidelityReports.cs) usa Canvas gravado para a etiqueta e os recibos. O painel usa Code First e paginação real. O [teste de saída](../tests/Rendering/Reporting.Rendering.Gdi.Tests/OutputFidelityTests.cs) gera um SVG de página pelo mesmo exportador do Viewer, PDF vetorial e imagens independentes de Skia e GDI.

O [comparador](../tools/quality/fidelity.py) abre o SVG no Edge e rasteriza o PDF com PDFium. A 254 dpi, cada pixel representa 0,1 mm. A referência é a geometria esperada de cada região. Isso permite encontrar defeitos que aparecem em todas as saídas, como o erro da barra final do Code 128.

| Documento | O que precisa ser preservado |
|---|---|
| Etiqueta de 100 × 75 mm | Contorno, alinhamento e extensão de glifos, marca girada, gradiente, recorte, transparência, imagem, Code 128 e QR Code com conteúdo `ABC123` |
| Recibo de 80 mm | Último bloco até 28 mm e margem inferior de 2 mm |
| Recibo sem operações | Margem superior de 5 mm e pelo menos um ponto tipográfico de altura útil |
| Painel de 100 × 100 mm | Altura relativa e cores das barras, posição e área pintada do Tablix, títulos e dados pesquisáveis |

O teste verifica as dimensões vetoriais do SVG e a quantidade de páginas do PDF. Para o texto pesquisável, confere a extração em PDF e o conteúdo textual do SVG. O ZXing decodifica os dois símbolos nas quatro imagens. Uma sequência de barras visível com valor incorreto reprova a verificação.

## Tolerâncias

O papel é medido em milésimos de polegada e o bitmap arredonda para cima. No PDF, o tamanho da folha pode arredondar para um ponto inteiro. O comparador aceita até três pixels na dimensão final da página e verifica as regiões separadamente. O contorno e o recorte admitem dois pixels. Glifos e texto girado admitem cinco, por causa das diferenças de rasterização. A suíte usa Arial no Windows. A margem de cada cor e a área mínima e máxima de tinta estão declaradas no código.

Uma aprovação indica que as referências medidas foram respeitadas. A suíte não garante identidade de cada pixel, equivalência de todas as fontes instaladas ou precisão mecânica da impressora.

## Correções verificadas

- O Code 128 já continha a barra terminal de dois módulos no símbolo de parada. A segunda extensão impedia a leitura de `ABC123` nas quatro saídas.
- A reprodução de páginas gravadas passa a resolver o comprimento do rolo em `RenderedPage.ResolvePageSetup()`. Usa a maior borda inferior acrescida da margem inferior, com mínimo de um ponto abaixo da margem superior. A definição original permanece contínua. O cálculo usa 64 bits e rejeita dimensões fora do intervalo antes da alocação.
- O Viewer, os exportadores PDF, SVG e imagem e a reprodução em Canvas compartilham essa regra. O spooler converte a altura resolvida para centésimos de polegada. O ESC/POS conserva a margem inferior do rolo e mantém o corte do espaço excedente nas folhas fixas.
- A ampliação de imagem no GDI utiliza amostragem no centro do pixel e espelhamento nas bordas para evitar halos claros. Um teste compara os cantos, os lados e o centro de uma imagem uniforme.

## Reprodução no Windows

Use .NET 10, Python 3.14 de 64 bits, Microsoft Edge e Arial. As bibliotecas Python são ferramentas de teste e ficam fora dos pacotes do Omni.Report. Na raiz do projeto, use uma pasta de saída nova para cada comparação.

```powershell
$env:OMNIREPORT_FIDELITY_DIR = Join-Path $PWD ("artifacts/fidelity-" + [guid]::NewGuid())
python -m venv artifacts/fidelity-env
$python = "artifacts/fidelity-env/Scripts/python.exe"
& $python -m pip install --only-binary=:all: -r tools/quality/fidelity-requirements.txt
if ($LASTEXITCODE) { throw "Dependency installation failed." }
dotnet test tests/Rendering/Reporting.Rendering.Gdi.Tests -c Release
if ($LASTEXITCODE) { throw "Rendering tests failed." }
dotnet test tests/Printing/Reporting.Printing.WindowsSpooler.Tests -c Release
if ($LASTEXITCODE) { throw "Virtual printing tests failed." }
& $python -B tools/quality/fidelity.py $env:OMNIREPORT_FIDELITY_DIR
if ($LASTEXITCODE) { throw "Visual comparison failed." }
dotnet test tests/Printing/Reporting.Printing.EscPos.Tests -c Release
```

O [CI do Windows](../.github/workflows/ci.yml) gera as referências durante os testes e executa o comparador. Em caso de falha, consulte o artefato `rendering-fidelity`. A pasta contém o documento vetorial e os PNGs por destino. Ao investigar uma diferença, verifique primeiro a escala, a presença da fonte e a região apontada antes de mudar tolerâncias.

## Validação física separada

O teste do spooler verifica a conversão do papel e os testes de impressão usam a fila virtual Microsoft Print to PDF quando disponível. O teste ESC/POS lê a altura no comando raster sem enviar bytes a uma impressora.

Para homologar um modelo de equipamento, use o papel correspondente, escala de 100% e ajuste automático desativado. Na etiqueta, meça a distância entre os centros dos traços opostos do contorno, 96 × 71 mm. Confirme a leitura dos dois símbolos. No rolo, registre a largura imprimível em pontos, o avanço e a distância até o corte. Registre modelo, driver, resolução e medidas. A largura nominal do rolo pode exceder a área imprimível.

### Exigir as folhas impressas do REPDOC v4

Em uma máquina Windows com Microsoft Print to PDF, use o mesmo diretório das suítes acima e execute a comparação com a verificação obrigatória das três folhas.

```powershell
& $python -B tools/quality/fidelity.py $env:OMNIREPORT_FIDELITY_DIR --require-printed
```

A opção exige os arquivos `Symbols.print.pdf`, `GroupedLabels.print.pdf` e `GroupedCanvas.print.pdf`, cada um com uma página. Em cada folha o teste decodifica os quatro Code 128 e os quatro QR Codes e verifica conteúdo e orientação. Sem a opção, arquivos de impressão ausentes continuam opcionais para máquinas sem fila virtual. A aprovação no dispositivo virtual não homologa o equipamento físico.
