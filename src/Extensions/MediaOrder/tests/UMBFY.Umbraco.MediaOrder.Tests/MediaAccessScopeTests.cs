using NPoco;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Persistence;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

/// <summary>
/// Finalization: queries and figures are limited in SQL to the user's media start nodes, the recycle bin is never
/// shown, and "include subfolders" means the folder's subtree, not the whole library.
/// </summary>
public sealed class MediaAccessScopeTests
{
    [Fact]
    public void RootStartNode_IsUnrestricted()
    {
        Assert.Same(MediaAccessScope.All, MediaAccessScope.FromStartNodePaths(["-1", "-1,1050"]));
        Assert.True(MediaAccessScope.All.Contains("-1,1050,1060"));
    }

    [Fact]
    public void NoStartNodes_SeeNothing()
    {
        MediaAccessScope scope = MediaAccessScope.FromStartNodePaths([]);
        Assert.True(scope.IsEmpty);
        Assert.False(scope.Contains("-1,1050"));
    }

    [Fact]
    public void StartNodes_CoverTheirSubtreeOnly_AndNestedStartNodesCollapse()
    {
        MediaAccessScope scope = MediaAccessScope.FromStartNodePaths(["-1,1050", "-1,1050,1060", "-1,2000"]);

        Assert.Equal(["-1,1050", "-1,2000"], scope.StartNodePaths);
        Assert.True(scope.Contains("-1,1050"));
        Assert.True(scope.Contains("-1,1050,1060,1075"));
        Assert.False(scope.Contains("-1,10500")); // a sibling whose id merely starts with the same digits
        Assert.False(scope.Contains("-1,3000"));
    }

    [Theory]
    [InlineData("-1,-21")]
    [InlineData("-1,-21,1050")]
    public void RecycleBin_IsNeverInScope(string path)
    {
        Assert.True(MediaAccessScope.IsTrashed(path));
        Assert.False(MediaAccessScope.All.Contains(path));
    }

    [Fact]
    public void ScopeSql_ExcludesTrashAndFolders_AndLimitsToStartNodes()
    {
        Sql sql = NPocoMediaMetadataStore.ScopeWhere(MediaAccessScope.FromStartNodePaths(["-1,1050"]));
        string text = sql.SQL;

        Assert.Contains("path NOT LIKE", text, StringComparison.Ordinal);
        Assert.Contains("isFolder", text, StringComparison.Ordinal);
        Assert.Contains("path = @", text, StringComparison.Ordinal);
        Assert.Contains("-1,-21,%", sql.Arguments);
        Assert.Contains("-1,1050", sql.Arguments);
        Assert.Contains("-1,1050,%", sql.Arguments);
    }

    [Fact]
    public void ScopeSql_ForNoAccess_MatchesNothing() =>
        Assert.Contains("1=0", NPocoMediaMetadataStore.ScopeWhere(MediaAccessScope.None).SQL, StringComparison.Ordinal);

    [Fact]
    public void ScopeSql_ForRootAccess_HasNoStartNodeClause()
    {
        Sql sql = NPocoMediaMetadataStore.ScopeWhere(MediaAccessScope.All);
        Assert.DoesNotContain("path = @", sql.SQL, StringComparison.Ordinal);
        Assert.DoesNotContain("1=0", sql.SQL, StringComparison.Ordinal);
    }

    [Fact]
    public void Descendants_UseThePathPrefix_NotTheWholeLibrary()
    {
        Guid folder = Guid.NewGuid();
        Sql sql = NPocoMediaMetadataStore.BuildWhere(new MediaMetadataQuery
        {
            Scope = MediaAccessScope.All,
            ParentKey = folder,
            IncludeDescendants = true,
            DescendantOfPath = "-1,1050",
        });

        Assert.Contains("path LIKE @", sql.SQL, StringComparison.Ordinal);
        Assert.Contains("-1,1050,%", sql.Arguments);
        Assert.DoesNotContain("parentKey", sql.SQL, StringComparison.Ordinal);
    }

    [Fact]
    public void Descendants_OfAnUnknownFolder_ReturnNothing()
    {
        Sql sql = NPocoMediaMetadataStore.BuildWhere(new MediaMetadataQuery
        {
            Scope = MediaAccessScope.All,
            ParentKey = Guid.NewGuid(),
            IncludeDescendants = true,
        });

        Assert.Contains("1=0", sql.SQL, StringComparison.Ordinal);
    }

    [Fact]
    public void Query_DefaultsToNoAccess_SoAnUnscopedCallerSeesNothing() =>
        Assert.True(new MediaMetadataQuery().Scope.IsEmpty);
}

public sealed class MediaOrderByTests
{
    [Theory]
    [InlineData("name", "asc")]
    [InlineData("createDate", "desc")]
    [InlineData("umbracoBytes", "asc")]
    [InlineData("resolution", "desc")]
    [InlineData("unknown", "desc")]
    public void OrderBy_NeverListsAColumnTwice(string field, string direction)
    {
        string sql = UMBFY.Umbraco.MediaOrder.Persistence.NPocoMediaMetadataStore.BuildOrderBy(field, direction).SQL;
        string[] columns = sql.Replace("ORDER BY", string.Empty)
            .Split(',')
            .Select(c => c.Trim().Split(' ')[0])
            .ToArray();
        Assert.Equal(columns.Length, columns.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.EndsWith("mediaKey ASC", sql.Trim());
    }
}
