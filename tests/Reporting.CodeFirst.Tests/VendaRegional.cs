using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed record VendaRegional(string Regiao, string Mes, decimal Total);
