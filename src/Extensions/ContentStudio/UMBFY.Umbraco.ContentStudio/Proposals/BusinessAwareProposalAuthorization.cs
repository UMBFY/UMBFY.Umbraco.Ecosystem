using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Proposals;

public interface IBusinessAwareProposalAuthorization
{
    Task<string?> ValidateProposalReadAsync(GenerationJobDto? job, IUser user, CancellationToken cancellationToken = default);

    Task<string?> EvaluateBusinessContextStaleReasonAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default);
}

public sealed class NullBusinessAwareProposalAuthorization : IBusinessAwareProposalAuthorization
{
    public Task<string?> ValidateProposalReadAsync(
        GenerationJobDto? job,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public Task<string?> EvaluateBusinessContextStaleReasonAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);
}

public sealed class BusinessAwareProposalAuthorization : IBusinessAwareProposalAuthorization
{
    private readonly BusinessDiscoveryAuthorizationGuard _guard;
    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IGenerationContentReader _contentReader;
    private readonly IKnowledgeExtractionUserResolver _users;

    public BusinessAwareProposalAuthorization(
        BusinessDiscoveryAuthorizationGuard guard,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IGenerationContentReader contentReader,
        IKnowledgeExtractionUserResolver users)
    {
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _users = users ?? throw new ArgumentNullException(nameof(users));
    }

    public async Task<string?> ValidateProposalReadAsync(
        GenerationJobDto? job,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (job is null)
            return null;
        if (!ContextIntelligenceJobContext.JobExpectsBusinessContext(job))
            return null;

        // Fail closed: business-aware jobs must carry a reconstructable frozen context.
        ContextIntelligenceJobContext? context =
            ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson);
        if (context is null || !context.IncludeBusinessContext)
            return BusinessDiscoveryFailureCodes.BrowseDenied;

        // Always authorize the *current* viewer — never substitute the original requester.
        string? viewerFailure = await _guard
            .ValidateContextIntelligenceProposalAccessAsync(job, context, user, cancellationToken)
            .ConfigureAwait(false);
        if (viewerFailure is not null)
            return viewerFailure;

        // Additionally confirm the original requester still resolves (audit / four-eyes integrity).
        // Do not use requester permissions in place of the current viewer's.
        if (job.RequestedByPrincipalKey != Guid.Empty
            && job.RequestedByPrincipalKey != user.Key)
        {
            IUser? requester = await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken)
                .ConfigureAwait(false);
            if (requester is null)
                return BusinessDiscoveryFailureCodes.RequesterUnavailable;
        }

        return null;
    }

    public async Task<string?> EvaluateBusinessContextStaleReasonAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default)
    {
        if (!ContextIntelligenceJobContext.JobExpectsBusinessContext(job))
            return null;

        ContextIntelligenceJobContext? context =
            ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson);
        if (context is null || !context.IncludeBusinessContext)
            return "business-context-missing";

        return await ContextIntelligenceFreshness
            .GetStaleReasonAsync(context, _profiles, _knowledge, _contentReader, cancellationToken)
            .ConfigureAwait(false);
    }
}
