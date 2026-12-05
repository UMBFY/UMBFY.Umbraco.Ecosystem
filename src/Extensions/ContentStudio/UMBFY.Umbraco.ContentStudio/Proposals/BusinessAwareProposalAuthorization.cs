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
    /// <summary>
    /// Authorize the current viewer for a proposal. When the associated generation job is missing,
    /// business-aware proposals fail closed; legacy proposals remain readable.
    /// </summary>
    Task<string?> ValidateProposalReadAsync(
        ProposalDto proposal,
        GenerationJobDto? job,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<string?> EvaluateBusinessContextStaleReasonAsync(
        ProposalDto proposal,
        GenerationJobDto? job,
        CancellationToken cancellationToken = default);
}

public sealed class NullBusinessAwareProposalAuthorization : IBusinessAwareProposalAuthorization
{
    public Task<string?> ValidateProposalReadAsync(
        ProposalDto proposal,
        GenerationJobDto? job,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public Task<string?> EvaluateBusinessContextStaleReasonAsync(
        ProposalDto proposal,
        GenerationJobDto? job,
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
        ProposalDto proposal,
        GenerationJobDto? job,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(user);

        bool expectsBusinessContext = ProposalExpectsBusinessContext(proposal, job);
        if (!expectsBusinessContext)
            return null;

        // Retention cleanup / orphaned BI proposal: required authorization metadata is unavailable.
        if (job is null)
            return BusinessDiscoveryFailureCodes.GenerationJobMissing;

        if (!ContextIntelligenceJobContext.JobExpectsBusinessContext(job))
            return BusinessDiscoveryFailureCodes.GenerationJobMissing;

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
        ProposalDto proposal,
        GenerationJobDto? job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        if (!ProposalExpectsBusinessContext(proposal, job))
            return null;

        if (job is null || !ContextIntelligenceJobContext.JobExpectsBusinessContext(job))
            return BusinessDiscoveryFailureCodes.GenerationJobMissing;

        ContextIntelligenceJobContext? context =
            ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson);
        if (context is null || !context.IncludeBusinessContext)
            return "business-context-missing";

        return await ContextIntelligenceFreshness
            .GetStaleReasonAsync(context, _profiles, _knowledge, _contentReader, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Business-aware when the proposal (or surviving job) uses the v2 prompt template.
    /// Legacy v1 proposals stay compatible when the job has been retained away.
    /// </summary>
    internal static bool ProposalExpectsBusinessContext(ProposalDto proposal, GenerationJobDto? job)
    {
        if (string.Equals(
                proposal.PromptTemplateVersion,
                GenerationPromptTemplates.BusinessAwareVersion,
                StringComparison.Ordinal))
        {
            return true;
        }

        return job is not null && ContextIntelligenceJobContext.JobExpectsBusinessContext(job);
    }
}
