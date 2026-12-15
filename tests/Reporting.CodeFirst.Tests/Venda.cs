using FluentAssertions;
using Reporting;
using Reporting.Bands;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Layout.Primitives;
using Reporting.Styling;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed record Venda(string Cliente, decimal Total);
