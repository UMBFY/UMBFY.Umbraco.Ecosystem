using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Umbraco17.Tests;

public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.MediaOrder", MediaOrderConstants.PackageId);
        Assert.Contains(MediaOrderSortField.All, field => field == MediaOrderSortField.FileSize);
    }
}
