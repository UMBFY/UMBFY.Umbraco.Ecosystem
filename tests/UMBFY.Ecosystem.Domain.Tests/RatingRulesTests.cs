using UMBFY.Ecosystem.Domain.Entities;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class RatingRulesTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Score_Outside_1_To_5_Is_Rejected(int score)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Rating.ValidateScore(score));
    }

    [Fact]
    public void SetScore_Updates_Value()
    {
        var rating = new Rating
        {
            Id = Guid.NewGuid(),
            InstallationId = Guid.NewGuid(),
            PackageId = "UMBFY.Umbraco.Hub",
            UserKeyHash = "abc",
            Score = 3,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };

        rating.SetScore(5, DateTimeOffset.UtcNow);
        Assert.Equal(5, rating.Score);
    }
}
