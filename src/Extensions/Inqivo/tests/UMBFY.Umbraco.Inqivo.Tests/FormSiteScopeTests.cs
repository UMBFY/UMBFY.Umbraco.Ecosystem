using UMBFY.Umbraco.Inqivo.Security;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class FormSiteScopeTests
{
    [Theory]
    [InlineData(42, "-1,42", true)]
    [InlineData(42, "-1,4,42", false)]
    [InlineData(42, "-1,-20,42", false)]
    [InlineData(42, "-1,420", false)]
    [InlineData(42, null, false)]
    [InlineData(-1, "-1,-1", false)]
    public void OnlyAnExistingTopLevelNodePathIsEligible(int id, string? path, bool expected) =>
        Assert.Equal(expected, FormSiteAccessResolver.IsLiveTopLevel(id, path));

    [Fact]
    public void StartNodesMustCoverTheRoot_NotAnUnrelatedOrDescendantNode()
    {
        Assert.True(FormSiteAccessResolver.HasRootScope(42, [42]));
        Assert.True(FormSiteAccessResolver.HasRootScope(42, [-1]));
        Assert.True(FormSiteAccessResolver.HasRootScope(42, null)); // Native unrestricted scope still requires Browse.
        Assert.False(FormSiteAccessResolver.HasRootScope(42, [420]));
        Assert.False(FormSiteAccessResolver.HasRootScope(42, []));
        Assert.False(FormSiteAccessResolver.HasRootScope(-1, [-1]));
    }
}
