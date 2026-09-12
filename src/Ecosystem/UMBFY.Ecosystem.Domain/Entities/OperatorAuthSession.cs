namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class OperatorAuthSession
{
    public Guid Id { get; set; }

    public Guid OperatorId { get; set; }

    public required string RefreshTokenHash { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public DateTimeOffset? RevokedUtc { get; set; }

    public string? CreatedIp { get; set; }

    public string? UserAgent { get; set; }

    public UmbfyOperator? Operator { get; set; }

    public bool IsActive => RevokedUtc is null && ExpiresUtc > DateTimeOffset.UtcNow;
}
