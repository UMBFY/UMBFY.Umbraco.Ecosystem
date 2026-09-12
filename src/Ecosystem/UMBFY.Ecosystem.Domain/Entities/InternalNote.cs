namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Staff-only note. Never exposed through Customer Portal.</summary>
public sealed class InternalNote
{
    public Guid Id { get; set; }

    public required string TargetType { get; set; }

    public required string TargetId { get; set; }

    public Guid AuthorOperatorId { get; set; }

    public required string AuthorEmail { get; set; }

    public required string Body { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }
}
