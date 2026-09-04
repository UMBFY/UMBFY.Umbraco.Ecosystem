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
    [InlineData("blocks.heroBlock[0].cta.link", "blocks → heroBlock (0) → cta → link")]
    public void Format_ProducesStableDisplay(string? path, string expected) =>
        Assert.Equal(expected, DependencyPathDisplayFormatter.Format(path));
}
