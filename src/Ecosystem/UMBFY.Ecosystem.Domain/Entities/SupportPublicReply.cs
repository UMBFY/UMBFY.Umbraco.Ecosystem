namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Customer-visible support reply. Unlike <see cref="InternalNote"/>, these may trigger notifications.</summary>
public sealed class SupportPublicReply
{
    public Guid Id { get; set; }

    public Guid SupportSubmissionId { get; set; }

    public required string Body { get; set; }

    public Guid? AuthorOperatorId { get; set; }

    public string? AuthorOperatorEmail { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }
}
