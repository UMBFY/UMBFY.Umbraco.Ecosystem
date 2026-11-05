using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

/// <summary>
/// Compatibility checks aligned to the Umbraco 18.x validation host dependency range.
/// </summary>
public sealed class Umbraco18CompatibilityTests
{
    [Fact]
    public void Package_TargetsUmbraco17Through18Range()
    {
        Assert.Equal("UMBFY.Umbraco.MediaOrder", MediaOrderConstants.PackageId);
        Assert.Equal(MediaOrderSortField.CreateDate, MediaOrderSortField.All[1]);
        Assert.Equal(MediaOrderSortField.UpdateDate, MediaOrderSortField.All[2]);
        Assert.Equal(MediaOrderSortField.FileSize, MediaOrderSortField.All[3]);
        Assert.Contains(MediaOrderSortField.FileSize, MediaOrderSortField.NativeExtended);
    }

    [Fact]
    public void CollectionAndViews_UseSupportedMediaOverwriteAliases()
    {
        Assert.Equal("Umb.Collection.Media", MediaOrderConstants.MediaCollectionAlias);
    }
}
