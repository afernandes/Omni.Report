using FluentAssertions;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Paper;
using Reporting.Parameters;
using Reporting.Styling;
using Xunit;

namespace Reporting.Core.Tests;

public class ParametersAndDataTests
{
    [Fact]
    public void ReportParameter_stores_metadata()
    {
        var p = new ReportParameter("DataInicio", typeof(DateTime), Prompt: "Data inicial");
        p.Name.Should().Be("DataInicio");
        p.ValueType.Should().Be(typeof(DateTime));
        p.Prompt.Should().Be("Data inicial");
        p.AllowMultiple.Should().BeFalse();
        p.Required.Should().BeTrue();
    }

    [Theory]
    [InlineData(VariableScope.Row)]
    [InlineData(VariableScope.Report)]
    [InlineData(VariableScope.Group)]
    public void Variable_scope_is_assignable(VariableScope scope)
    {
        var v = new ReportVariable("Acc", "Sum(Fields.X)", scope);
        v.Scope.Should().Be(scope);
        v.Expression.Should().Be("Sum(Fields.X)");
    }

    [Fact]
    public void Aggregate_scope_enum_has_expected_members()
    {
        Enum.GetNames<Reporting.Aggregates.AggregateScope>()
            .Should().Contain(["Report", "Page", "Group", "Running"]);
    }
}
