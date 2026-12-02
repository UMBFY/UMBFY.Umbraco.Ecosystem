using UMBFY.Umbraco.ContentStudio.Authorization;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentAccessScopeTests
{
    [Fact]
    public void RootStartNode_IsUnrestricted()
    {
        Assert.Same(ContentAccessScope.All, ContentAccessScope.FromStartNodePaths(["-1", "-1,1050"]));
    }

    [Fact]
    public void NoStartNodes_SeeNothing()
    {
        ContentAccessScope scope = ContentAccessScope.FromStartNodePaths([]);
        Assert.True(scope.IsEmpty);
        Assert.False(scope.Contains("-1,1050"));
    }

    [Fact]
    public void StartNodes_CoverSubtreeOnly_AndNestedStartNodesCollapse()
    {
        ContentAccessScope scope = ContentAccessScope.FromStartNodePaths(["-1,1050", "-1,1050,1060", "-1,2000"]);

        Assert.Equal(["-1,1050", "-1,2000"], scope.StartNodePaths);
        Assert.True(scope.Contains("-1,1050"));
        Assert.True(scope.Contains("-1,1050,1060"));
        Assert.True(scope.Contains("-1,2000,2001"));
        Assert.False(scope.Contains("-1,3000"));
        Assert.False(scope.Contains("-1,-20,1"));
    }
}
