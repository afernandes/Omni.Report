using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Expressions;
using Reporting.Expressions.Roslyn;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.Expressions.Roslyn.Tests;

public sealed record Venda(decimal total);
