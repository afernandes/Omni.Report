using FluentAssertions;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

/// <summary>A POSITIONAL record used as a nested value — exercises constructor-parameter matching.</summary>
public sealed record ProbeBand(string Label, int Order, Color Tint);
