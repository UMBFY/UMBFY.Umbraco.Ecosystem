using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

public interface IKnowledgeExtractionService
{
    Task<KnowledgeDiscoverResponse> DiscoverEligibleAsync(
        Guid profileId,
        KnowledgeDiscoverRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionPreflightResult> PreflightAsync(
        Guid profileId,
        KnowledgeExtractionPreflightRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobView> StartExtractionAsync(
        Guid profileId,
        KnowledgeExtractionStartRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobView?> GetJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobView> CancelJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeInventoryPage> ListInventoryAsync(
        Guid profileId,
        KnowledgeInventoryQuery query,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeSourceDetailView> GetSourceDetailAsync(
        Guid sourceId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeExtractionJobView> ReextractStaleAsync(
        Guid sourceId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task DeleteExtractedKnowledgeAsync(
        Guid sourceId,
        KnowledgeDeleteItemsRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    /// <summary>Worker entry: run one claimed job to completion/failure/cancel.</summary>
    Task ExecuteJobAsync(
        Guid jobId,
        string leaseOwner,
        CancellationToken cancellationToken = default);
}
