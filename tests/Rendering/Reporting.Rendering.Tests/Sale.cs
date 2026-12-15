using FluentAssertions;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Layout;
using Reporting.Paper;
using Reporting.Rendering.Skia;
using Reporting.Styling;
using Xunit;

namespace Reporting.Rendering.Tests;

public sealed record Sale(string Customer, string Product, decimal Total);
