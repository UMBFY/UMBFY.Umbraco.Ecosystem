namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class Rating
{
    public Guid Id { get; set; }

    public Guid InstallationId { get; set; }

    public Guid? OrganizationId { get; set; }

    public required string PackageId { get; set; }

    public required string UserKeyHash { get; set; }

    public int Score { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public Installation? Installation { get; set; }

    public static void ValidateScore(int score)
    {
        if (score is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(score), "Rating score must be between 1 and 5.");
        }
    }

    public void SetScore(int score, DateTimeOffset utcNow)
    {
        ValidateScore(score);
        Score = score;
        UpdatedUtc = utcNow;
    }
}
