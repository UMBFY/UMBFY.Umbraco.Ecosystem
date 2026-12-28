using System.Reflection;
using NPoco;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaOrderMigrationPlanTests
{
    [Fact]
    public void MigrationPlan_IsPackageScoped_WithV2FinalState()
    {
        var plan = new MediaOrderPackageMigrationPlan();
        Assert.Equal(MediaOrderConstants.PackageId, plan.PackageId);
        Assert.Equal("media-order-v2-path-scope-import", plan.FinalState);
    }

    [Fact]
    public void MigrationStep_UsesIdempotentTableCreatePattern()
    {
        string source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/Persistence/MediaOrderPackageMigrationPlan.cs"));

        Assert.Contains("TableExists(MediaOrderPersistenceConstants.MetadataTableName)", source, StringComparison.Ordinal);
        Assert.Contains("TableExists(MediaOrderPersistenceConstants.FavoriteTableName)", source, StringComparison.Ordinal);
        Assert.Contains("TableExists(MediaOrderPersistenceConstants.SavedSearchTableName)", source, StringComparison.Ordinal);
        Assert.Contains("TableExists(MediaOrderPersistenceConstants.FolderPreferenceTableName)", source, StringComparison.Ordinal);
        Assert.Contains("TableExists(MediaOrderPersistenceConstants.OperationTableName)", source, StringComparison.Ordinal);
        Assert.Contains("TableExists(MediaOrderPersistenceConstants.OperationItemTableName)", source, StringComparison.Ordinal);
        Assert.Contains("TableExists(MediaOrderPersistenceConstants.MetaTableName)", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<MediaMetadataIndexDto>()", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<MediaFavoriteDto>()", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<MediaSavedSearchDto>()", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<MediaFolderPreferenceDto>()", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<MediaOperationDto>()", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<MediaOperationItemDto>()", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<MediaOrderMetaDto>()", source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(typeof(MediaMetadataIndexDto), MediaOrderPersistenceConstants.MetadataTableName)]
    [InlineData(typeof(MediaFavoriteDto), MediaOrderPersistenceConstants.FavoriteTableName)]
    [InlineData(typeof(MediaSavedSearchDto), MediaOrderPersistenceConstants.SavedSearchTableName)]
    [InlineData(typeof(MediaFolderPreferenceDto), MediaOrderPersistenceConstants.FolderPreferenceTableName)]
    [InlineData(typeof(MediaOperationDto), MediaOrderPersistenceConstants.OperationTableName)]
    [InlineData(typeof(MediaOperationItemDto), MediaOrderPersistenceConstants.OperationItemTableName)]
    [InlineData(typeof(MediaOrderMetaDto), MediaOrderPersistenceConstants.MetaTableName)]
    public void SealedDtos_HaveTableNameAttributes(Type dtoType, string expectedTableName)
    {
        Assert.True(dtoType.IsSealed);
        TableNameAttribute? attribute = dtoType.GetCustomAttribute<TableNameAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal(expectedTableName, attribute!.Value);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }
}
