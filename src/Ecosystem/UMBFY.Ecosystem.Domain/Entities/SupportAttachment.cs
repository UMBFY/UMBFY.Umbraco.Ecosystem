namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class SupportAttachment
{
    public Guid Id { get; set; }

    public Guid SubmissionId { get; set; }

    public required string StorageKey { get; set; }

    public required string OriginalFileName { get; set; }

    public required string ContentType { get; set; }

    public long SizeBytes { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public SupportSubmission? Submission { get; set; }
}
