using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>Generated pictures that nobody has approved yet. Expired pictures are never returned.</summary>
public interface IGeneratedPictureStore
{
    /// <summary>Stores the picture of a job, replacing one from an earlier attempt of the same job.</summary>
    Task SaveAsync(GeneratedPictureDto picture, CancellationToken cancellationToken = default);

    Task<GeneratedPictureDto?> GetAsync(Guid jobId, CancellationToken cancellationToken = default);

    /// <summary>The unapproved pictures of one page plan, newest first, without their content.</summary>
    Task<IReadOnlyList<GeneratedPictureDto>> ListWaitingAsync(Guid planProposalId, CancellationToken cancellationToken = default);

    /// <summary>Records the media item and drops the private copy.</summary>
    Task MarkApprovedAsync(Guid jobId, Guid mediaKey, CancellationToken cancellationToken = default);

    Task<int> DeleteExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
}
