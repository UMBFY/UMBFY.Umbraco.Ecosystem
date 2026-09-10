using Umbraco.Cms.Core;
using UMBFY.Umbraco.MediaOrder.Services;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaFileSizeSortTests
{
    [Theory]
    [InlineData("900", 900L)]
    [InlineData("921600", 921600L)]
    [InlineData("2097152", 2097152L)]
    [InlineData("10485760", 10485760L)]
    public void ParseBytes_ParsesRawUmbracoByteStrings(string value, long expected)
    {
        Assert.Equal(expected, MediaFileSizeSort.ParseBytes(value));
    }

    [Fact]
    public void CompareBytes_Ascending_UsesNumericOrdering_NotLexicographicOrdering()
    {
        long nineThousand = 9_000;
        long oneHundredThousand = 100_000;

        Assert.True(MediaFileSizeSort.CompareBytes(nineThousand, oneHundredThousand, Direction.Ascending) < 0);
        Assert.True(MediaFileSizeSort.CompareBytes(oneHundredThousand, nineThousand, Direction.Ascending) > 0);
    }

    [Fact]
    public void CompareBytes_Descending_ReversesNumericOrdering()
    {
        long nineThousand = 9_000;
        long oneHundredThousand = 100_000;

        Assert.True(MediaFileSizeSort.CompareBytes(oneHundredThousand, nineThousand, Direction.Descending) < 0);
        Assert.True(MediaFileSizeSort.CompareBytes(nineThousand, oneHundredThousand, Direction.Descending) > 0);
    }

    [Fact]
    public void CompareBytes_KeepsFoldersBeforeFiles_InBothDirections()
    {
        Assert.True(MediaFileSizeSort.CompareBytes(null, 1_024, Direction.Ascending) < 0);
        Assert.True(MediaFileSizeSort.CompareBytes(null, 1_024, Direction.Descending) < 0);
        Assert.True(MediaFileSizeSort.CompareBytes(1_024, null, Direction.Ascending) > 0);
        Assert.True(MediaFileSizeSort.CompareBytes(1_024, null, Direction.Descending) > 0);
    }
}
