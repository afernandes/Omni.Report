using System.Xml;
using System.Xml.Schema;
using FluentAssertions;
using Reporting;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Parameters;
using Reporting.Serialization;
using Reporting.Styling;
using Xunit;

namespace Reporting.Serialization.Tests;

internal static class RandomExtensions
{
    public static bool NextBool(this Random r) => r.Next(2) == 0;
}
