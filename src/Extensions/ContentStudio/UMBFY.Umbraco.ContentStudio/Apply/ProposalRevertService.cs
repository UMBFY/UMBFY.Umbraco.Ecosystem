using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Apply;

public sealed class ProposalRevertService : IProposalRevertService
{
    private readonly IApplyStore _applies;
    private readonly IProposalStore _proposals;
    private readonly IGenerationJobStore _jobs;
    private readonly IContentStudioAccessService _access;
    private readonly IGenerationContentReader _contentReader;
    private readonly IContentStudioDraftWriter _draftWriter;
    private readonly IContentHealthAssessmentService _health;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly IBusinessCultureCatalog? _cultures;
    private readonly ILogger<ProposalRevertService> _logger;

    public ProposalRevertService(
        IApplyStore applies,
        IProposalStore proposals,
        IGenerationJobStore jobs,
        IContentStudioAccessService access,
        IGenerationContentReader contentReader,
        IContentStudioDraftWriter draftWriter,
        IContentHealthAssessmentService health,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<ProposalRevertService> logger,
        IBusinessCultureCatalog? cultures = null)
    {
        _applies = applies ?? throw new ArgumentNullException(nameof(applies));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _draftWriter = draftWriter ?? throw new ArgumentNullException(nameof(draftWriter));
        _health = health ?? throw new ArgumentNullException(nameof(health));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cultures = cultures;
    }

    public async Task<RevertAvailabilityView> GetAvailabilityAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ApplyOperationDto source = await LoadAuthorizedApplyAsync(applyId, user, cancellationToken).ConfigureAwait(false);
        return await BuildAvailabilityAsync(source, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RevertPreflightView> PreflightAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ApplyOperationDto source = await LoadAuthorizedApplyAsync(applyId, user, cancellationToken).ConfigureAwait(false);
        RevertAvailabilityView availability = await BuildAvailabilityAsync(source, cancellationToken).ConfigureAwait(false);

        string? blocking = null;
        bool canRevert = availability.Available;
        if (!await _access.CanUpdateAsync(user, source.ContentKey, cancellationToken).ConfigureAwait(false))
        {
            canRevert = false;
            blocking = "Native Update permission is required to revert.";
        }

        if (canRevert && _options.CurrentValue.RequireFourEyes)
        {
            ProposalDto? proposal = await _proposals.GetAsync(source.ProposalId, cancellationToken).ConfigureAwait(false);
            GenerationJobDto? job = proposal is null
                ? null
                : await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
            Guid requester = job?.RequestedByPrincipalKey ?? Guid.Empty;
            if (requester != Guid.Empty && requester == user.Key)
            {
                canRevert = false;
                blocking = "Four-eyes policy: the job requester cannot revert.";
            }
        }

        if (!availability.ValuesRetained)
        {
            canRevert = false;
            blocking ??= availability.UnavailableReason ?? "Applied values expired; revert is unavailable.";
        }

        if (availability.EligibleCount == 0)
        {
            canRevert = false;
            blocking ??= "No eligible fields remain to revert.";
        }

        return new RevertPreflightView
        {
            ApplyId = applyId,
            CanRevert = canRevert,
            DraftOnly = true,
            BlockingReason = blocking,
            Availability = availability,
        };
    }

    public async Task<ApplyOutcomeView> RevertAsync(
        Guid applyId,
        string? idempotencyKey,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        string key = NormalizeIdempotencyKey(idempotencyKey, applyId, user.Key);

        ApplyOperationDto? existing = await _applies.GetByIdempotencyKeyAsync(key, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            await AuthorizeIdempotentRevertReplayAsync(
                    existing,
                    applyId,
                    user,
                    allowForeignPrincipalConflict: false,
                    cancellationToken)
                .ConfigureAwait(false);
            return await ToOutcomeAsync(existing, idempotentReplay: true, cancellationToken).ConfigureAwait(false);
        }

        ApplyOperationDto? byScope = await _applies
            .GetByScopeAsync(ApplyOperationKinds.Revert, applyId, 0, cancellationToken)
            .ConfigureAwait(false);
        if (byScope is not null
            && byScope.Outcome is ApplyOutcomes.Successful or ApplyOutcomes.PartialSuccess or ApplyOutcomes.BookkeepingIncomplete)
        {
            await AuthorizeIdempotentRevertReplayAsync(
                    byScope,
                    applyId,
                    user,
                    allowForeignPrincipalConflict: true,
                    cancellationToken)
                .ConfigureAwait(false);
            return await ToOutcomeAsync(byScope, idempotentReplay: true, cancellationToken).ConfigureAwait(false);
        }

        RevertPreflightView preflight = await PreflightAsync(applyId, user, cancellationToken).ConfigureAwait(false);
        if (!preflight.CanRevert)
        {
            if (preflight.Availability.UnavailableReason == "expired"
                || string.Equals(preflight.BlockingReason, "Applied values expired; revert is unavailable.", StringComparison.Ordinal))
            {
                throw new ApplyRetentionExpiredException(preflight.BlockingReason ?? "Revert retention expired.");
            }

            throw new ApplyForbiddenException(preflight.BlockingReason ?? "Revert is not permitted.");
        }

        ApplyOperationDto source = await LoadAuthorizedApplyAsync(applyId, user, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ApplyItemDto> sourceItems = await _applies.ListItemsAsync(source.Id, cancellationToken)
            .ConfigureAwait(false);

        GenerationContentSnapshot content = await _contentReader
            .GetAsync(source.ContentKey, NullIfEmpty(source.Culture), cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ApplyValidationException("Document was not found.");

        var eligible = new List<ApplyItemDto>();
        var conflicts = new List<ApplyItemDto>();
        foreach (ApplyItemDto item in sourceItems.Where(i => i.ItemOutcome == ApplyItemOutcomes.Applied))
        {
            if (!source.ValuesRetained || item.BeforeValue is null)
            {
                conflicts.Add(CloneItem(item, ApplyItemOutcomes.RevertConflict));
                continue;
            }

            content.PropertyValues.TryGetValue(item.PropertyAlias, out string? live);
            string liveHash = GenerationOutputValidator.HashValue(live);
            if (!string.Equals(liveHash, item.AfterValueHash, StringComparison.OrdinalIgnoreCase))
            {
                conflicts.Add(CloneItem(item, ApplyItemOutcomes.RevertConflict));
                continue;
            }

            eligible.Add(item);
        }

        if (eligible.Count == 0)
            throw new ApplyConflictException("No eligible fields remain to revert; all conflict or lack retained values.");

        DateTime now = DateTime.UtcNow;
        var operation = new ApplyOperationDto
        {
            Id = Guid.NewGuid(),
            Kind = ApplyOperationKinds.Revert,
            ScopeKey = source.Id,
            ScopeRevision = 0,
            ProposalId = source.ProposalId,
            ProposalRevision = source.ProposalRevision,
            ContentKey = source.ContentKey,
            SiteRootKey = source.SiteRootKey,
            Culture = source.Culture,
            Segment = source.Segment,
            PrincipalKey = user.Key,
            BeforeContentVersionId = content.ContentVersionId,
            AfterContentVersionId = string.Empty,
            SchemaFingerprint = source.SchemaFingerprint,
            MappingRevision = source.MappingRevision,
            Outcome = ApplyOutcomes.InProgress,
            IdempotencyKey = key,
            LinkedOperationId = source.Id,
            ValuesRetained = true,
            RevertAvailableUntilUtc = null,
            BookkeepingIncomplete = false,
            CorrelationId = source.CorrelationId,
            CreatedUtc = now,
        };

        List<ApplyItemDto> revertItems = [];
        int order = 0;
        foreach (ApplyItemDto item in eligible)
        {
            revertItems.Add(new ApplyItemDto
            {
                Id = Guid.NewGuid(),
                ApplyId = operation.Id,
                ProposalItemId = item.ProposalItemId,
                PropertyTypeKey = item.PropertyTypeKey,
                PropertyAlias = item.PropertyAlias,
                Culture = item.Culture,
                Role = item.Role,
                BeforeValueHash = item.AfterValueHash,
                BeforeValue = item.AfterValue,
                AfterValueHash = item.BeforeValueHash,
                AfterValue = item.BeforeValue,
                ItemOutcome = ApplyItemOutcomes.Reverted,
                SortOrder = order++,
            });
        }

        foreach (ApplyItemDto conflict in conflicts)
        {
            revertItems.Add(new ApplyItemDto
            {
                Id = Guid.NewGuid(),
                ApplyId = operation.Id,
                ProposalItemId = conflict.ProposalItemId,
                PropertyTypeKey = conflict.PropertyTypeKey,
                PropertyAlias = conflict.PropertyAlias,
                Culture = conflict.Culture,
                Role = conflict.Role,
                BeforeValueHash = conflict.AfterValueHash,
                BeforeValue = null,
                AfterValueHash = conflict.AfterValueHash,
                AfterValue = null,
                ItemOutcome = ApplyItemOutcomes.RevertConflict,
                SortOrder = order++,
            });
        }

        bool inserted = await _applies.TryInsertInProgressAsync(operation, revertItems, cancellationToken)
            .ConfigureAwait(false);
        if (!inserted)
        {
            ApplyOperationDto? raced = await _applies.GetByIdempotencyKeyAsync(key, cancellationToken).ConfigureAwait(false)
                ?? await _applies.GetByScopeAsync(ApplyOperationKinds.Revert, source.Id, 0, cancellationToken)
                    .ConfigureAwait(false);
            if (raced is not null)
            {
                await AuthorizeIdempotentRevertReplayAsync(
                        raced,
                        source.Id,
                        user,
                        allowForeignPrincipalConflict: true,
                        cancellationToken)
                    .ConfigureAwait(false);
                return await ToOutcomeAsync(raced, idempotentReplay: true, cancellationToken).ConfigureAwait(false);
            }

            throw new ApplyConflictException("A concurrent revert claimed this apply.");
        }

        // Include conflicted properties at their live values. Umbraco ContentEditingService
        // treats the property list as authoritative for the update — omitting a conflicted
        // alias can clear a human edit during PartialSuccess revert.
        var properties = new List<PropertyValueModel>(eligible.Count + conflicts.Count);
        foreach (ApplyItemDto item in eligible)
        {
            properties.Add(new PropertyValueModel
            {
                Alias = item.PropertyAlias,
                Value = item.BeforeValue,
                Culture = NullIfEmpty(item.Culture) ?? NullIfEmpty(source.Culture),
                Segment = NullIfEmpty(source.Segment),
            });
        }

        foreach (ApplyItemDto conflict in conflicts)
        {
            content.PropertyValues.TryGetValue(conflict.PropertyAlias, out string? live);
            properties.Add(new PropertyValueModel
            {
                Alias = conflict.PropertyAlias,
                Value = live,
                Culture = NullIfEmpty(conflict.Culture) ?? NullIfEmpty(source.Culture),
                Segment = NullIfEmpty(source.Segment),
            });
        }

        var updateModel = new ContentUpdateModel
        {
            Properties = properties,
        };

        ContentStudioDraftWriteResult write;
        try
        {
            write = await _draftWriter
                .UpdateDraftAsync(source.ContentKey, updateModel, user.Key, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            operation.Outcome = ApplyOutcomes.Failed;
            operation.FailureKind = "draft-save-exception";
            operation.FailureMessageScrubbed = Truncate(ex.Message, ContentStudioPersistenceConstants.MaxFailureMessageLength);
            operation.CompletedUtc = DateTime.UtcNow;
            await _applies.UpdateOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
            throw new ApplyValidationException("Draft revert save failed; no fields reverted.");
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
            throw new ApplyValidationException("Draft revert save failed; no fields reverted.");
        }

        operation.AfterContentVersionId = write.AfterContentVersionId ?? string.Empty;
        operation.Outcome = conflicts.Count > 0 ? ApplyOutcomes.PartialSuccess : ApplyOutcomes.Successful;
        operation.CompletedUtc = DateTime.UtcNow;

        List<ProposalItemDto>? proposalItems = null;
        ProposalDto? proposal = await _proposals.GetAsync(source.ProposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is not null)
        {
            IReadOnlyList<ProposalItemDto> current = await _proposals.ListItemsAsync(proposal.Id, cancellationToken)
                .ConfigureAwait(false);
            proposalItems = current.Select(CloneProposalItem).ToList();
            HashSet<Guid> revertedIds = eligible.Select(e => e.ProposalItemId).ToHashSet();
            HashSet<Guid> conflictIds = conflicts.Select(c => c.ProposalItemId).ToHashSet();
            foreach (ProposalItemDto item in proposalItems)
            {
                if (revertedIds.Contains(item.Id))
                    item.ItemState = ProposalItemStates.Reverted;
                else if (conflictIds.Contains(item.Id))
                    item.ItemState = ProposalItemStates.RevertConflict;
            }
        }

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = ProposalAuditActions.Reverted,
            JobId = proposal?.JobId ?? Guid.Empty,
            CorrelationId = source.CorrelationId,
            Detail = Truncate(
                $"revertId={operation.Id:N};sourceApply={source.Id:N};eligible={eligible.Count};conflicts={conflicts.Count}",
                1024),
        };

        try
        {
            await _applies.TryCompleteRevertAsync(
                    operation,
                    revertItems,
                    source.Id,
                    proposal?.Id,
                    proposalItems,
                    audit,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Revert bookkeeping failed after draft save for apply {ApplyId}", source.Id);
            operation.Outcome = ApplyOutcomes.BookkeepingIncomplete;
            operation.BookkeepingIncomplete = true;
            operation.FailureKind = "bookkeeping-failed";
            operation.FailureMessageScrubbed = Truncate(ex.Message, ContentStudioPersistenceConstants.MaxFailureMessageLength);
            try
            {
                await _applies.UpdateOutcomeAsync(operation, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception persistEx)
            {
                _logger.LogError(persistEx, "Failed to persist BookkeepingIncomplete for revert {RevertId}", operation.Id);
            }

            // Best-effort: link the source apply so availability / history treat the draft restore as claimed.
            // Does not claim shared-transaction atomicity with Umbraco content.
            try
            {
                source.LinkedOperationId = operation.Id;
                await _applies.UpdateOutcomeAsync(source, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception linkEx)
            {
                _logger.LogError(
                    linkEx,
                    "Failed to link source apply {ApplyId} after BookkeepingIncomplete revert {RevertId}",
                    source.Id,
                    operation.Id);
            }
        }

        try
        {
            await _health.AssessAsync(
                    user,
                    source.ContentKey,
                    ContentAssessmentScope.Draft,
                    NullIfEmpty(source.Culture),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Health refresh after revert failed for {ContentKey}", source.ContentKey);
        }

        return await ToOutcomeAsync(operation, idempotentReplay: false, cancellationToken).ConfigureAwait(false);
    }

    public Task<int> PurgeExpiredValuesAsync(CancellationToken cancellationToken = default) =>
        _applies.PurgeExpiredValuesAsync(
            DateTime.UtcNow,
            _options.CurrentValue.EffectiveRetentionBatchSize,
            cancellationToken);

    private async Task<ApplyOperationDto> LoadAuthorizedApplyAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken)
    {
        ApplyOperationDto op = await _applies.GetAsync(applyId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplyNotFoundException();
        if (op.Kind != ApplyOperationKinds.Apply)
            throw new ApplyValidationException("Only apply operations can be reverted.");
        if (!await UserMayAccessCultureAsync(user, op.Culture, cancellationToken).ConfigureAwait(false))
            throw new ApplyNotFoundException();
        if (!await _access.CanBrowseAsync(user, op.ContentKey, cancellationToken).ConfigureAwait(false)
            && !await _access.CanBrowseAsync(user, op.SiteRootKey, cancellationToken).ConfigureAwait(false))
        {
            throw new ApplyNotFoundException();
        }

        return op;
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

    private async Task<RevertAvailabilityView> BuildAvailabilityAsync(
        ApplyOperationDto source,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ApplyItemDto> items = await _applies.ListItemsAsync(source.Id, cancellationToken)
            .ConfigureAwait(false);

        // Prefer the source link when present; also treat any revert-scope claim (including
        // BookkeepingIncomplete / InProgress after a draft restore) as already-reverted so the UI
        // does not offer a second revert when package linkage failed after the draft write.
        ApplyOperationDto? existingRevert = await _applies
            .GetByScopeAsync(ApplyOperationKinds.Revert, source.Id, 0, cancellationToken)
            .ConfigureAwait(false);
        if (source.LinkedOperationId != Guid.Empty
            || (existingRevert is not null
                && existingRevert.Outcome is ApplyOutcomes.Successful
                    or ApplyOutcomes.PartialSuccess
                    or ApplyOutcomes.BookkeepingIncomplete
                    or ApplyOutcomes.InProgress))
        {
            return new RevertAvailabilityView
            {
                ApplyId = source.Id,
                Available = false,
                ValuesRetained = source.ValuesRetained,
                RevertAvailableUntilUtc = source.RevertAvailableUntilUtc,
                UnavailableReason = "already-reverted",
                EligibleCount = 0,
                ConflictCount = 0,
                Fields = [],
            };
        }

        if (source.Outcome is not (ApplyOutcomes.Successful or ApplyOutcomes.BookkeepingIncomplete))
        {
            return new RevertAvailabilityView
            {
                ApplyId = source.Id,
                Available = false,
                ValuesRetained = source.ValuesRetained,
                RevertAvailableUntilUtc = source.RevertAvailableUntilUtc,
                UnavailableReason = "apply-not-successful",
                EligibleCount = 0,
                ConflictCount = 0,
                Fields = [],
            };
        }

        if (!source.ValuesRetained
            || source.RevertAvailableUntilUtc is not DateTime until
            || until <= DateTime.UtcNow)
        {
            return new RevertAvailabilityView
            {
                ApplyId = source.Id,
                Available = false,
                ValuesRetained = false,
                RevertAvailableUntilUtc = source.RevertAvailableUntilUtc,
                UnavailableReason = "expired",
                EligibleCount = 0,
                ConflictCount = items.Count,
                Fields = items.Select(i => new RevertFieldView
                {
                    ApplyItemId = i.Id,
                    PropertyAlias = i.PropertyAlias,
                    Role = i.Role,
                    Eligible = false,
                    Conflict = false,
                    Reason = "expired",
                }).ToArray(),
            };
        }

        GenerationContentSnapshot? content = await _contentReader
            .GetAsync(source.ContentKey, NullIfEmpty(source.Culture), cancellationToken)
            .ConfigureAwait(false);

        var fields = new List<RevertFieldView>();
        int eligible = 0;
        int conflict = 0;
        foreach (ApplyItemDto item in items.Where(i => i.ItemOutcome == ApplyItemOutcomes.Applied))
        {
            if (content is null || item.BeforeValue is null)
            {
                conflict++;
                fields.Add(new RevertFieldView
                {
                    ApplyItemId = item.Id,
                    PropertyAlias = item.PropertyAlias,
                    Role = item.Role,
                    Eligible = false,
                    Conflict = true,
                    Reason = "missing-value",
                });
                continue;
            }

            content.PropertyValues.TryGetValue(item.PropertyAlias, out string? live);
            string liveHash = GenerationOutputValidator.HashValue(live);
            bool matches = string.Equals(liveHash, item.AfterValueHash, StringComparison.OrdinalIgnoreCase);
            if (matches)
                eligible++;
            else
                conflict++;

            fields.Add(new RevertFieldView
            {
                ApplyItemId = item.Id,
                PropertyAlias = item.PropertyAlias,
                Role = item.Role,
                Eligible = matches,
                Conflict = !matches,
                Reason = matches ? null : "value-changed",
            });
        }

        return new RevertAvailabilityView
        {
            ApplyId = source.Id,
            Available = eligible > 0,
            ValuesRetained = true,
            RevertAvailableUntilUtc = source.RevertAvailableUntilUtc,
            UnavailableReason = eligible == 0 ? "all-conflict" : null,
            EligibleCount = eligible,
            ConflictCount = conflict,
            Fields = fields,
        };
    }

    private async Task<ApplyOutcomeView> ToOutcomeAsync(
        ApplyOperationDto op,
        bool idempotentReplay,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ApplyItemDto> items = await _applies.ListItemsAsync(op.Id, cancellationToken).ConfigureAwait(false);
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
            RevertAvailable = false,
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

    /// <summary>
    /// Idempotent revert lookups authorize the persisted revert before returning any outcome.
    /// </summary>
    private async Task AuthorizeIdempotentRevertReplayAsync(
        ApplyOperationDto operation,
        Guid sourceApplyId,
        IUser user,
        bool allowForeignPrincipalConflict,
        CancellationToken cancellationToken)
    {
        // Authorize the persisted resource before any conflict/existence signal.
        if (!await UserMayAccessCultureAsync(user, operation.Culture, cancellationToken).ConfigureAwait(false))
            throw new ApplyNotFoundException();

        if (!await _access.CanBrowseAsync(user, operation.ContentKey, cancellationToken).ConfigureAwait(false)
            && !await _access.CanBrowseAsync(user, operation.SiteRootKey, cancellationToken).ConfigureAwait(false))
        {
            throw new ApplyNotFoundException();
        }

        if (operation.Kind != ApplyOperationKinds.Revert)
        {
            throw new ApplyConflictException(
                "The idempotency key is already associated with a different revert request.");
        }

        if (operation.PrincipalKey != user.Key)
        {
            if (allowForeignPrincipalConflict)
            {
                throw new ApplyConflictException(
                    "This apply was already reverted by another principal.");
            }

            throw new ApplyNotFoundException();
        }

        if (operation.ScopeKey != sourceApplyId
            || (operation.LinkedOperationId != Guid.Empty && operation.LinkedOperationId != sourceApplyId))
        {
            throw new ApplyConflictException(
                "The idempotency key is already associated with a different revert request.");
        }

        if (!await _access.CanUpdateAsync(user, operation.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new ApplyForbiddenException("Native Update permission is required to revert.");

        if (_options.CurrentValue.RequireFourEyes)
        {
            ProposalDto? proposal = await _proposals.GetAsync(operation.ProposalId, cancellationToken).ConfigureAwait(false);
            GenerationJobDto? job = proposal is null
                ? null
                : await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
            Guid requester = job?.RequestedByPrincipalKey ?? Guid.Empty;
            if (requester != Guid.Empty && requester == user.Key)
                throw new ApplyForbiddenException("Four-eyes policy: the job requester cannot revert.");
        }
    }

    internal static string NormalizeIdempotencyKey(string? key, Guid applyId, Guid principalKey)
    {
        if (!string.IsNullOrWhiteSpace(key))
            return key.Trim();
        return $"revert:{applyId:N}:{principalKey:N}";
    }

    private static ApplyItemDto CloneItem(ApplyItemDto item, string outcome) =>
        new()
        {
            Id = item.Id,
            ApplyId = item.ApplyId,
            ProposalItemId = item.ProposalItemId,
            PropertyTypeKey = item.PropertyTypeKey,
            PropertyAlias = item.PropertyAlias,
            Culture = item.Culture,
            Role = item.Role,
            BeforeValueHash = item.BeforeValueHash,
            BeforeValue = item.BeforeValue,
            AfterValueHash = item.AfterValueHash,
            AfterValue = item.AfterValue,
            ItemOutcome = outcome,
            SortOrder = item.SortOrder,
        };

    private static ProposalItemDto CloneProposalItem(ProposalItemDto source) =>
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
