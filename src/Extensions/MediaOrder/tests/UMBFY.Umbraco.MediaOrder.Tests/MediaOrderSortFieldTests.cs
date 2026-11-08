using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaOrderSortFieldTests
{
    [Theory]
    [InlineData(MediaOrderSortField.Name)]
    [InlineData(MediaOrderSortField.CreateDate)]
    [InlineData(MediaOrderSortField.UpdateDate)]
    [InlineData(MediaOrderSortField.FileSize)]
    [InlineData(MediaOrderSortField.Width)]
    [InlineData(MediaOrderSortField.Height)]
    [InlineData(MediaOrderSortField.Resolution)]
    [InlineData(MediaOrderSortField.Extension)]
    [InlineData(MediaOrderSortField.MediaType)]
    [InlineData(MediaOrderSortField.Manual)]
    public void IsAllowed_AcceptsWhitelistedFields(string field)
    {
        Assert.True(MediaOrderSortField.IsAllowed(field));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("notAField")]
    [InlineData("CreateDate")]
    public void IsAllowed_RejectsUnknownOrWrongCase(string? field)
    {
        Assert.False(MediaOrderSortField.IsAllowed(field));
    }

    [Theory]
    [InlineData(MediaOrderSortField.Name)]
    [InlineData(MediaOrderSortField.CreateDate)]
    [InlineData(MediaOrderSortField.UpdateDate)]
    [InlineData(MediaOrderSortField.FileSize)]
    [InlineData("UMBRACOBYTES")]
    public void IsNativeExtended_AcceptsNativeFields(string field)
    {
        Assert.True(MediaOrderSortField.IsNativeExtended(field));
    }

    [Theory]
    [InlineData(MediaOrderSortField.Width)]
    [InlineData(MediaOrderSortField.Manual)]
    [InlineData("")]
    [InlineData(null)]
    public void IsNativeExtended_RejectsIndexOnlyOrEmpty(string? field)
    {
        Assert.False(MediaOrderSortField.IsNativeExtended(field));
    }

    [Theory]
    [InlineData(MediaOrderSortField.Width)]
    [InlineData(MediaOrderSortField.Height)]
    [InlineData(MediaOrderSortField.Resolution)]
    [InlineData(MediaOrderSortField.Extension)]
    [InlineData(MediaOrderSortField.MediaType)]
    [InlineData(MediaOrderSortField.Manual)]
    [InlineData("RESOLUTION")]
    public void IsIndexBacked_AcceptsIndexFields(string field)
    {
        Assert.True(MediaOrderSortField.IsIndexBacked(field));
    }

    [Theory]
    [InlineData(MediaOrderSortField.Name)]
    [InlineData(MediaOrderSortField.FileSize)]
    [InlineData("")]
    [InlineData(null)]
    public void IsIndexBacked_RejectsNativeOrEmpty(string? field)
    {
        Assert.False(MediaOrderSortField.IsIndexBacked(field));
    }

    [Fact]
    public void All_ContainsNativeAndIndexSetsWithoutOverlap()
    {
        Assert.Equal(
            MediaOrderSortField.NativeExtended.Concat(MediaOrderSortField.IndexBacked).ToArray(),
            MediaOrderSortField.All.ToArray());

        Assert.Empty(MediaOrderSortField.NativeExtended.Intersect(MediaOrderSortField.IndexBacked, StringComparer.OrdinalIgnoreCase));
    }
}
