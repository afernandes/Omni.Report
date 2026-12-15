using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed record VendaUF(string Regiao, string Estado, string Cidade, string Mes, decimal Total);
