using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

public sealed class PagePlanningService : IPagePlanningService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly IComponentIntelligenceService _components;
    private readonly IGenerationJobStore _jobs;
    private readonly IGenerationJobService _jobService;
    private readonly IProposalStore _proposals;
    private readonly IAiConnectionStore _connections;
    private readonly IContentStudioAccessService _access;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;

    public PagePlanningService(
        IComponentIntelligenceService components,
        IGenerationJobStore jobs,
        IGenerationJobService jobService,
        IProposalStore proposals,
        IAiConnectionStore connections,
        IContentStudioAccessService access,
        IOptionsMonitor<ContentStudioAiJobsOptions> options)
    {
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _jobService = jobService ?? throw new ArgumentNullException(nameof(jobService));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<GenerationJobView> StartAsync(
        PagePlanSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();

        if (request.SiteRootKey == Guid.Empty)
            throw new PagePlanningValidationException("Site root is required.");
        if (request.TargetDocumentTypeKey == Guid.Empty)
            throw new PagePlanningValidationException("Target document type is required.");
        if (request.ProviderConnectionId == Guid.Empty)
            throw new PagePlanningValidationException("AI connection is required.");
        if (string.IsNullOrWhiteSpace(request.Brief) && string.IsNullOrWhiteSpace(request.PageObjective))
            throw new PagePlanningValidationException("Provide a page brief or objective.");

        string intent = NormalizeIntent(request.IntentKind);
        if (intent == PagePlanIntentKinds.NewPage && request.ParentDocumentKey is null)
            throw new PagePlanningValidationException("New page plans require an authorized parent document.");
        if (intent == PagePlanIntentKinds.ImproveExisting && request.ExistingDocumentKey is null)
            throw new PagePlanningValidationException("Improve-existing plans require an existing document.");

        if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have Browse access to the selected website.");

        Guid authorityKey = intent == PagePlanIntentKinds.ImproveExisting
            ? request.ExistingDocumentKey!.Value
            : request.ParentDocumentKey!.Value;
        if (!await _access.CanBrowseAsync(user, authorityKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have Browse access to the authorized parent or document.");
        if (!await _access.CanUpdateAsync(user, authorityKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have Update access required to plan content changes.");

        if (request.ReferenceDocumentKey is Guid reference && reference != Guid.Empty
            && !await _access.CanBrowseAsync(user, reference, cancellationToken).ConfigureAwait(false))
        {
            throw new PagePlanningForbiddenException("You do not have Browse access to the reference page.");
        }

        ScopedComponentIntelligenceCatalogue scoped;
        try
        {
            scoped = await _components.GetScopedCatalogueAsync(
                    user,
                    new ScopedComponentIntelligenceRequest
                    {
                        SiteRootKey = request.SiteRootKey,
                        Culture = request.Culture?.Trim() ?? string.Empty,
                        ParentDocumentKey = request.ParentDocumentKey,
                        TargetDocumentTypeKey = request.TargetDocumentTypeKey,
                        TargetPropertyTypeKey = request.TargetPropertyTypeKey,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ComponentIntelligenceForbiddenException ex)
        {
            throw new PagePlanningForbiddenException(ex.Message);
        }
        catch (ComponentIntelligenceValidationException ex)
        {
            throw new PagePlanningValidationException(ex.Message);
        }

        if (scoped.AllowedComponents.Count == 0 || scoped.CompositionProperties.Count == 0)
            throw new PagePlanningValidationException("No allowed components are available for the selected scope.");

        if (!string.IsNullOrWhiteSpace(request.SchemaFingerprint)
            && !string.Equals(request.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal))
        {
            throw new PagePlanningValidationException("Schema fingerprint changed. Refresh Component Intelligence and try again.");
        }

        AiConnectionDto connection = await _connections
                .GetConnectionAsync(request.ProviderConnectionId, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("AI connection was not found.");

        request.IntentKind = intent;
        request.SchemaFingerprint = scoped.SchemaFingerprint;
        request.Culture = string.IsNullOrWhiteSpace(request.Culture) ? scoped.Culture : request.Culture.Trim();
        request.ProviderId = string.IsNullOrWhiteSpace(request.ProviderId) ? connection.ProviderId : request.ProviderId.Trim();
        request.ModelId = string.IsNullOrWhiteSpace(request.ModelId) ? connection.ModelId : request.ModelId.Trim();

        string idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? DeriveIdempotencyKey(user.Key, request)
            : request.IdempotencyKey.Trim();
        if (idempotencyKey.Length > 128)
            throw new PagePlanningValidationException("Idempotency key must be 128 characters or fewer.");

        GenerationJobDto? existing = await _jobs.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            GenerationJobView? view = await _jobService.GetAuthorizedAsync(existing.Id, user, cancellationToken)
                .ConfigureAwait(false);
            if (view is not null)
                return view;
        }

        DateTime now = DateTime.UtcNow;
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Queued,
            Revision = 1,
            SiteRootKey = request.SiteRootKey,
            ContentKey = request.ExistingDocumentKey ?? request.ParentDocumentKey ?? Guid.Empty,
            Culture = request.Culture ?? string.Empty,
            Segment = string.Empty,
            ScopeKind = intent == PagePlanIntentKinds.NewPage ? "Create" : "Improve",
            JobType = PagePlanJobTypes.PagePlan,
            RequestedRolesJson = "[]",
            JobContextJson = JsonSerializer.Serialize(request, JsonOptions),
            BriefText = Truncate(request.Brief, 4000),
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = string.Empty,
            ProviderConnectionId = request.ProviderConnectionId,
            ProviderId = connection.ProviderId,
            ModelId = connection.ModelId ?? string.Empty,
            PromptTemplateVersion = PagePlanPromptTemplates.Version,
            IdempotencyKey = idempotencyKey,
            AttemptCount = 0,
            MaxAttempts = _options.CurrentValue.EffectiveMaxAttempts,
            DeadlineUtc = now.AddHours(24),
            LeaseOwner = string.Empty,
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            CancelRequestedBy = Guid.Empty,
            EstimatedTokens = 800,
            ActualTokens = 0,
            UsageEstimated = true,
            SchemaFingerprint = scoped.SchemaFingerprint,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(_options.CurrentValue.EffectiveRetentionDays),
        };

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = now,
            ActorKey = user.Key,
            Action = GenerationJobAuditActions.JobRequested,
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = $"page-plan;intent={intent};docType={request.TargetDocumentTypeKey:N}",
        };

        GenerationJobCreateResult created = await _jobs.CreateAsync(job, audit, cancellationToken).ConfigureAwait(false);
        return GenerationJobService.ToView(created.Job);
    }

    public async Task<GenerationJobView?> GetJobAsync(
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();
        GenerationJobView? view = await _jobService.GetAuthorizedAsync(jobId, user, cancellationToken).ConfigureAwait(false);
        if (view is null || !string.Equals(view.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal))
            return null;
        return view;
    }

    public async Task<GenerationJobView> CancelJobAsync(
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();
        _ = await GetJobAsync(jobId, user, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("Page-plan job was not found.");
        return await _jobService.CancelAsync(jobId, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PagePlanView?> GetPlanAsync(
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();

        ProposalDto? proposal = await _proposals.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null)
            return null;
        if (!await _access.CanBrowseAsync(user, proposal.SiteRootKey, cancellationToken).ConfigureAwait(false))
            return null;

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        if (job is null || !string.Equals(job.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal))
            return null;

        PagePlanDocument? plan = await ReadPlanAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (plan is not null
            && !string.IsNullOrWhiteSpace(job.SchemaFingerprint)
            && !string.Equals(plan.SchemaFingerprint, job.SchemaFingerprint, StringComparison.Ordinal))
        {
            plan = plan with { LifecycleState = PagePlanLifecycleStates.Stale };
        }

        return new PagePlanView
        {
            JobId = proposal.JobId,
            ProposalId = proposal.Id,
            ProposalRevision = proposal.Revision,
            JobState = job.State,
            Plan = plan,
            FailureKind = string.IsNullOrEmpty(job.FailureKind) ? null : job.FailureKind,
            FailureMessage = string.IsNullOrEmpty(job.FailureMessageScrubbed) ? null : job.FailureMessageScrubbed,
        };
    }

    public async Task<PagePlanView> ValidateEditAsync(
        PagePlanEditRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();

        (ProposalDto proposal, GenerationJobDto job, PagePlanDocument current, PagePlanSubmitRequest submit) =
            await LoadEditableAsync(request.ProposalId, user, cancellationToken).ConfigureAwait(false);

        ScopedComponentIntelligenceCatalogue scoped = await _components.GetScopedCatalogueAsync(
                user,
                new ScopedComponentIntelligenceRequest
                {
                    SiteRootKey = submit.SiteRootKey,
                    Culture = submit.Culture ?? string.Empty,
                    ParentDocumentKey = submit.ParentDocumentKey,
                    TargetDocumentTypeKey = submit.TargetDocumentTypeKey,
                    TargetPropertyTypeKey = submit.TargetPropertyTypeKey,
                },
                cancellationToken)
            .ConfigureAwait(false);

        var candidate = new PagePlanDocument
        {
            LifecycleState = PagePlanLifecycleStates.ReadyForReview,
            SchemaFingerprint = scoped.SchemaFingerprint,
            SiteRootKey = current.SiteRootKey,
            Culture = current.Culture,
            IntentKind = current.IntentKind,
            PageName = current.PageName,
            PageObjective = current.PageObjective,
            TargetAudience = current.TargetAudience,
            SeoIntent = current.SeoIntent,
            TargetDocumentTypeKey = current.TargetDocumentTypeKey,
            TargetPropertyTypeKey = current.TargetPropertyTypeKey,
            TargetDataTypeKey = current.TargetDataTypeKey,
            ParentDocumentKey = current.ParentDocumentKey,
            ExistingDocumentKey = current.ExistingDocumentKey,
            ReferenceDocumentKey = current.ReferenceDocumentKey,
            ExecutableComposition = false,
            Sections = request.Sections,
            ValidationWarnings = [],
            UnresolvedRequirements = current.UnresolvedRequirements,
        };

        PagePlanValidationResult validation = PagePlanValidator.ValidateDocument(candidate, submit, scoped);
        if (!validation.Accepted || validation.Plan is null)
        {
            throw new PagePlanningValidationException(
                validation.Errors.FirstOrDefault() ?? "Edited page plan failed validation.");
        }

        IReadOnlyList<ProposalItemDto> items =
            await _proposals.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        ProposalItemDto? planItem = items.FirstOrDefault(i =>
            string.Equals(i.Role, PagePlanningJobExecutor.PlanItemRole, StringComparison.Ordinal));
        if (planItem is null)
            throw new PagePlanningValidationException("Page plan proposal item is missing.");

        planItem.ConstraintsJson = JsonSerializer.Serialize(validation.Plan, JsonOptions);
        planItem.Rationale = Truncate(validation.Plan.SeoIntent, 512);
        planItem.ProposedValue = Truncate(validation.Plan.PageObjective, ContentStudioPersistenceConstants.MaxProposedValueLength);

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = "page-plan.edited",
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = $"sections={validation.Plan.Sections.Count};executable={validation.Plan.ExecutableComposition}",
        };

        bool persisted = await _proposals.TryApplyDecisionsAsync(
                proposal.Id,
                proposal.Revision,
                proposal.State,
                items,
                audit,
                cancellationToken)
            .ConfigureAwait(false);
        if (!persisted)
            throw new PagePlanningValidationException("The page plan was updated concurrently. Reload and try again.");

        ProposalDto? refreshed = await _proposals.GetAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        return new PagePlanView
        {
            JobId = job.Id,
            ProposalId = proposal.Id,
            ProposalRevision = refreshed?.Revision ?? proposal.Revision + 1,
            JobState = job.State,
            Plan = validation.Plan,
        };
    }

    public async Task<PagePlanView> ApproveAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();

        (ProposalDto proposal, GenerationJobDto job, PagePlanDocument current, PagePlanSubmitRequest submit) =
            await LoadEditableAsync(proposalId, user, cancellationToken).ConfigureAwait(false);
        if (proposal.Revision != expectedRevision)
            throw new PagePlanningValidationException("The page plan was updated concurrently. Reload and try again.");

        ScopedComponentIntelligenceCatalogue scoped = await _components.GetScopedCatalogueAsync(
                user,
                new ScopedComponentIntelligenceRequest
                {
                    SiteRootKey = submit.SiteRootKey,
                    Culture = submit.Culture ?? string.Empty,
                    ParentDocumentKey = submit.ParentDocumentKey,
                    TargetDocumentTypeKey = submit.TargetDocumentTypeKey,
                    TargetPropertyTypeKey = submit.TargetPropertyTypeKey,
                },
                cancellationToken)
            .ConfigureAwait(false);

        PagePlanValidationResult validation = PagePlanValidator.ValidateDocument(
            current with { LifecycleState = PagePlanLifecycleStates.Approved },
            submit,
            scoped);
        if (!validation.Accepted || validation.Plan is null)
        {
            throw new PagePlanningValidationException(
                validation.Errors.FirstOrDefault() ?? "Page plan cannot be approved until validation succeeds.");
        }

        PagePlanDocument approved = validation.Plan with { LifecycleState = PagePlanLifecycleStates.Approved };

        IReadOnlyList<ProposalItemDto> items =
            await _proposals.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        foreach (ProposalItemDto item in items)
        {
            if (!string.Equals(item.Role, PagePlanningJobExecutor.PlanItemRole, StringComparison.Ordinal))
                continue;
            item.ConstraintsJson = JsonSerializer.Serialize(approved, JsonOptions);
            item.ItemState = ProposalItemStates.Accepted;
            item.Decision = ProposalItemStates.Accepted;
            item.DecidedBy = user.Key;
        }

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = ProposalAuditActions.AcceptAll,
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = "page-plan.approved;no-content-write",
        };

        bool persisted = await _proposals.TryApplyDecisionsAsync(
                proposal.Id,
                expectedRevision,
                ProposalStates.PartiallyAccepted,
                items,
                audit,
                cancellationToken)
            .ConfigureAwait(false);
        if (!persisted)
            throw new PagePlanningValidationException("The page plan was updated concurrently. Reload and try again.");

        ProposalDto? refreshed = await _proposals.GetAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        return new PagePlanView
        {
            JobId = job.Id,
            ProposalId = proposal.Id,
            ProposalRevision = refreshed?.Revision ?? expectedRevision + 1,
            JobState = job.State,
            Plan = approved,
        };
    }

    private async Task<(ProposalDto Proposal, GenerationJobDto Job, PagePlanDocument Plan, PagePlanSubmitRequest Submit)>
        LoadEditableAsync(Guid proposalId, IUser user, CancellationToken cancellationToken)
    {
        ProposalDto proposal = await _proposals.GetAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("Page plan proposal was not found.");
        if (!await _access.CanBrowseAsync(user, proposal.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have Browse access to this page plan.");
        if (!ProposalStates.IsReviewable(proposal.State))
            throw new PagePlanningValidationException($"Proposal state '{proposal.State}' does not allow edits.");

        GenerationJobDto job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("Owning page-plan job was not found.");
        if (!string.Equals(job.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal))
            throw new PagePlanningValidationException("Proposal is not a page plan.");

        PagePlanSubmitRequest submit = PagePlanningJobExecutor.DeserializeRequest(job.JobContextJson)
            ?? throw new PagePlanningValidationException("Page-plan job context is missing.");

        PagePlanDocument plan = await ReadPlanAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("Stored page plan payload is missing.");

        return (proposal, job, plan, submit);
    }

    private async Task<PagePlanDocument?> ReadPlanAsync(Guid proposalId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ProposalItemDto> items =
            await _proposals.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        ProposalItemDto? planItem = items.FirstOrDefault(i =>
            string.Equals(i.Role, PagePlanningJobExecutor.PlanItemRole, StringComparison.Ordinal));
        if (planItem is null || string.IsNullOrWhiteSpace(planItem.ConstraintsJson))
            return null;
        try
        {
            return JsonSerializer.Deserialize<PagePlanDocument>(planItem.ConstraintsJson, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void EnsureJobsEnabled()
    {
        if (!_options.CurrentValue.Enabled)
            throw new PagePlanningValidationException("Generation jobs are disabled for this deployment.");
    }

    private static string NormalizeIntent(string? intent)
    {
        if (string.Equals(intent, PagePlanIntentKinds.ImproveExisting, StringComparison.OrdinalIgnoreCase))
            return PagePlanIntentKinds.ImproveExisting;
        return PagePlanIntentKinds.NewPage;
    }

    private static string DeriveIdempotencyKey(Guid userKey, PagePlanSubmitRequest request)
    {
        string raw = string.Join(
            '|',
            userKey.ToString("N"),
            request.SiteRootKey.ToString("N"),
            request.TargetDocumentTypeKey.ToString("N"),
            request.ParentDocumentKey?.ToString("N") ?? string.Empty,
            request.ExistingDocumentKey?.ToString("N") ?? string.Empty,
            request.IntentKind,
            request.PageName?.Trim() ?? string.Empty,
            request.Brief?.Trim() ?? string.Empty,
            request.ProviderConnectionId.ToString("N"));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
