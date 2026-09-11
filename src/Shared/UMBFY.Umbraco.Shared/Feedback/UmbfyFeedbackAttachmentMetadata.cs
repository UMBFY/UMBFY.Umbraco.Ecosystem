namespace UMBFY.Umbraco.Shared.Feedback;

/// <summary>Metadata for a locally stored feedback attachment (no binary payload).</summary>
public sealed class UmbfyFeedbackAttachmentMetadata
{
    public required string Id { get; init; }

    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public long SizeBytes { get; init; }

    /// <summary>Path relative to the Hub data root (attachments/{submissionId}/...).</summary>
    public required string StoredPath { get; init; }
}
