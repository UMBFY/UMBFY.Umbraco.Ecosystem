using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

public sealed class DependencyPathDisplayFormatterTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("cta", "cta")]
    [InlineData("hero.cta.link", "hero → cta → link")]
    public void Format_BasicPaths(string? path, string expected) =>
        Assert.Equal(expected, DependencyPathDisplayFormatter.Format(path));

    [Fact]
    public void SingleLink_DoesNotShowItemZero()
    {
        var display = DependencyPathDisplayFormatter.Format(
            "link.item[0]",
            propertyAlias: "link",
            includeCollectionOrdinals: false);

        Assert.Equal(string.Empty, display);
        Assert.DoesNotContain("item", display, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("(0)", display, StringComparison.Ordinal);
    }

    [Fact]
    public void MultiLink_ShowsFriendlyOrdinals()
    {
        Assert.Equal(
            "Link 1",
            DependencyPathDisplayFormatter.Format("link.item[0]", "link", includeCollectionOrdinals: true));
        Assert.Equal(
            "Link 2",
            DependencyPathDisplayFormatter.Format("link.item[1]", "link", includeCollectionOrdinals: true));
    }

    [Fact]
    public void LegacyFormat_NeverEmitsRawItemZeroParentheses()
    {
        var display = DependencyPathDisplayFormatter.Format("link.item[0]");
        Assert.DoesNotContain("item (0)", display, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("(0)", display, StringComparison.Ordinal);
    }

    [Fact]
    public void NestedBlock_UsesOneBasedOrdinal()
    {
        Assert.Equal(
            "heroBlock 1 → cta → link",
            DependencyPathDisplayFormatter.Format("blocks.heroBlock[0].cta.link", "blocks", false));
    }

    [Fact]
    public void IsMultiValueCollection_DetectsSiblingIndices()
    {
        Assert.False(DependencyPathDisplayFormatter.IsMultiValueCollection(["link.item[0]"]));
        Assert.True(DependencyPathDisplayFormatter.IsMultiValueCollection(
            ["link.item[0]", "link.item[1]"]));
    }
}
