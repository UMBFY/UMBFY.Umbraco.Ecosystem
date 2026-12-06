using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

public interface IGenerationJobService
{
    Task<GenerationJobEstimate> EstimateAsync(
        GenerationJobSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView> SubmitAsync(
        GenerationJobSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView?> GetAuthorizedAsync(
        Guid id,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobListView> ListAuthorizedAsync(
        IUser user,
        Guid? siteRootKey,
        Guid? contentKey,
        string? state,
        int skip,
        int take,
        CancellationToken cancellationToken = default,
        string? culture = null,
        bool? cultureScoped = null);

    Task<GenerationJobView> CancelAsync(
        Guid id,
        IUser user,
        CancellationToken cancellationToken = default);
}
