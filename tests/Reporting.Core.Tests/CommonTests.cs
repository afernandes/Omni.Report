using FluentAssertions;
using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;
using Xunit;

namespace Reporting.Core.Tests;

public class CommonTests
{
    [Fact]
    public void Equatable_array_empty_is_singleton_like()
    {
        EquatableArray<int>.Empty.Count.Should().Be(0);
        var explicitEmpty = new EquatableArray<int>(Array.Empty<int>());
        explicitEmpty.Equals(EquatableArray<int>.Empty).Should().BeTrue();
    }

    /// <summary>
    /// Every way into <see cref="EquatableArray{T}"/> treats "nothing" as an empty array — the
    /// <c>default</c> struct, the two constructors and both implicit conversions. The conversion from
    /// <c>T[]</c> used to be the one exception, throwing <see cref="ArgumentNullException"/>; a property
    /// assigned from a nullable array blew up instead of coming back empty like every sibling path.
    /// </summary>
    [Fact]
    public void Equatable_array_treats_null_as_empty_on_every_path()
    {
        int[]? nullArray = null;
        EquatableArray<int> fromArray = nullArray!;
        fromArray.Count.Should().Be(0, "a null array converts to Empty, not an exception");

        new EquatableArray<int>((IEnumerable<int>)null!).Count.Should().Be(0);
        new EquatableArray<int>(default(System.Collections.Immutable.ImmutableArray<int>)).Count.Should().Be(0);
        default(EquatableArray<int>).Count.Should().Be(0);
    }

    [Fact]
    public void Equatable_array_indexer_and_enumeration()
    {
        var arr = EquatableArray.Create(10, 20, 30);
        arr[1].Should().Be(20);
        arr.Should().HaveCount(3);
        arr.Sum().Should().Be(60);
    }

    [Fact]
    public void Equatable_array_inequality_operator()
    {
        var a = EquatableArray.Create(1, 2);
        var b = EquatableArray.Create(1, 3);
        var aCopy = a;
        (a != b).Should().BeTrue();
        (a != aCopy).Should().BeFalse();
    }

    [Fact]
    public void Equatable_array_from_enumerable()
    {
        var arr = EquatableArray.From(System.Linq.Enumerable.Range(1, 3));
        arr.Should().BeEquivalentTo(new[] { 1, 2, 3 });
    }

    [Fact]
    public void Equatable_dictionary_structural_equality()
    {
        var a = new EquatableDictionary<string, int>(new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 });
        var b = new EquatableDictionary<string, int>(new Dictionary<string, int> { ["b"] = 2, ["a"] = 1 });
        var c = new EquatableDictionary<string, int>(new Dictionary<string, int> { ["a"] = 1 });

        a.Equals(b).Should().BeTrue();
        a.Equals(c).Should().BeFalse();
        a.GetHashCode().Should().Be(b.GetHashCode());
        (a == b).Should().BeTrue();
        (a == c).Should().BeFalse();
    }

    [Fact]
    public void Equatable_dictionary_indexer_and_keys()
    {
        var d = new EquatableDictionary<string, int>(new Dictionary<string, int> { ["x"] = 42 });
        d["x"].Should().Be(42);
        d.ContainsKey("x").Should().BeTrue();
        d.TryGetValue("x", out var v).Should().BeTrue();
        v.Should().Be(42);
        d.Keys.Should().Contain("x");
        d.Values.Should().Contain(42);
        d.Count.Should().Be(1);
    }
}
