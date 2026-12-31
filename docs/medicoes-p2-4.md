# P2.4 · Reprodução das medições exploratórias

Este roteiro conserva a análise inicial. Para a matriz oficial com concorrência e leituras de disco, consulte a [P2.4A](desempenho-cache-documentos.md).

Consulte as [condições e a interpretação](plano-p2-4-cache-documentos.md). Use dois diretórios vazios fora do repositório. Execute apenas com os dados sintéticos do roteiro. Os arquivos locais sales.repdoc e catalog.sqlite são descartáveis. Para repetir o teste SQLite use um novo diretório. Execute separadamente para reduzir a interferência entre as cargas.

## REPDOC v4

Crie um projeto de console .NET 10 com o arquivo Measure.csproj abaixo. Ajuste o caminho para o checkout do OmniReport. Salve o segundo bloco como Program.cs e execute `dotnet run -c Release` na pasta desse projeto.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../OmniReport/src/Reporting.CodeFirst/Reporting.CodeFirst.csproj" />
  </ItemGroup>
</Project>
```

```csharp
using Reporting.CodeFirst;
using Reporting.Globalization;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using System.Diagnostics;
using System.Globalization;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
foreach (int count in new[] { 2000, 10000, 100000, 1000000 })
{
    for (int pass = 1; pass <= 3; pass++)
    {
        var report = ReportBuilder.Create("Sales").Language("en-US")
            .DataSource("Sales", Enumerable.Range(1, count).Select(id => new { Id = id })).DetailDataSet("Sales")
            .Message("line", "Line {0}").Translate("pt-BR", "line", "Line {0}", "Item {0}")
            .Detail(b => b.Height(6).Text("Tr('line', Fields.Id)").Id("row").Bounds(0, 0, 100, 6))
            .Build().WithLanguage(new ReportLanguage("pt-BR"));
        var limits = new RepDocLimits { MaxPages = 30000, MaxMetadataBytes = 32 << 20, MaxExpandedBytes = 1500 << 20, MaxBytes = 512 << 20 };
        var sw = Stopwatch.StartNew();
        using var doc = await report.PrepareAsync(options: new PreparedReportOptions { MaxStorageBytes = 1500L << 20 });
        double prepare = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        RenderedReportFile.SavePackage(doc, "sales.repdoc", limits);
        double save = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        using var src = RenderedReportFile.OpenPackage("sales.repdoc", limits);
        double open = sw.Elapsed.TotalMilliseconds;
        var first = src.GetPage(0);
        double hit = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        var last = src.GetPage(src.PageCount - 1);
        double tail = sw.Elapsed.TotalMilliseconds;
        if (src.PageCount != doc.PageCount || first.Primitives.OfType<DrawTextPrimitive>().First().Text != "Item 1" || last.Primitives.OfType<DrawTextPrimitive>().Last().Text != $"Item {count}") throw new InvalidDataException();
        sw.Restart();
        int n = 0;
        using (var pages = src.OpenPages())
            foreach (var page in pages)
                foreach (var line in page.Primitives.OfType<DrawTextPrimitive>())
                    if (line.Text != $"Item {++n}") throw new InvalidDataException();
        if (n != count) throw new InvalidDataException();
        Console.WriteLine($"{count} {pass} {src.PageCount} {prepare:F2} {save:F2} {open:F2} {hit:F2} {tail:F2} {sw.Elapsed.TotalMilliseconds:F2} {new FileInfo("sales.repdoc").Length} {src.ExpandedBytes}");
    }
}
```

### Resultados brutos

Linhas, passagem, páginas, preparação, gravação, abertura, abertura com primeira página, última página, leitura com conferência, bytes do arquivo e bytes expandidos. Os tempos estão em milissegundos.

```text
2000 1 46 1302.60 267.10 25.36 32.72 1.64 162.73 53378 1178052
2000 2 46 200.79 229.42 14.71 17.71 1.39 118.85 53378 1178052
2000 3 46 177.86 152.82 17.70 20.05 0.90 131.98 53378 1178052
10000 1 228 858.71 673.89 22.28 25.12 1.65 504.96 263346 5897337
10000 2 228 676.24 551.94 15.90 17.07 0.35 251.70 263346 5897337
10000 3 228 455.32 175.55 15.34 15.78 0.13 97.04 263346 5897337
100000 1 2273 1369.83 2024.88 27.37 28.16 0.61 1205.67 2626832 59170275
100000 2 2273 1374.55 1908.64 18.98 19.38 0.24 935.97 2626832 59170275
100000 3 2273 1086.97 1627.83 18.86 19.30 0.30 898.81 2626832 59170275
1000000 1 22728 10153.78 17260.42 126.29 126.70 0.12 10251.01 26290930 593721801
1000000 2 22728 10678.29 20197.17 117.13 117.72 0.20 11643.70 26290930 593721801
1000000 3 22728 15076.22 23252.29 137.87 138.81 0.33 16048.85 26290930 593721801
```

## Catálogo SQLite

Salve como test.py e execute `python test.py` com Python 3 e o módulo sqlite3. O programa imprime a versão, o tamanho do arquivo em bytes, os planos das consultas e a mediana em microssegundos.

```python
import sqlite3, statistics, time, os
db = sqlite3.connect('catalog.sqlite')
print(sqlite3.sqlite_version)
db.execute('CREATE TABLE entries (scope INTEGER, cache_key BLOB, expires INTEGER, size INTEGER)')
db.executemany('INSERT INTO entries VALUES (?,?,?,?)', ((i%100, i.to_bytes(32, 'little'), (i*7919)%100000, 1024) for i in range(100000)))
db.commit()
queries = [('exact','SELECT size FROM entries WHERE scope=? AND cache_key=?',(99,(99999).to_bytes(32,'little'))),
           ('purge','SELECT rowid FROM entries WHERE expires<=? ORDER BY expires LIMIT 100',(5000,))]
for mode in ['scan','indexed']:
    if mode=='indexed':
        db.execute('CREATE UNIQUE INDEX identity_idx ON entries(scope,cache_key)')
        db.execute('CREATE INDEX expiry_idx ON entries(expires)')
        db.commit()
    print(mode,os.stat('catalog.sqlite').st_size)
    for name,query,args in queries:
        print(db.execute('EXPLAIN QUERY PLAN '+query,args).fetchall())
        expected=db.execute(query,args).fetchall()
        times=[]
        for i in range(101):
            start=time.perf_counter_ns()
            rows=db.execute(query,args).fetchall()
            times.append(time.perf_counter_ns()-start)
            assert rows==expected and len(rows)==(1 if name=='exact' else 100)
        print(name,statistics.median(times)/1000)
db.close()
```
