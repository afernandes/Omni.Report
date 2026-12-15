using System.Text;
using System.Xml.Linq;
using FluentAssertions;
using Reporting.CodeFirst;
using Reporting.Output.Xml;
using Xunit;

namespace Reporting.Output.Tests;

public sealed record XLinha(string Nome, string Valor);
