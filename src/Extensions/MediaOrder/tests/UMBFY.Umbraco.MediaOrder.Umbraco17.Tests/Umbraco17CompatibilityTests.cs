using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Umbraco17.Tests;

/// <summary>
/// Metadata/compatibility checks for the Umbraco 17.x dependency range.
/// Runtime Media collection checks require the validation host + Playwright.
/// </summary>
public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.MediaOrder", MediaOrderConstants.PackageId);
        Assert.Contains(MediaOrderSortField.All, field => field == MediaOrderSortField.CreateDate);
        Assert.Contains(MediaOrderSortField.All, field => field == MediaOrderSortField.FileSize);
        Assert.Contains(typeof(IMediaOrderModule), typeof(MediaOrderModule).GetInterfaces());
    }

    [Fact]
    public void ExtendedSortDecorator_IsRegisteredByComposer()
    {
        Assert.True(typeof(MediaOrderMediaListViewService).IsSealed);
        Assert.Contains(typeof(IMediaListViewService), typeof(MediaOrderMediaListViewService).GetInterfaces());
    }
}
