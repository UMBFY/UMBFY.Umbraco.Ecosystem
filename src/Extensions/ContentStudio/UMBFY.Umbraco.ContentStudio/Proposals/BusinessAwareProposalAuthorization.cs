using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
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
    private readonly IKnowledgeExtractionUserResolver _users;

    public BusinessAwareProposalAuthorization(
        BusinessDiscoveryAuthorizationGuard guard,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IKnowledgeExtractionUserResolver users)
    {
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _users = users ?? throw new ArgumentNullException(nameof(users));
    }

    public async Task<string?> ValidateProposalReadAsync(
        GenerationJobDto? job,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (job is null || !ContextIntelligenceJobContext.JobExpectsBusinessContext(job))
            return null;

        ContextIntelligenceJobContext? context =
            ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson);
        if (context is null || !context.IncludeBusinessContext)
            return BusinessDiscoveryFailureCodes.BrowseDenied;

        IUser? requester = await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken).ConfigureAwait(false)
            ?? user;
        return await _guard.ValidateContextIntelligenceExecutionAsync(job, context, requester, cancellationToken)
            .ConfigureAwait(false);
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

        return await ContextIntelligenceFreshness.GetStaleReasonAsync(context, _profiles, _knowledge, cancellationToken)
            .ConfigureAwait(false);
    }
}