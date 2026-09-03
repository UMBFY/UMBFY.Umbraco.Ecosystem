using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

public sealed class DependencyPathTests
{
    [Fact]
    public void Empty_HasNoSegments()
    {
        Assert.Empty(DependencyPath.Empty.Segments);
    }

    [Fact]
    public void Append_AddsSegment()
    {
        var path = DependencyPath.Empty.Append("blocks");
        Assert.Single(path.Segments);
        Assert.Equal("blocks", path.Segments[0].Alias);
    }

    [Fact]
    public void ToString_JoinsWithDots()
    {
        var path = DependencyPath.Empty
            .Append("blocks")
            .Append(new DependencyPathSegment("hero", index: 0))
            .Append("cta");

        Assert.Equal("blocks.hero[0].cta", path.ToString());
    }

    [Fact]
    public void Equality_WorksCorrectly()
    {
        var a = DependencyPath.Empty.Append("x").Append("y");
        var b = DependencyPath.Empty.Append("x").Append("y");
        var c = DependencyPath.Empty.Append("x").Append("z");

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Append_IsImmutable()
    {
        var original = DependencyPath.Empty.Append("a");
        var extended = original.Append("b");

        Assert.Single(original.Segments);
        Assert.Equal(2, extended.Segments.Length);
    }
}
