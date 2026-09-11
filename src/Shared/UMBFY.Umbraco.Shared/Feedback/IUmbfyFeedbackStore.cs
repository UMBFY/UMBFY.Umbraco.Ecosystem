namespace UMBFY.Umbraco.Shared.Feedback;

/// <summary>Durable local store for Hub feedback submissions.</summary>
public interface IUmbfyFeedbackStore
{
    Task AddAsync(UmbfyFeedbackSubmission submission, CancellationToken cancellationToken = default);

    Task<UmbfyFeedbackSubmission?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UmbfyFeedbackSubmission>> ListAsync(
        int skip,
        int take,
        string? packageId = null,
        UmbfyFeedbackType? type = null,
        string? localUserKey = null,
        CancellationToken cancellationToken = default);

    Task UpdateStatusAsync(Guid id, UmbfyFeedbackStatus status, CancellationToken cancellationToken = default);

    Task UpdateAsync(UmbfyFeedbackSubmission submission, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UmbfyFeedbackSubmission>> ListPendingSyncAsync(
        DateTimeOffset utcNow,
        int take,
        CancellationToken cancellationToken = default);

    Task ReplaceAttachmentsAsync(
        Guid id,
        IReadOnlyList<UmbfyFeedbackAttachmentMetadata> attachments,
        CancellationToken cancellationToken = default);
}
