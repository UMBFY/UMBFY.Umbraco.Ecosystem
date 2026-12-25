using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Proposals;

public sealed class ProposalService : IProposalService
{
    private readonly IProposalStore _store;
    private readonly IGenerationJobStore _jobs;
    private readonly IContentStudioAccessService _access;
    private readonly IGenerationContentReader _contentReader;
    private readonly ISchemaDiscoveryService _schema;
    private readonly ISemanticMappingService _mappings;
    private readonly IBusinessAwareProposalAuthorization _businessAwareAuth;
    private readonly IBusinessCultureCatalog? _cultures;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;

    public ProposalService(
        IProposalStore store,
        IGenerationJobStore jobs,
        IContentStudioAccessService access,
        IGenerationContentReader contentReader,
        ISchemaDiscoveryService schema,
        ISemanticMappingService mappings,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        IBusinessAwareProposalAuthorization? businessAwareAuth = null,
        IBusinessCultureCatalog? cultures = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _businessAwareAuth = businessAwareAuth ?? new NullBusinessAwareProposalAuthorization();
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _cultures = cultures;
    }

    public async Task<ProposalView?> GetAuthorizedAsync(Guid id, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ProposalDto? proposal = await _store.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (proposal is null)
            return null;
        if (!await CanViewAsync(user, proposal, cancellationToken).ConfigureAwait(false))
            return null;

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        string? biAuthFailure = await _businessAwareAuth
            .ValidateProposalReadAsync(proposal, job, user, cancellationToken)
            .ConfigureAwait(false);
        if (biAuthFailure is not null)
        {
            throw new ProposalReadForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(biAuthFailure));
        }

        proposal = await DetectAndMarkStaleIfNeededAsync(proposal, job, cancellationToken).ConfigureAwait(false)
            ?? proposal;

        IReadOnlyList<ProposalItemDto> items = await _store.ListItemsAsync(id, cancellationToken).ConfigureAwait(false);
        return ToView(proposal, items, job, canDecide: await CanDecideAsync(user, proposal, job, cancellationToken).ConfigureAwait(false));
    }

    public async Task<ProposalListView> ListAuthorizedAsync(
        IUser user,
        Guid? siteRootKey,
        Guid? contentKey,
        string? state,
        int skip,
        int take,
        CancellationToken cancellationToken = default,
        string? culture = null,
        bool? cultureScoped = null)
    {
        ArgumentNullException.ThrowIfNull(user);
        take = Math.Clamp(take <= 0 ? 20 : take, 1, 100);
        skip = Math.Max(0, skip);

        if (siteRootKey is Guid site && site != Guid.Empty
            && !await _access.CanBrowseAsync(user, site, cancellationToken).ConfigureAwait(false))
        {
            return new ProposalListView { Items = [], Total = 0, Skip = skip, Take = take };
        }

        if (contentKey is Guid content && content != Guid.Empty
            && !await _access.CanBrowseAsync(user, content, cancellationToken).ConfigureAwait(false))
        {
            return new ProposalListView { Items = [], Total = 0, Skip = skip, Take = take };
        }

        // cultureScoped=true alone (culture omitted) means invariant/blank-only — mirrors knowledge inventory.
        bool scoped = cultureScoped == true
            || (cultureScoped is null && culture is not null);

        var query = new ProposalListQuery
        {
            SiteRootKey = siteRootKey,
            ContentKey = contentKey,
            State = string.IsNullOrWhiteSpace(state) ? null : state,
            Culture = culture,
            CultureScoped = scoped,
            Skip = skip,
            Take = take,
        };

        ProposalListResult result = await _store.ListAsync(query, cancellationToken).ConfigureAwait(false);
        List<ProposalSummaryView> views = [];
        foreach (ProposalDto proposal in result.Items)
        {
            if (!await CanViewAsync(user, proposal, cancellationToken).ConfigureAwait(false))
                continue;

            GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
            string? biAuthFailure = await _businessAwareAuth
                .ValidateProposalReadAsync(proposal, job, user, cancellationToken)
                .ConfigureAwait(false);
            if (biAuthFailure is not null)
                continue;

            IReadOnlyList<ProposalItemDto> items =
                await _store.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
            views.Add(new ProposalSummaryView
            {
                Id = proposal.Id,
                JobId = proposal.JobId,
                State = proposal.State,
                SiteRootKey = proposal.SiteRootKey,
                ContentKey = proposal.ContentKey,
                Culture = proposal.Culture,
                CreatedUtc = proposal.CreatedUtc,
                ExpiresUtc = proposal.ExpiresUtc,
                ReviewKind = PagePlanApplyIsolation.ReviewKind(proposal, job, items),
                ItemCount = items.Count,
                PendingCount = items.Count(i => i.ItemState == ProposalItemStates.Pending),
                AcceptedCount = items.Count(i => i.ItemState == ProposalItemStates.Accepted),
                RejectedCount = items.Count(i => i.ItemState == ProposalItemStates.Rejected),
            });
        }

        return new ProposalListView
        {
            Items = views,
            Total = result.Total,
            Skip = skip,
            Take = take,
        };
    }

    public Task<ProposalView> AcceptItemAsync(
        Guid proposalId,
        Guid itemId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default) =>
        DecideItemAsync(proposalId, itemId, expectedRevision, user, ProposalItemStates.Accepted, ProposalAuditActions.ItemAccepted, cancellationToken);

    public Task<ProposalView> RejectItemAsync(
        Guid proposalId,
        Guid itemId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default) =>
        DecideItemAsync(proposalId, itemId, expectedRevision, user, ProposalItemStates.Rejected, ProposalAuditActions.ItemRejected, cancellationToken);

    public async Task<ProposalView> ClearItemDecisionAsync(
        Guid proposalId,
        Guid itemId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        (ProposalDto proposal, IReadOnlyList<ProposalItemDto> items, GenerationJobDto? job) =
            await LoadForDecisionAsync(proposalId, expectedRevision, user, allowStale: false, cancellationToken)
                .ConfigureAwait(false);

        ProposalItemDto item = items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new ProposalValidationException("Proposal item was not found.");
        if (item.ItemState is not (ProposalItemStates.Accepted or ProposalItemStates.Rejected))
            throw new ProposalValidationException("Only accepted or rejected items can clear a decision.");

        var updated = items.Select(CloneItem).ToList();
        ProposalItemDto target = updated.Single(i => i.Id == itemId);
        target.ItemState = ProposalItemStates.Pending;
        target.Decision = string.Empty;
        target.DecidedBy = Guid.Empty;
        target.DecidedUtc = null;

        string newState = DeriveProposalState(updated);
        return await PersistDecisionsAsync(
                proposal,
                updated,
                job,
                user,
                expectedRevision,
                newState,
                ProposalAuditActions.ItemCleared,
                $"item={itemId:N};role={item.Role}",
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ProposalView> AcceptAllEligibleAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        (ProposalDto proposal, IReadOnlyList<ProposalItemDto> items, GenerationJobDto? job) =
            await LoadForDecisionAsync(proposalId, expectedRevision, user, allowStale: false, cancellationToken)
                .ConfigureAwait(false);

        DateTime now = DateTime.UtcNow;
        var updated = items.Select(CloneItem).ToList();
        int accepted = 0;
        foreach (ProposalItemDto item in updated)
        {
            if (item.ItemState is not (ProposalItemStates.Pending or ProposalItemStates.Rejected))
                continue;
            if (!string.IsNullOrEmpty(item.UnsupportedReason) || item.ItemState == ProposalItemStates.Unsupported)
                continue;
            if (string.IsNullOrWhiteSpace(item.ProposedValue))
                continue;

            item.ItemState = ProposalItemStates.Accepted;
            item.Decision = ProposalItemStates.Accepted;
            item.DecidedBy = user.Key;
            item.DecidedUtc = now;
            accepted++;
        }

        if (accepted == 0)
            throw new ProposalValidationException("No eligible items can be accepted.");

        string newState = DeriveProposalState(updated);
        return await PersistDecisionsAsync(
                proposal,
                updated,
                job,
                user,
                expectedRevision,
                newState,
                ProposalAuditActions.AcceptAll,
                $"accepted={accepted}",
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ProposalView> RejectProposalAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        (ProposalDto proposal, IReadOnlyList<ProposalItemDto> items, GenerationJobDto? job) =
            await LoadForDecisionAsync(proposalId, expectedRevision, user, allowStale: false, cancellationToken)
                .ConfigureAwait(false);

        DateTime now = DateTime.UtcNow;
        var updated = items.Select(CloneItem).ToList();
        int rejected = 0;
        foreach (ProposalItemDto item in updated)
        {
            if (item.ItemState == ProposalItemStates.Unsupported)
                continue;
            if (item.ItemState is ProposalItemStates.Applied or ProposalItemStates.Reverted or ProposalItemStates.RevertConflict)
                continue;

            item.ItemState = ProposalItemStates.Rejected;
            item.Decision = ProposalItemStates.Rejected;
            item.DecidedBy = user.Key;
            item.DecidedUtc = now;
            rejected++;
        }

        string newState = DeriveProposalState(updated);
        return await PersistDecisionsAsync(
                proposal,
                updated,
                job,
                user,
                expectedRevision,
                newState,
                ProposalAuditActions.RejectAll,
                $"rejected={rejected}",
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ProposalView?> RefreshStaleStateAsync(
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ProposalDto? proposal = await _store.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null)
            return null;
        if (!await CanViewAsync(user, proposal, cancellationToken).ConfigureAwait(false))
            return null;

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        string? biAuthFailure = await _businessAwareAuth
            .ValidateProposalReadAsync(proposal, job, user, cancellationToken)
            .ConfigureAwait(false);
        if (biAuthFailure is not null)
            throw new ProposalReadForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(biAuthFailure));

        proposal = await DetectAndMarkStaleIfNeededAsync(proposal, job, cancellationToken).ConfigureAwait(false)
            ?? proposal;
        IReadOnlyList<ProposalItemDto> items = await _store.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        return ToView(proposal, items, job, canDecide: await CanDecideAsync(user, proposal, job, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ProposalView> DecideItemAsync(
        Guid proposalId,
        Guid itemId,
        int expectedRevision,
        IUser user,
        string decisionState,
        string auditAction,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        (ProposalDto proposal, IReadOnlyList<ProposalItemDto> items, GenerationJobDto? job) =
            await LoadForDecisionAsync(proposalId, expectedRevision, user, allowStale: false, cancellationToken)
                .ConfigureAwait(false);

        ProposalItemDto item = items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new ProposalValidationException("Proposal item was not found.");
        if (item.ItemState == ProposalItemStates.Unsupported || !string.IsNullOrEmpty(item.UnsupportedReason))
            throw new ProposalValidationException(item.UnsupportedReason ?? "Unsupported items cannot be decided.");
        if (item.ItemState is ProposalItemStates.Applied or ProposalItemStates.Reverted or ProposalItemStates.RevertConflict)
            throw new ProposalValidationException("Applied items cannot be re-decided in this release.");
        if (decisionState == ProposalItemStates.Accepted && string.IsNullOrWhiteSpace(item.ProposedValue))
            throw new ProposalValidationException("Items without a proposed value cannot be accepted.");

        DateTime now = DateTime.UtcNow;
        var updated = items.Select(CloneItem).ToList();
        ProposalItemDto target = updated.Single(i => i.Id == itemId);
        target.ItemState = decisionState;
        target.Decision = decisionState;
        target.DecidedBy = user.Key;
        target.DecidedUtc = now;

        string newState = DeriveProposalState(updated);
        return await PersistDecisionsAsync(
                proposal,
                updated,
                job,
                user,
                expectedRevision,
                newState,
                auditAction,
                $"item={itemId:N};role={item.Role};decision={decisionState}",
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<(ProposalDto Proposal, IReadOnlyList<ProposalItemDto> Items, GenerationJobDto? Job)> LoadForDecisionAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        bool allowStale,
        CancellationToken cancellationToken)
    {
        ProposalDto? proposal = await _store.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || !await CanViewAsync(user, proposal, cancellationToken).ConfigureAwait(false))
            throw new ProposalNotFoundException();

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        string? biAuthFailure = await _businessAwareAuth
            .ValidateProposalReadAsync(proposal, job, user, cancellationToken)
            .ConfigureAwait(false);
        if (biAuthFailure is not null)
            throw new ProposalReadForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(biAuthFailure));

        // Without this, a generic accept or reject would overwrite the state another review screen depends on.
        if (PagePlanApplyIsolation.ReviewKind(proposal, job) is not null)
            throw new ProposalValidationException(PagePlanApplyIsolation.ApplyBlockedMessage);

        proposal = await DetectAndMarkStaleIfNeededAsync(proposal, job, cancellationToken).ConfigureAwait(false)
            ?? proposal;

        if (proposal.State == ProposalStates.Stale && !allowStale)
            throw new ProposalStaleException("This proposal is stale because content, schema or mappings changed. Regenerate to review again.");
        if (!ProposalStates.IsReviewable(proposal.State))
            throw new ProposalValidationException($"Proposal state '{proposal.State}' does not allow decisions.");
        if (proposal.Revision != expectedRevision)
            throw new ProposalConcurrencyException("The proposal was updated by another reviewer. Reload and try again.");

        if (!await CanDecideAsync(user, proposal, job, cancellationToken).ConfigureAwait(false))
            throw new ProposalDecisionForbiddenException("You do not have permission to record decisions on this proposal.");

        IReadOnlyList<ProposalItemDto> items = await _store.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        return (proposal, items, job);
    }

    private async Task<ProposalView> PersistDecisionsAsync(
        ProposalDto proposal,
        IReadOnlyList<ProposalItemDto> items,
        GenerationJobDto? job,
        IUser user,
        int expectedRevision,
        string newState,
        string auditAction,
        string detail,
        CancellationToken cancellationToken)
    {
        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = auditAction,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = Truncate(detail, 1024),
        };

        bool ok = await _store
            .TryApplyDecisionsAsync(proposal.Id, expectedRevision, newState, items, audit, cancellationToken)
            .ConfigureAwait(false);
        if (!ok)
            throw new ProposalConcurrencyException("The proposal was updated by another reviewer. Reload and try again.");

        ProposalDto? refreshed = await _store.GetAsync(proposal.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new ProposalNotFoundException();
        IReadOnlyList<ProposalItemDto> refreshedItems =
            await _store.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        return ToView(
            refreshed,
            refreshedItems,
            job,
            canDecide: await CanDecideAsync(user, refreshed, job, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ProposalDto?> DetectAndMarkStaleIfNeededAsync(
        ProposalDto proposal,
        GenerationJobDto? job,
        CancellationToken cancellationToken)
    {
        if (!ProposalStates.IsReviewable(proposal.State))
            return proposal;

        // Their fences cover other inputs than a text proposal's. Each review screen checks its own, so comparing them here
        // would mark finished work stale just because somebody looked at it.
        if (PagePlanApplyIsolation.ReviewKind(proposal, job) is not null)
            return proposal;

        string? reason = await EvaluateStaleReasonAsync(proposal, job, cancellationToken).ConfigureAwait(false);
        if (reason is null)
            return proposal;

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Guid.Empty,
            Action = ProposalAuditActions.MarkedStale,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = Truncate(reason, 1024),
        };

        bool marked = await _store
            .TryMarkStaleAsync(proposal.Id, proposal.Revision, audit, cancellationToken)
            .ConfigureAwait(false);
        if (!marked)
            return await _store.GetAsync(proposal.Id, cancellationToken).ConfigureAwait(false);

        return await _store.GetAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> EvaluateStaleReasonAsync(
        ProposalDto proposal,
        GenerationJobDto? job,
        CancellationToken cancellationToken)
    {
        string? biStale = await _businessAwareAuth
            .EvaluateBusinessContextStaleReasonAsync(proposal, job, cancellationToken)
            .ConfigureAwait(false);
        if (biStale is not null)
            return biStale;

        GenerationContentSnapshot? content = await _contentReader
            .GetAsync(proposal.ContentKey, NullIfEmpty(proposal.Culture), cancellationToken)
            .ConfigureAwait(false);
        if (content is null)
            return "content-missing";

        if (!string.IsNullOrWhiteSpace(proposal.ContentVersionId)
            && !string.Equals(proposal.ContentVersionId, content.ContentVersionId, StringComparison.Ordinal))
        {
            return "content-version-mismatch";
        }

        Discovery.Models.SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        // Schema and mapping fences are independent — either change can invalidate.
        if (!string.IsNullOrWhiteSpace(proposal.SchemaFingerprint)
            && !string.Equals(proposal.SchemaFingerprint, snapshot.Fingerprint, StringComparison.Ordinal))
        {
            return "schema-fingerprint-mismatch";
        }

        int mappingRevision = await ResolveMappingRevisionAsync(proposal, content, cancellationToken).ConfigureAwait(false);
        if (mappingRevision != proposal.MappingRevision)
            return "mapping-revision-mismatch";

        return null;
    }

    private async Task<int> ResolveMappingRevisionAsync(
        ProposalDto proposal,
        GenerationContentSnapshot content,
        CancellationToken cancellationToken)
    {
        SemanticEffectiveMappingsResponse effective = await _mappings
            .GetEffectiveAsync(content.ContentTypeKey, proposal.SiteRootKey, NullIfEmpty(proposal.Culture), cancellationToken)
            .ConfigureAwait(false);
        return EffectiveMappingFingerprint.ComputeRevision(
            content.ContentTypeKey,
            proposal.SiteRootKey,
            NullIfEmpty(proposal.Culture),
            effective.Mappings);
    }

    private async Task<bool> CanViewAsync(IUser user, ProposalDto proposal, CancellationToken cancellationToken)
    {
        if (!await UserMayAccessCultureAsync(user, proposal.Culture, cancellationToken).ConfigureAwait(false))
            return false;

        return await _access.CanBrowseAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false)
            || await _access.CanBrowseAsync(user, proposal.SiteRootKey, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> UserMayAccessCultureAsync(IUser user, string? culture, CancellationToken cancellationToken)
    {
        if (_cultures is null)
            return true;

        string cultureKey = string.IsNullOrWhiteSpace(culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : culture.Trim();
        try
        {
            await _cultures.EnsureUserMayAccessCultureAsync(user, cultureKey, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (BusinessProfileForbiddenException)
        {
            return false;
        }
        catch (BusinessProfileValidationException)
        {
            return false;
        }
    }

    private async Task<bool> CanDecideAsync(
        IUser user,
        ProposalDto proposal,
        GenerationJobDto? job,
        CancellationToken cancellationToken)
    {
        if (!await UserMayAccessCultureAsync(user, proposal.Culture, cancellationToken).ConfigureAwait(false))
            return false;

        if (!await _access.CanBrowseAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false))
            return false;

        // Decisions themselves require Update on the document (layered with ReviewProposals policy).
        if (!await _access.CanUpdateAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false))
            return false;

        if (!_options.CurrentValue.RequireFourEyes)
            return true;

        Guid requester = job?.RequestedByPrincipalKey ?? Guid.Empty;
        if (requester == Guid.Empty || requester != user.Key)
            return true;

        // Four-eyes: requester may still decide only when they hold Update (already checked) AND policy allows —
        // RequireFourEyes=true forbids self-approval of apply-path decisions (accept/reject that would lead to apply).
        return false;
    }

    private static string DeriveProposalState(IReadOnlyList<ProposalItemDto> items)
    {
        IReadOnlyList<ProposalItemDto> decidable = items
            .Where(i => i.ItemState is not ProposalItemStates.Unsupported)
            .ToArray();

        if (decidable.Count == 0)
            return ProposalStates.Rejected;

        if (decidable.All(i => i.ItemState == ProposalItemStates.Rejected))
            return ProposalStates.Rejected;

        if (decidable.Any(i => i.ItemState is ProposalItemStates.Accepted or ProposalItemStates.Rejected)
            && decidable.Any(i => i.ItemState == ProposalItemStates.Pending))
        {
            return ProposalStates.PartiallyAccepted;
        }

        if (decidable.Any(i => i.ItemState == ProposalItemStates.Accepted))
            return ProposalStates.PartiallyAccepted;

        return ProposalStates.ReadyForReview;
    }

    private static ProposalView ToView(
        ProposalDto proposal,
        IReadOnlyList<ProposalItemDto> items,
        GenerationJobDto? job,
        bool canDecide)
    {
        string? reviewKind = PagePlanApplyIsolation.ReviewKind(proposal, job, items);
        bool reviewable = reviewKind is null && ProposalStates.IsReviewable(proposal.State);
        return new ProposalView
        {
            Id = proposal.Id,
            JobId = proposal.JobId,
            State = proposal.State,
            Revision = proposal.Revision,
            SiteRootKey = proposal.SiteRootKey,
            ContentKey = proposal.ContentKey,
            Culture = proposal.Culture,
            ContentVersionId = proposal.ContentVersionId,
            SchemaFingerprint = proposal.SchemaFingerprint,
            MappingRevision = proposal.MappingRevision,
            PromptTemplateVersion = proposal.PromptTemplateVersion,
            ReviewKind = reviewKind,
            ProviderId = proposal.ProviderId,
            ModelId = proposal.ModelId,
            CorrelationId = proposal.CorrelationId,
            CreatedUtc = proposal.CreatedUtc,
            ExpiresUtc = proposal.ExpiresUtc,
            RequestedByPrincipalKey = job?.RequestedByPrincipalKey ?? Guid.Empty,
            StaleReason = proposal.State == ProposalStates.Stale ? "inputs-changed" : null,
            HealthImpactNotes = reviewKind is null ? BuildHealthImpactNotes(items) : [],
            Items = items.Select(i =>
            {
                bool unsupported = i.ItemState == ProposalItemStates.Unsupported || !string.IsNullOrEmpty(i.UnsupportedReason);
                bool decidable = reviewable && canDecide && !unsupported
                    && i.ItemState is ProposalItemStates.Pending or ProposalItemStates.Accepted or ProposalItemStates.Rejected;
                return new ProposalItemView
                {
                    Id = i.Id,
                    Role = i.Role,
                    PropertyTypeKey = i.PropertyTypeKey,
                    PropertyAlias = i.PropertyAlias,
                    Culture = i.Culture,
                    EditorKind = i.EditorKind,
                    BindingFingerprint = i.BindingFingerprint,
                    BeforeValueHash = i.BeforeValueHash,
                    BeforeValue = i.BeforeValue,
                    ProposedValue = i.ProposedValue,
                    ItemState = i.ItemState,
                    UnsupportedReason = string.IsNullOrEmpty(i.UnsupportedReason) ? null : i.UnsupportedReason,
                    Rationale = string.IsNullOrEmpty(i.Rationale) ? null : i.Rationale,
                    SortOrder = i.SortOrder,
                    Decision = string.IsNullOrEmpty(i.Decision) ? null : i.Decision,
                    DecidedBy = i.DecidedBy == Guid.Empty ? null : i.DecidedBy,
                    DecidedUtc = i.DecidedUtc,
                    CanAccept = decidable && i.ItemState != ProposalItemStates.Accepted && !string.IsNullOrWhiteSpace(i.ProposedValue),
                    CanReject = decidable && i.ItemState != ProposalItemStates.Rejected,
                    CanClear = decidable && i.ItemState is ProposalItemStates.Accepted or ProposalItemStates.Rejected,
                };
            }).ToArray(),
        };
    }

    /// <summary>OD-11 Proposed: rule-level notes only — never numeric score deltas.</summary>
    private static IReadOnlyList<ProposalHealthImpactNote> BuildHealthImpactNotes(IReadOnlyList<ProposalItemDto> items)
    {
        var notes = new List<ProposalHealthImpactNote>();
        foreach (ProposalItemDto item in items.Where(i => i.ItemState is ProposalItemStates.Pending or ProposalItemStates.Accepted))
        {
            if (string.IsNullOrWhiteSpace(item.ProposedValue))
                continue;

            string note = item.Role switch
            {
                SemanticRole.SeoTitle => "SEO title: proposed value present (rule-level; no score delta).",
                SemanticRole.SeoDescription => "SEO description: proposed value present (rule-level; no score delta).",
                SemanticRole.SocialTitle => "Social title: proposed value present (rule-level; no score delta).",
                SemanticRole.SocialDescription => "Social description: proposed value present (rule-level; no score delta).",
                SemanticRole.PageHeading => "Page heading: proposed value present (rule-level; no score delta).",
                SemanticRole.SupportingHeading => "Supporting heading: proposed value present (rule-level; no score delta).",
                SemanticRole.MainContent => "Main content: proposed value present (rule-level; no score delta).",
                _ => $"{item.Role}: proposed value present (rule-level; no score delta).",
            };
            notes.Add(new ProposalHealthImpactNote
            {
                Role = item.Role,
                PropertyAlias = item.PropertyAlias,
                Note = note,
            });
        }

        return notes;
    }

    private static ProposalItemDto CloneItem(ProposalItemDto source) =>
        new()
        {
            Id = source.Id,
            ProposalId = source.ProposalId,
            Role = source.Role,
            PropertyTypeKey = source.PropertyTypeKey,
            PropertyAlias = source.PropertyAlias,
            Culture = source.Culture,
            EditorKind = source.EditorKind,
            BindingFingerprint = source.BindingFingerprint,
            BeforeValueHash = source.BeforeValueHash,
            BeforeValue = source.BeforeValue,
            ProposedValue = source.ProposedValue,
            ConstraintsJson = source.ConstraintsJson,
            Rationale = source.Rationale,
            ItemState = source.ItemState,
            UnsupportedReason = source.UnsupportedReason,
            Decision = source.Decision,
            DecidedBy = source.DecidedBy,
            DecidedUtc = source.DecidedUtc,
            SortOrder = source.SortOrder,
        };

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
