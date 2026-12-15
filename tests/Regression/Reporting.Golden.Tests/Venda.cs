using System.Globalization;
using Reporting.CodeFirst;
using Reporting.Styling;

namespace Reporting.Golden.Tests;

internal sealed record Venda(string Produto, string Regiao, int Quantidade, decimal Valor);
