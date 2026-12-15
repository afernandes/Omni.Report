using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Layout;
using Reporting.Layout.Primitives;
using Xunit;

namespace Reporting.CodeFirst.Tests;

public sealed record MatrixCell(string Cli, string Prod, decimal Val);
