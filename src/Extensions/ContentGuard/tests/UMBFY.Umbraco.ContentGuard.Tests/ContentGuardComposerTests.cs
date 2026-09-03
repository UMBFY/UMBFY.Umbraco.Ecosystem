using UMBFY.Umbraco.ContentGuard.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests;

public sealed class ContentGuardComposerTests
{
    [Fact]
    public void Composer_IsSealed()
    {
        Assert.True(typeof(ContentGuardComposer).IsSealed);
    }

    [Fact]
    public void Composer_ImplementsIComposer()
    {
        Assert.Contains(typeof(IComposer), typeof(ContentGuardComposer).GetInterfaces());
    }
}
