using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Apply;

public sealed class ProposalApplyService : IProposalApplyService
{
    private readonly IProposalStore _proposals;
    private readonly IApplyStore _applies;
    private readonly IGenerationJobStore _jobs;
    private readonly IContentStudioAccessService _access;
    private readonly IGenerationContentReader _contentReader;
    private readonly ISchemaDiscoveryService _schema;
    private readonly ISemanticMappingService _mappings;
    private readonly IContentStudioDraftWriter _draftWriter;
    private readonly IContentHealthAssessmentService _health;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly IBusinessAwareProposalAuthorization _businessAwareAuth;
    private readonly IBusinessCultureCatalog? _cultures;
    private readonly ILogger<ProposalApplyService> _logger;

    public ProposalApplyService(
        IProposalStore proposals,
        IApplyStore applies,
        IGenerationJobStore jobs,
        IContentStudioAccessService access,
        IGenerationContentReader contentReader,
        ISchemaDiscoveryService schema,
        ISemanticMappingService mappings,
        IContentStudioDraftWriter draftWriter,
        IContentHealthAssessmentService health,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<ProposalApplyService> logger,
        IBusinessAwareProposalAuthorization? businessAwareAuth = null,
        IBusinessCultureCatalog? cultures = null)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _applies = applies ?? throw new ArgumentNullException(nameof(applies));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _draftWriter = draftWriter ?? throw new ArgumentNullException(nameof(draftWriter));
        _health = health ?? throw new ArgumentNullException(nameof(health));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _businessAwareAuth = businessAwareAuth ?? new NullBusinessAwareProposalAuthorization();
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cultures = cultures;
    }

    public async Task<ApplyPreflightView> PreflightAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        (ProposalDto proposal, IReadOnlyList<ProposalItemDto> items, List<ApplyConflictView> conflicts, bool canApply, string? blocking) =
            await EvaluateAsync(proposalId, expectedRevision, user, requireRevisionMatch: true, cancellationToken)
                .ConfigureAwait(false);

        int accepted = items.Count(i => i.ItemState == ProposalItemStates.Accepted);
        return new ApplyPreflightView
        {
            ProposalId = proposal.Id,
            ProposalRevision = proposal.Revision,
            ContentKey = proposal.ContentKey,
            Culture = proposal.Culture,
            AcceptedCount = accepted,
            CanApply = canApply && conflicts.Count == 0,
            DraftOnly = true,
            BlockingReason = blocking,
            Conflicts = conflicts,
        };
    }

    public async Task<ApplyOutcomeView> ApplyAsync(
        Guid proposalId,
        int expectedRevision,
        string? idempotencyKey,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        string key = NormalizeIdempotencyKey(idempotencyKey, proposalId, expectedRevision, user.Key);
        ApplyOperationDto? existingByKey = await _applies.GetByIdempotencyKeyAsync(key, cancellationToken).ConfigureAwait(false);
        if (existingByKey is not null)
        {
            await AuthorizeIdempotentApplyReplayAsync(
                    existingByKey,
                    proposalId,
                    expectedRevision,
                    user,
                    allowForeignPrincipalConflict: false,
                    cancellationToken)
                .ConfigureAwait(false);
            return await ToOutcomeAsync(existingByKey, idempotentReplay: true, user, cancellationToken)
                .ConfigureAwait(false);
        }

        ApplyOperationDto? existingByScope = await _applies
            .GetByScopeAsync(ApplyOperationKinds.Apply, proposalId, expectedRevision, cancellationToken)
            .ConfigureAwait(false);
        if (existingByScope is not null
            && existingByScope.Outcome is ApplyOutcomes.Successful or ApplyOutcomes.BookkeepingIncomplete)
        {
            await AuthorizeIdempotentApplyReplayAsync(
                    existingByScope,
                    proposalId,
                    expectedRevision,
                    user,
                    allowForeignPrincipalConflict: true,
                    cancellationToken)
                .ConfigureAwait(false);
            return await ToOutcomeAsync(existingByScope, idempotentReplay: true, user, cancellationToken)
                .ConfigureAwait(false);
        }

        (ProposalDto proposal, IReadOnlyList<ProposalItemDto> items, List<ApplyConflictView> conflicts, bool canApply, string? blocking) =
            await EvaluateAsync(proposalId, expectedRevision, user, requireRevisionMatch: true, cancellationToken)
                .ConfigureAwait(false);

        if (!canApply)
            throw new ApplyForbiddenException(blocking ?? "Apply is not permitted.");
        if (conflicts.Count > 0)
            throw new ApplyStaleException(conflicts[0].Message);

        List<ProposalItemDto> accepted = items.Where(i => i.ItemState == ProposalItemStates.Accepted).ToList();
        if (accepted.Count == 0)
            throw new ApplyValidationException("At least one accepted item is required to apply.");

        GenerationContentSnapshot content = await _contentReader
            .GetAsync(proposal.ContentKey, NullIfEmpty(proposal.Culture), cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ApplyValidationException("Document was not found.");

        // Re-check per-property before hashes against live values (accepted items only).
        foreach (ProposalItemDto item in accepted)
        {
            content.PropertyValues.TryGetValue(item.PropertyAlias, out string? live);
            string liveHash = GenerationOutputValidator.HashValue(live);
            if (!string.Equals(liveHash, item.BeforeValueHash, StringComparison.OrdinalIgnoreCase))
            {
                throw new ApplyStaleException(
                    $"Property '{item.PropertyAlias}' changed since the proposal was created.");
            }

            RevalidateAcceptedValue(item);
        }

        DateTime now = DateTime.UtcNow;
        int retentionDays = Math.Clamp(
            _options.CurrentValue.AppliedValueRetentionDays,
            1,
            365);
        var operation = new ApplyOperationDto
        {
            Id = Guid.NewGuid(),
            Kind = ApplyOperationKinds.Apply,
            ScopeKey = proposal.Id,
            ScopeRevision = proposal.Revision,
            ProposalId = proposal.Id,
            ProposalRevision = proposal.Revision,
            ContentKey = proposal.ContentKey,
            SiteRootKey = proposal.SiteRootKey,
            Culture = proposal.Culture,
            Segment = proposal.Segment,
            PrincipalKey = user.Key,
            BeforeContentVersionId = content.ContentVersionId,
            AfterContentVersionId = string.Empty,
            SchemaFingerprint = proposal.SchemaFingerprint,
            MappingRevision = proposal.MappingRevision,
            Outcome = ApplyOutcomes.InProgress,
            IdempotencyKey = key,
            LinkedOperationId = Guid.Empty,
            ValuesRetained = true,
            RevertAvailableUntilUtc = now.AddDays(retentionDays),
            BookkeepingIncomplete = false,
            CorrelationId = proposal.CorrelationId,
            CreatedUtc = now,
        };

        List<ApplyItemDto> applyItems = accepted.Select((item, index) =>
        {
            content.PropertyValues.TryGetValue(item.PropertyAlias, out string? before);
            string after = item.ProposedValue ?? string.Empty;
            return new ApplyItemDto
            {
                Id = Guid.NewGuid(),
                ApplyId = operation.Id,
                ProposalItemId = item.Id,
                PropertyTypeKey = item.PropertyTypeKey,
                PropertyAlias = item.PropertyAlias,
                Culture = item.Culture,
                Role = item.Role,
                BeforeValueHash = item.BeforeValueHash,
                BeforeValue = before,
                AfterValueHash = GenerationOutputValidator.HashValue(after),
                AfterValue = after,
                ItemOutcome = ApplyItemOutcomes.Applied,
                SortOrder = index,
            };
        }).ToList();

        bool inserted = await _applies.TryInsertInProgressAsync(operation, applyItems, cancellationToken)
            .ConfigureAwait(false);
        if (!inserted)
        {
            ApplyOperationDto? raced = await _applies.GetByIdempotencyKeyAsync(key, cancellationToken).ConfigureAwait(false)
                ?? await _applies.GetByScopeAsync(ApplyOperationKinds.Apply, proposal.Id, proposal.Revision, cancellationToken)
                    .ConfigureAwait(false);
            if (raced is not null)
            {
                await AuthorizeIdempotentApplyReplayAsync(
                        raced,
                        proposal.Id,
                        proposal.Revision,
                        user,
                        allowForeignPrincipalConflict: true,
                        cancellationToken)
                    .ConfigureAwait(false);
                return await ToOutcomeAsync(raced, idempotentReplay: true, user, cancellationToken)
                    .ConfigureAwait(false);
            }

            throw new ApplyConflictException("A concurrent apply claimed this proposal revision.");
        }

        var updateModel = new ContentUpdateModel
        {
            Properties = applyItems.Select(i => new PropertyValueModel
            {
                Alias = i.PropertyAlias,
                Value = i.AfterValue,
                Culture = NullIfEmpty(i.Culture) ?? NullIfEmpty(proposal.Culture),
                Segment = NullIfEmpty(proposal.Segment),
            }).ToArray(),
        };

        ContentStudioDraftWriteResult write;
        try
        {
            write = await _draftWriter
                .UpdateDraftAsync(proposal.ContentKey, updateModel, user.Key, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Studio draft apply failed for proposal {ProposalId}", proposal.Id);
            operation.Outcome = ApplyOutcomes.Failed;
            operation.FailureKind = "draft-save-exception";
            operation.FailureMessageScrubbed = Truncate(ex.Message, ContentStudioPersistenceConstants.MaxFailureMessageLength);
            operation.CompletedUtc = DateTime.UtcNow;
            await _applies.UpdateOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
            throw new ApplyValidationException("Draft save failed; proposal left unapplied.");
        }

        if (!write.Success)
        {
            operation.Outcome = ApplyOutcomes.Failed;
            operation.FailureKind = write.FailureKind ?? "draft-save-failed";
            operation.FailureMessageScrubbed = Truncate(
                write.FailureMessage ?? "Draft save failed.",
                ContentStudioPersistenceConstants.MaxFailureMessageLength);
            operation.CompletedUtc = DateTime.UtcNow;
            await _applies.UpdateOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
            throw new ApplyValidationException("Draft save failed; proposal left unapplied.");
        }

        operation.AfterContentVersionId = write.AfterContentVersionId ?? string.Empty;
        operation.Outcome = ApplyOutcomes.Successful;
        operation.CompletedUtc = DateTime.UtcNow;

        var proposalItems = items.Select(CloneItem).ToList();
        foreach (ProposalItemDto item in proposalItems.Where(i => i.ItemState == ProposalItemStates.Accepted))
            item.ItemState = ProposalItemStates.Applied;

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = ProposalAuditActions.Applied,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = Truncate(
                $"applyId={operation.Id:N};items={accepted.Count};version={operation.AfterContentVersionId}",
                1024),
        };

        try
        {
            bool completed = await _applies
                .TryCompleteApplyAsync(
                    operation,
                    applyItems,
                    proposal.Id,
                    proposal.Revision,
                    proposalItems,
                    audit,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!completed)
            {
                // Draft was written; proposal conditional update lost the race — surface fail-safe.
                operation.Outcome = ApplyOutcomes.BookkeepingIncomplete;
                operation.BookkeepingIncomplete = true;
                operation.FailureKind = "proposal-concurrency-after-save";
                operation.FailureMessageScrubbed = "Draft saved but proposal bookkeeping conflicted.";
                await SafePersistOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Content Studio apply bookkeeping failed after draft save for proposal {ProposalId} apply {ApplyId}",
                proposal.Id,
                operation.Id);
            operation.Outcome = ApplyOutcomes.BookkeepingIncomplete;
            operation.BookkeepingIncomplete = true;
            operation.FailureKind = "bookkeeping-failed";
            operation.FailureMessageScrubbed = Truncate(ex.Message, ContentStudioPersistenceConstants.MaxFailureMessageLength);
            await SafePersistOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
        }

        await RefreshHealthAsync(user, proposal, cancellationToken).ConfigureAwait(false);
        return await ToOutcomeAsync(operation, idempotentReplay: false, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplyOutcomeView?> GetOutcomeAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ApplyOperationDto? op = await _applies.GetAsync(applyId, cancellationToken).ConfigureAwait(false);
        if (op is null)
            return null;
        if (!await CanViewAsync(user, op, cancellationToken).ConfigureAwait(false))
            return null;
        return await ToOutcomeAsync(op, idempotentReplay: false, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ApplyHistoryView> ListHistoryAsync(
        IUser user,
        Guid? contentKey,
        Guid? proposalId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        take = Math.Clamp(take <= 0 ? 20 : take, 1, 100);
        skip = Math.Max(0, skip);

        IReadOnlyList<ApplyOperationDto> rows;
        if (proposalId is Guid pid && pid != Guid.Empty)
        {
            rows = await _applies.ListForProposalAsync(pid, cancellationToken).ConfigureAwait(false);
        }
        else if (contentKey is Guid ck && ck != Guid.Empty)
        {
            if (!await _access.CanBrowseAsync(user, ck, cancellationToken).ConfigureAwait(false))
                return new ApplyHistoryView { Items = [], Total = 0, Skip = skip, Take = take };
            rows = await _applies.ListForContentAsync(ck, skip, take, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            return new ApplyHistoryView { Items = [], Total = 0, Skip = skip, Take = take };
        }

        List<ApplyOutcomeView> views = [];
        foreach (ApplyOperationDto row in rows)
        {
            if (!await CanViewAsync(user, row, cancellationToken).ConfigureAwait(false))
                continue;
            views.Add(await ToOutcomeAsync(row, idempotentReplay: false, user, cancellationToken).ConfigureAwait(false));
        }

        return new ApplyHistoryView
        {
            Items = views.Skip(proposalId.HasValue ? skip : 0).Take(take).ToArray(),
            Total = views.Count,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<ApplyOutcomeView> ReconcileApplyBookkeepingAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        ApplyOperationDto operation = await _applies.GetAsync(applyId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplyNotFoundException();

        if (!await CanViewAsync(user, operation, cancellationToken).ConfigureAwait(false))
            throw new ApplyNotFoundException();

        if (operation.Kind != ApplyOperationKinds.Apply)
            throw new ApplyValidationException("Only apply operations can reconcile bookkeeping.");

        ProposalDto? reconcileProposal = await _proposals.GetAsync(operation.ProposalId, cancellationToken)
            .ConfigureAwait(false);
        if (reconcileProposal is null)
            throw new ApplyNotFoundException();

        GenerationJobDto? reconcileJob = await _jobs.GetAsync(reconcileProposal.JobId, cancellationToken)
            .ConfigureAwait(false);
        string? reconcileBiFailure = await _businessAwareAuth
            .ValidateProposalReadAsync(reconcileProposal, reconcileJob, user, cancellationToken)
            .ConfigureAwait(false);
        if (reconcileBiFailure is not null)
            throw new ApplyNotFoundException();

        if (!await _access.CanUpdateAsync(user, operation.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new ApplyForbiddenException("Native Update permission is required to reconcile apply bookkeeping.");

        // Already successful → idempotent no-op (never rewrite content).
        if (operation.Outcome == ApplyOutcomes.Successful && !operation.BookkeepingIncomplete)
        {
            return await ToOutcomeAsync(operation, idempotentReplay: true, user, cancellationToken)
                .ConfigureAwait(false);
        }

        if (operation.Outcome != ApplyOutcomes.BookkeepingIncomplete && !operation.BookkeepingIncomplete)
        {
            throw new ApplyValidationException(
                $"Apply outcome '{operation.Outcome}' cannot be reconciled; expected BookkeepingIncomplete.");
        }

        IReadOnlyList<ApplyItemDto> applyItems = await _applies.ListItemsAsync(operation.Id, cancellationToken)
            .ConfigureAwait(false);
        List<ApplyItemDto> applied = applyItems
            .Where(i => i.ItemOutcome == ApplyItemOutcomes.Applied)
            .ToList();
        if (applied.Count == 0)
            throw new ApplyValidationException("Apply has no applied items to reconcile.");

        GenerationContentSnapshot content = await _contentReader
            .GetAsync(operation.ContentKey, NullIfEmpty(operation.Culture), cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ApplyValidationException("Document was not found.");

        foreach (ApplyItemDto item in applied)
        {
            content.PropertyValues.TryGetValue(item.PropertyAlias, out string? live);
            string liveHash = GenerationOutputValidator.HashValue(live);
            if (!string.Equals(liveHash, item.AfterValueHash, StringComparison.OrdinalIgnoreCase))
            {
                throw new ApplyConflictException(
                    $"Cannot reconcile: draft property '{item.PropertyAlias}' no longer matches the recorded applied value.");
            }
        }

        ProposalDto proposal = reconcileProposal;

        IReadOnlyList<ProposalItemDto> proposalItems = await _proposals
            .ListItemsAsync(proposal.Id, cancellationToken)
            .ConfigureAwait(false);

        // Proposal already Applied but apply row still incomplete → clear the incomplete flag only.
        if (proposal.State == ProposalStates.Applied)
        {
            operation.Outcome = ApplyOutcomes.Successful;
            operation.BookkeepingIncomplete = false;
            operation.FailureKind = string.Empty;
            operation.FailureMessageScrubbed = string.Empty;
            operation.CompletedUtc ??= DateTime.UtcNow;
            await _applies.UpdateOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
            return await ToOutcomeAsync(operation, idempotentReplay: true, user, cancellationToken)
                .ConfigureAwait(false);
        }

        if (!ProposalStates.IsReviewable(proposal.State))
        {
            throw new ApplyConflictException(
                $"Cannot reconcile: proposal state '{proposal.State}' is not reviewable and is not Applied.");
        }

        var nextItems = proposalItems.Select(CloneItem).ToList();
        HashSet<Guid> appliedProposalItemIds = applied.Select(i => i.ProposalItemId).ToHashSet();
        foreach (ProposalItemDto item in nextItems.Where(i => appliedProposalItemIds.Contains(i.Id)))
            item.ItemState = ProposalItemStates.Applied;

        operation.Outcome = ApplyOutcomes.Successful;
        operation.BookkeepingIncomplete = false;
        operation.FailureKind = string.Empty;
        operation.FailureMessageScrubbed = string.Empty;
        operation.CompletedUtc ??= DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(operation.AfterContentVersionId))
            operation.AfterContentVersionId = content.ContentVersionId;

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = ProposalAuditActions.ApplyBookkeepingReconciled,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = Truncate(
                $"reconcileApplyId={operation.Id:N};items={applied.Count};noContentWrite=true",
                1024),
        };

        bool completed = await _applies
            .TryCompleteApplyAsync(
                operation,
                applyItems,
                proposal.Id,
                operation.ProposalRevision,
                nextItems,
                audit,
                cancellationToken)
            .ConfigureAwait(false);

        if (!completed)
        {
            throw new ApplyConflictException(
                "Cannot reconcile: proposal revision or state changed; reload and retry or use Revert.");
        }

        return await ToOutcomeAsync(operation, idempotentReplay: false, user, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<(ProposalDto Proposal, IReadOnlyList<ProposalItemDto> Items, List<ApplyConflictView> Conflicts, bool CanApply, string? Blocking)>
        EvaluateAsync(
            Guid proposalId,
            int expectedRevision,
            IUser user,
            bool requireRevisionMatch,
            CancellationToken cancellationToken)
    {
        ProposalDto proposal = await _proposals.GetAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplyNotFoundException();

        if (!await UserMayAccessCultureAsync(user, proposal.Culture, cancellationToken).ConfigureAwait(false))
            throw new ApplyNotFoundException();

        if (!await _access.CanBrowseAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false)
            && !await _access.CanBrowseAsync(user, proposal.SiteRootKey, cancellationToken).ConfigureAwait(false))
        {
            throw new ApplyNotFoundException();
        }

        var conflicts = new List<ApplyConflictView>();
        string? blocking = null;
        bool canApply = true;

        if (!await _access.CanUpdateAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false))
        {
            canApply = false;
            blocking = "Native Update permission is required to apply.";
        }

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ProposalItemDto> items = await _proposals.ListItemsAsync(proposal.Id, cancellationToken)
            .ConfigureAwait(false);

        // Durable page-plan isolation: job type, prompt template version, and item markers.
        // Jobs may be retained away while the approved proposal remains — never fall through to draft apply.
        if (PagePlanApplyIsolation.IsPagePlanProposal(proposal, job, items))
        {
            canApply = false;
            blocking = PagePlanApplyIsolation.ApplyBlockedMessage;
        }

        string? biAuthFailure = await _businessAwareAuth
            .ValidateProposalReadAsync(proposal, job, user, cancellationToken)
            .ConfigureAwait(false);
        if (biAuthFailure is not null)
        {
            canApply = false;
            blocking ??= BusinessDiscoveryFailureCodes.UserMessage(biAuthFailure);
        }

        string? biStale = await _businessAwareAuth
            .EvaluateBusinessContextStaleReasonAsync(proposal, job, cancellationToken)
            .ConfigureAwait(false);
        if (biStale is not null)
        {
            conflicts.Add(new ApplyConflictView
            {
                Code = "business-context-stale",
                Message = "Business context changed since generation; regenerate and re-review.",
            });
        }

        if (canApply && _options.CurrentValue.RequireFourEyes)
        {
            Guid requester = job?.RequestedByPrincipalKey ?? Guid.Empty;
            if (requester != Guid.Empty && requester == user.Key)
            {
                canApply = false;
                blocking = "Four-eyes policy: the job requester cannot apply.";
            }
        }

        if (requireRevisionMatch && proposal.Revision != expectedRevision)
        {
            conflicts.Add(new ApplyConflictView
            {
                Code = "revision-mismatch",
                Message = "Proposal revision does not match. Reload and retry.",
            });
        }

        if (!ProposalStates.IsReviewable(proposal.State))
        {
            canApply = false;
            blocking ??= $"Proposal state '{proposal.State}' cannot be applied.";
        }

        GenerationContentSnapshot? content = await _contentReader
            .GetAsync(proposal.ContentKey, NullIfEmpty(proposal.Culture), cancellationToken)
            .ConfigureAwait(false);
        if (content is null)
        {
            conflicts.Add(new ApplyConflictView
            {
                Code = "content-missing",
                Message = "Document was not found in scope.",
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(proposal.ContentVersionId)
                && !string.Equals(proposal.ContentVersionId, content.ContentVersionId, StringComparison.Ordinal))
            {
                conflicts.Add(new ApplyConflictView
                {
                    Code = "content-version-mismatch",
                    Message = "Document version changed since the proposal was created.",
                });
            }

            SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
            int mappingRevision = await ResolveMappingRevisionAsync(proposal, content, cancellationToken)
                .ConfigureAwait(false);
            // Schema fingerprint and mapping revision are independent fences.
            if (mappingRevision != proposal.MappingRevision)
            {
                conflicts.Add(new ApplyConflictView
                {
                    Code = "mapping-revision-mismatch",
                    Message = "Semantic mapping revision changed; regenerate and re-review.",
                });
            }

            if (!string.IsNullOrWhiteSpace(proposal.SchemaFingerprint)
                && !string.Equals(proposal.SchemaFingerprint, snapshot.Fingerprint, StringComparison.Ordinal))
            {
                conflicts.Add(new ApplyConflictView
                {
                    Code = "schema-fingerprint-mismatch",
                    Message = "Document schema fingerprint changed; regenerate and re-review.",
                });
            }

            foreach (ProposalItemDto item in items.Where(i => i.ItemState == ProposalItemStates.Accepted))
            {
                content.PropertyValues.TryGetValue(item.PropertyAlias, out string? live);
                string liveHash = GenerationOutputValidator.HashValue(live);
                if (!string.Equals(liveHash, item.BeforeValueHash, StringComparison.OrdinalIgnoreCase))
                {
                    conflicts.Add(new ApplyConflictView
                    {
                        Code = "property-value-mismatch",
                        Message = $"Property '{item.PropertyAlias}' changed since generation.",
                        ProposalItemId = item.Id,
                        PropertyAlias = item.PropertyAlias,
                    });
                }
            }
        }

        return (proposal, items, conflicts, canApply, blocking);
    }

    private static void RevalidateAcceptedValue(ProposalItemDto item)
    {
        string value = item.ProposedValue ?? string.Empty;
        if (value.Length > ContentStudioPersistenceConstants.MaxProposedValueLength)
            throw new ApplyValidationException($"Accepted value for '{item.PropertyAlias}' exceeds maximum length.");

        ConstraintsSnapshot? constraints = TryParseConstraints(item.ConstraintsJson);
        if (constraints is null)
            return;

        int max = Math.Clamp(constraints.MaxChars ?? 2000, 1, ContentStudioPersistenceConstants.MaxProposedValueLength);
        if (value.Length > max)
            throw new ApplyValidationException($"Accepted value for '{item.PropertyAlias}' exceeds max length {max}.");
        if (constraints.Mandatory && string.IsNullOrWhiteSpace(value))
            throw new ApplyValidationException($"Accepted value for '{item.PropertyAlias}' is mandatory.");
    }

    private static ConstraintsSnapshot? TryParseConstraints(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "{}")
            return null;
        try
        {
            return JsonSerializer.Deserialize<ConstraintsSnapshot>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class ConstraintsSnapshot
    {
        public int? MaxChars { get; set; }
        public bool Mandatory { get; set; }
    }

    private async Task RefreshHealthAsync(IUser user, ProposalDto proposal, CancellationToken cancellationToken)
    {
        try
        {
            await _health.AssessAsync(
                    user,
                    proposal.ContentKey,
                    ContentAssessmentScope.Draft,
                    NullIfEmpty(proposal.Culture),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Health refresh after apply failed for {ContentKey}", proposal.ContentKey);
        }
    }

    private async Task SafePersistOutcomeAsync(ApplyOperationDto operation, CancellationToken cancellationToken)
    {
        try
        {
            await _applies.UpdateOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist BookkeepingIncomplete for apply {ApplyId}", operation.Id);
        }
    }

    private async Task<bool> CanViewAsync(IUser user, ApplyOperationDto op, CancellationToken cancellationToken)
    {
        if (!await UserMayAccessCultureAsync(user, op.Culture, cancellationToken).ConfigureAwait(false))
            return false;

        return await _access.CanBrowseAsync(user, op.ContentKey, cancellationToken).ConfigureAwait(false)
            || await _access.CanBrowseAsync(user, op.SiteRootKey, cancellationToken).ConfigureAwait(false);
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

    /// <summary>
    /// Idempotent apply lookups must authorize the persisted operation before returning any outcome.
    /// Unauthorized callers always receive <see cref="ApplyNotFoundException"/> (no existence disclosure).
    /// Authorized foreign-principal collisions may conflict only after Browse + business-aware checks succeed.
    /// </summary>
    private async Task AuthorizeIdempotentApplyReplayAsync(
        ApplyOperationDto operation,
        Guid proposalId,
        int expectedRevision,
        IUser user,
        bool allowForeignPrincipalConflict,
        CancellationToken cancellationToken)
    {
        // Authorize the persisted resource before any conflict/existence signal.
        if (!await CanViewAsync(user, operation, cancellationToken).ConfigureAwait(false))
            throw new ApplyNotFoundException();

        ProposalDto? proposal = await _proposals.GetAsync(operation.ProposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null)
            throw new ApplyNotFoundException();

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        string? biAuthFailure = await _businessAwareAuth
            .ValidateProposalReadAsync(proposal, job, user, cancellationToken)
            .ConfigureAwait(false);
        if (biAuthFailure is not null)
            throw new ApplyNotFoundException();

        if (operation.Kind != ApplyOperationKinds.Apply)
        {
            throw new ApplyConflictException(
                "The idempotency key is already associated with a different apply request.");
        }

        if (operation.PrincipalKey != user.Key)
        {
            // Scope/race: authorized callers may learn a foreign apply claimed the scope.
            // Unauthorized callers already returned NotFound above.
            if (allowForeignPrincipalConflict)
            {
                throw new ApplyConflictException(
                    "This proposal revision was already applied by another principal.");
            }

            throw new ApplyNotFoundException();
        }

        if (operation.ProposalId != proposalId
            || operation.ProposalRevision != expectedRevision
            || operation.ScopeKey != proposalId
            || operation.ScopeRevision != expectedRevision)
        {
            throw new ApplyConflictException(
                "The idempotency key is already associated with a different apply request.");
        }

        // Culture / website identity must still match the requested proposal and persisted operation.
        if (proposal.ContentKey != operation.ContentKey
            || proposal.SiteRootKey != operation.SiteRootKey
            || !string.Equals(proposal.Culture, operation.Culture, StringComparison.OrdinalIgnoreCase)
            || proposal.Id != proposalId)
        {
            throw new ApplyConflictException(
                "The idempotency key is already associated with a different apply request.");
        }

        // Current Update + four-eyes (do not trust the original apply snapshot).
        if (!await _access.CanUpdateAsync(user, operation.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new ApplyForbiddenException("Native Update permission is required to apply.");

        if (_options.CurrentValue.RequireFourEyes)
        {
            Guid requester = job?.RequestedByPrincipalKey ?? Guid.Empty;
            if (requester != Guid.Empty && requester == user.Key)
                throw new ApplyForbiddenException("Four-eyes policy: the job requester cannot apply.");
        }
    }

    private async Task<ApplyOutcomeView> ToOutcomeAsync(
        ApplyOperationDto op,
        bool idempotentReplay,
        IUser user,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ApplyItemDto> items = await _applies.ListItemsAsync(op.Id, cancellationToken).ConfigureAwait(false);
        bool revertAvailable = op.Kind == ApplyOperationKinds.Apply
            && op.Outcome is ApplyOutcomes.Successful or ApplyOutcomes.BookkeepingIncomplete
            && op.ValuesRetained
            && op.RevertAvailableUntilUtc is DateTime until
            && until > DateTime.UtcNow
            && op.LinkedOperationId == Guid.Empty;

        return new ApplyOutcomeView
        {
            ApplyId = op.Id,
            Kind = op.Kind,
            Outcome = op.Outcome,
            ProposalId = op.ProposalId,
            ProposalRevision = op.ProposalRevision,
            ContentKey = op.ContentKey,
            Culture = op.Culture,
            BeforeContentVersionId = op.BeforeContentVersionId,
            AfterContentVersionId = op.AfterContentVersionId,
            BookkeepingIncomplete = op.BookkeepingIncomplete,
            ValuesRetained = op.ValuesRetained,
            RevertAvailableUntilUtc = op.RevertAvailableUntilUtc,
            RevertAvailable = revertAvailable,
            CreatedUtc = op.CreatedUtc,
            CompletedUtc = op.CompletedUtc,
            FailureKind = string.IsNullOrEmpty(op.FailureKind) ? null : op.FailureKind,
            FailureMessage = string.IsNullOrEmpty(op.FailureMessageScrubbed) ? null : op.FailureMessageScrubbed,
            IdempotentReplay = idempotentReplay,
            Items = items.Select(i => new ApplyItemOutcomeView
            {
                Id = i.Id,
                ProposalItemId = i.ProposalItemId,
                PropertyAlias = i.PropertyAlias,
                Role = i.Role,
                Culture = i.Culture,
                ItemOutcome = i.ItemOutcome,
                BeforeValueHash = i.BeforeValueHash,
                AfterValueHash = i.AfterValueHash,
                HasRetainedValues = op.ValuesRetained && (i.BeforeValue is not null || i.AfterValue is not null),
            }).ToArray(),
        };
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

    internal static string NormalizeIdempotencyKey(string? key, Guid proposalId, int revision, Guid principalKey)
    {
        if (!string.IsNullOrWhiteSpace(key))
            return key.Trim();
        return $"apply:{proposalId:N}:{revision}:{principalKey:N}";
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
