using System.Text;
using System.Text.Json;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Elements;
using Reporting.Output.Csv;
using Reporting.Output.Html;
using Reporting.Output.Json;
using Reporting.Output.Markdown;
using Reporting.Output;
using Reporting.Output.Svg;
using Xunit;

namespace Reporting.Output.Tests;

public sealed record ChartRow(string Mes, decimal Total);
