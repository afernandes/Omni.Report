using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Layout.Tests;

public sealed record Venda(string Cliente, string Produto, decimal Total);
