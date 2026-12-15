using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed record ProdutoRow(string Cod, string Nome, decimal Preco);
