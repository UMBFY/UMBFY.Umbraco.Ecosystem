namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ISupportAttachmentStore
{
    Task<string> SaveAsync(
        Guid submissionId,
        string originalFileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);
}
