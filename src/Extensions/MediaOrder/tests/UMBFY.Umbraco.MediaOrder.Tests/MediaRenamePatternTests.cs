using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Services;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaRenamePatternTests
{
    [Fact]
    public void BuildName_Product_UsesPaddedNumber()
    {
        string name = MediaBulkOperationService.BuildName(
            MediaRenamePattern.Product,
            "ignored",
            number: 7,
            padding: 3,
            campaignDate: new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal("product-007", name);
    }

    [Fact]
    public void BuildName_Campaign_IncludesDateAndNumber()
    {
        string name = MediaBulkOperationService.BuildName(
            MediaRenamePattern.Campaign,
            "ignored",
            number: 12,
            padding: 2,
            campaignDate: new DateTime(2026, 11, 8, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal("campaign-20261108-12", name);
    }

    [Fact]
    public void BuildName_OriginalNameNumber_SanitizesBlankToMedia()
    {
        string name = MediaBulkOperationService.BuildName(
            MediaRenamePattern.OriginalNameNumber,
            "   ",
            number: 1,
            padding: 3,
            campaignDate: DateTime.UtcNow.Date);

        Assert.Equal("media-001", name);
    }

    [Fact]
    public void BuildName_OriginalNameNumber_KeepsTrimmedOriginal()
    {
        string name = MediaBulkOperationService.BuildName(
            MediaRenamePattern.OriginalNameNumber,
            "  Hero Shot  ",
            number: 2,
            padding: 1,
            campaignDate: DateTime.UtcNow.Date);

        Assert.Equal("Hero Shot-2", name);
    }

    [Theory]
    [InlineData("", "media")]
    [InlineData("  ", "media")]
    [InlineData("logo", "logo")]
    [InlineData("  banner  ", "banner")]
    public void SanitizeOriginal_HandlesBlankAndTrim(string input, string expected)
    {
        Assert.Equal(expected, MediaBulkOperationService.SanitizeOriginal(input));
    }
}
