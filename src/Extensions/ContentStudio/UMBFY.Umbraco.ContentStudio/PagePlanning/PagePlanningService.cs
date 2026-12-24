using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.DataProtection;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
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
    private readonly IContextIntelligenceAssembler _contextIntelligence;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IBusinessAwareProposalAuthorization _proposalAuth;
    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IGenerationContentReader _contentReader;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly IAiKeyRingHealthService _keyRing;
    private readonly IDataProtector _confirmationProtector;

    public PagePlanningService(
        IComponentIntelligenceService components,
        IGenerationJobStore jobs,
        IGenerationJobService jobService,
        IProposalStore proposals,
        IAiConnectionStore connections,
        IContentStudioAccessService access,
        IContextIntelligenceAssembler contextIntelligence,
        BusinessDiscoveryAuthorizationGuard authorization,
        IBusinessAwareProposalAuthorization proposalAuth,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IGenerationContentReader contentReader,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        IAiKeyRingHealthService keyRing,
        IDataProtectionProvider dataProtection)
    {
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _jobService = jobService ?? throw new ArgumentNullException(nameof(jobService));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _contextIntelligence = contextIntelligence ?? throw new ArgumentNullException(nameof(contextIntelligence));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _proposalAuth = proposalAuth ?? throw new ArgumentNullException(nameof(proposalAuth));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));
        ArgumentNullException.ThrowIfNull(dataProtection);
        _confirmationProtector = dataProtection.CreateProtector(PagePlanConfirmation.Purpose);
    }

    public PagePlanCapabilitiesView GetCapabilities() =>
        new()
        {
            ImproveExistingEnabled = PagePlanImproveExistingPolicy.Enabled,
            ImproveExistingStatus = PagePlanImproveExistingPolicy.Status,
            ImproveExistingMessage = PagePlanImproveExistingPolicy.Message,
        };

    public async Task<GenerationJobEstimate> EstimateAsync(
        PagePlanEstimateRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();

        PagePlanSubmitRequest submit = ToSubmit(request);
        (ScopedComponentIntelligenceCatalogue scoped, AiConnectionDto connection) =
            await PrepareAuthorizedRequestAsync(submit, user, cancellationToken).ConfigureAwait(false);
        (_, string catalogueFingerprint) = PagePlanPlanningCatalogue.Build(scoped, submit);
        ContextIntelligenceJobContext? business = submit.IncludeBusinessContext
            ? await FreezeBusinessContextAsync(submit, scoped, user, cancellationToken).ConfigureAwait(false)
            : null;
        int estimated = EstimateUsage(submit, scoped);
        await EnsureConfirmationKeyRingAsync(cancellationToken).ConfigureAwait(false);
        DateTime issuedUtc = DateTime.UtcNow;
        DateTime expiresUtc = issuedUtc.AddMinutes(15);
        string bound = PagePlanConfirmation.Issue(
            _confirmationProtector,
            PagePlanConfirmation.Binding(user.Key, submit, estimated, catalogueFingerprint, connection, business),
            issuedUtc, expiresUtc);
        return new GenerationJobEstimate
        {
            EstimatedUsage = estimated,
            RequiresConfirmation = estimated >= 2_000,
            ConfirmationBound = bound,
            ExpiresUtc = expiresUtc,
        };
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
        if (intent == PagePlanIntentKinds.ImproveExisting)
        {
            if (!PagePlanImproveExistingPolicy.Enabled)
                throw new PagePlanningValidationException(PagePlanImproveExistingPolicy.Message);
            if (request.ExistingDocumentKey is null || request.ExistingDocumentKey == Guid.Empty)
                throw new PagePlanningValidationException("Improve-existing plans require an existing document.");
        }

        if (intent == PagePlanIntentKinds.NewPage
            && (request.ParentDocumentKey is null || request.ParentDocumentKey == Guid.Empty))
        {
            throw new PagePlanningValidationException("New page plans require an authorized parent document.");
        }

        request.IntentKind = intent;

        (ScopedComponentIntelligenceCatalogue scoped, AiConnectionDto connection) =
            await PrepareAuthorizedRequestAsync(request, user, cancellationToken).ConfigureAwait(false);
        if (scoped.AllowedComponents.Count == 0 || scoped.CompositionProperties.Count == 0)
            throw new PagePlanningValidationException("No allowed components are available for the selected scope.");
        if (PagePlanComponentSelection.Usable(scoped.AllowedComponents).Count == 0)
            throw new PagePlanningValidationException("Every block of this page type is switched off for AI. Switch one on under Content Studio, Blocks.");

        (string catalogueJson, string catalogueFingerprint) = PagePlanPlanningCatalogue.Build(scoped, request);
        _ = catalogueJson;

        ContextIntelligenceJobContext? business = null;
        if (request.IncludeBusinessContext)
        {
            business = await FreezeBusinessContextAsync(request, scoped, user, cancellationToken)
                .ConfigureAwait(false);
        }

        int estimated = EstimateUsage(request, scoped);
        if (estimated >= 2_000)
        {
            await EnsureConfirmationKeyRingAsync(cancellationToken).ConfigureAwait(false);
            if (!PagePlanConfirmation.TryValidate(
                    _confirmationProtector,
                    request.ConfirmationBound,
                    PagePlanConfirmation.Binding(user.Key, request, estimated, catalogueFingerprint, connection, business),
                    DateTime.UtcNow,
                    out string? confirmationFailure))
            {
                throw new PagePlanningValidationException(
                    confirmationFailure
                    ?? "A confirmation bound to this estimate is required before enqueueing large page-plan jobs.");
            }
        }

        string idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? DeriveIdempotencyKey(user.Key, request)
            : request.IdempotencyKey.Trim();
        if (idempotencyKey.Length > 128)
            throw new PagePlanningValidationException("Idempotency key must be 128 characters or fewer.");

        GenerationJobDto? existing = await _jobs.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            await AuthorizeIdempotentReplayAsync(existing, request, user, cancellationToken).ConfigureAwait(false);
            GenerationJobView? view = await _jobService.GetAuthorizedAsync(existing.Id, user, cancellationToken)
                .ConfigureAwait(false);
            if (view is not null)
                return view;
            throw new PagePlanningNotFoundException();
        }

        Guid authorityKey = intent == PagePlanIntentKinds.ImproveExisting
            ? request.ExistingDocumentKey!.Value
            : request.ParentDocumentKey!.Value;

        // Reuse the field-generation job caps; page planning must not bypass the shared ledger.
        try
        {
            await GenerationJobService.EnsureCapsAsync(_jobs, user.Key, request.SiteRootKey,
                _options.CurrentValue, cancellationToken).ConfigureAwait(false);
        }
        catch (GenerationJobCapException ex)
        {
            throw new PagePlanningValidationException(ex.Message);
        }

        // Confirmation is a short-lived authorization artifact, not durable job data.
        request.ConfirmationBound = null;
        var envelope = new PagePlanJobContext
        {
            Request = request,
            Business = business,
            PlanningCatalogueFingerprint = catalogueFingerprint,
            OutboundConnectionFingerprint = PagePlanConnectionFence.Capture(connection),
            MappingRevision = business?.MappingRevision ?? 0,
        };

        DateTime now = DateTime.UtcNow;
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Queued,
            Revision = 1,
            SiteRootKey = request.SiteRootKey,
            ContentKey = authorityKey,
            Culture = request.Culture ?? string.Empty,
            Segment = string.Empty,
            ScopeKind = intent == PagePlanIntentKinds.NewPage ? "Create" : "Improve",
            JobType = PagePlanJobTypes.PagePlan,
            RequestedRolesJson = "[]",
            JobContextJson = PagePlanJobContextJson.Serialize(envelope),
            BriefText = Truncate(request.Brief, 4000),
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = ComputePermissionSnapshot(user.Key, authorityKey),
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
            EstimatedTokens = estimated,
            ActualTokens = 0,
            UsageEstimated = true,
            SchemaFingerprint = scoped.SchemaFingerprint,
            MappingRevision = envelope.MappingRevision,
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
            Detail =
                $"page-plan;intent={intent};docType={request.TargetDocumentTypeKey:N};bi={request.IncludeBusinessContext};estimated={estimated}",
        };

        GenerationJobCreateResult created = await _jobs.CreateAsync(job, audit, cancellationToken)
            .ConfigureAwait(false);
        if (!created.Created)
        {
            await AuthorizeIdempotentReplayAsync(created.Job, request, user, cancellationToken).ConfigureAwait(false);
        }

        return GenerationJobService.ToView(created.Job);
    }

    public async Task<GenerationJobView?> GetJobAsync(
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();
        GenerationJobView? view = await _jobService.GetAuthorizedAsync(jobId, user, cancellationToken)
            .ConfigureAwait(false);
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
            ?? throw new PagePlanningNotFoundException();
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

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        if (job is null || !string.Equals(job.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal))
            return null;

        if (!await CanAccessPlanAsync(proposal, job, user, cancellationToken).ConfigureAwait(false))
            return null;

        // BI proposal auth: deny access if business-aware authorization fails.
        string? biAuthFailure = await _proposalAuth
            .ValidateProposalReadAsync(proposal, job, user, cancellationToken)
            .ConfigureAwait(false);
        if (biAuthFailure is not null)
            return null;

        PagePlanDocument? plan = await ReadPlanAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (plan is not null)
        {
            try
            {
                PagePlanJobContext? envelope = PagePlanJobContextJson.Deserialize(job.JobContextJson);
                PagePlanSubmitRequest submit = envelope?.Request ?? new PagePlanSubmitRequest
                {
                    SiteRootKey = job.SiteRootKey,
                    Culture = job.Culture,
                    TargetDocumentTypeKey = plan.TargetDocumentTypeKey,
                    ParentDocumentKey = plan.ParentDocumentKey,
                    ExistingDocumentKey = plan.ExistingDocumentKey,
                    IntentKind = plan.IntentKind,
                };
                ScopedComponentIntelligenceCatalogue scoped = await LoadScopedAsync(submit, user, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.Equals(plan.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal)
                    || (!string.IsNullOrWhiteSpace(job.SchemaFingerprint)
                        && !string.Equals(plan.SchemaFingerprint, job.SchemaFingerprint, StringComparison.Ordinal)))
                {
                    plan = plan with { LifecycleState = PagePlanLifecycleStates.Stale };
                }
            }
            catch (PagePlanningForbiddenException)
            {
                return null;
            }
            catch (PagePlanningException)
            {
                plan = plan with { LifecycleState = PagePlanLifecycleStates.Stale };
            }
            catch (ComponentIntelligenceForbiddenException)
            {
                return null;
            }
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

        if (request.ExpectedRevision <= 0)
            throw new PagePlanningValidationException("ExpectedRevision must be a positive integer.");

        (ProposalDto proposal, GenerationJobDto job, PagePlanDocument current, PagePlanSubmitRequest submit, PagePlanJobContext envelope) =
            await LoadEditableAsync(request.ProposalId, user, cancellationToken).ConfigureAwait(false);

        if (proposal.Revision != request.ExpectedRevision)
            throw new PagePlanningConcurrencyException("The page plan was updated concurrently. Reload and try again.");

        ScopedComponentIntelligenceCatalogue scoped = await LoadScopedAsync(submit, user, cancellationToken)
            .ConfigureAwait(false);

        if (!string.Equals(current.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal))
            throw new PagePlanningConcurrencyException("The blocks or their settings changed since this page plan was made. Create the plan again.");

        if (envelope.Business is { IncludeBusinessContext: true })
        {
            await EnsureBusinessFreshForMutationAsync(job, envelope.Business, user, cancellationToken)
                .ConfigureAwait(false);
        }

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
            UnresolvedRequirements = [],
        };

        PagePlanValidationResult validation = PagePlanValidator.ValidateDocument(candidate, submit, scoped);
        if (!validation.Accepted || validation.Plan is null)
        {
            throw new PagePlanningValidationException(
                validation.Errors.FirstOrDefault() ?? "Edited page plan failed validation.");
        }

        // Editing always revokes prior approval — approved means approved plan only, never content mutation.
        PagePlanDocument edited = validation.Plan with
        {
            LifecycleState = validation.Plan.UnresolvedRequirements.Count > 0
                ? PagePlanLifecycleStates.RequiresInput
                : PagePlanLifecycleStates.ReadyForReview,
        };

        IReadOnlyList<ProposalItemDto> items =
            await _proposals.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        ProposalItemDto? planItem = items.FirstOrDefault(i =>
            string.Equals(i.Role, PagePlanningJobExecutor.PlanItemRole, StringComparison.Ordinal));
        if (planItem is null)
            throw new PagePlanningValidationException("Page plan proposal item is missing.");

        planItem.ConstraintsJson = JsonSerializer.Serialize(edited, JsonOptions);
        planItem.Rationale = Truncate(edited.SeoIntent, 512);
        planItem.ProposedValue = Truncate(edited.PageObjective, ContentStudioPersistenceConstants.MaxProposedValueLength);
        planItem.ItemState = ProposalItemStates.Pending;
        planItem.Decision = string.Empty;
        planItem.DecidedBy = Guid.Empty;

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = "page-plan.edited",
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail =
                $"sections={edited.Sections.Count};executable={edited.ExecutableComposition};approvalRevoked=true",
        };

        int expectedRevision = request.ExpectedRevision;
        bool persisted = await _proposals.TryApplyDecisionsAsync(
                proposal.Id,
                expectedRevision,
                ProposalStates.ReadyForReview,
                items,
                audit,
                cancellationToken)
            .ConfigureAwait(false);
        if (!persisted)
            throw new PagePlanningConcurrencyException("The page plan was updated concurrently. Reload and try again.");

        ProposalDto? refreshed = await _proposals.GetAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        return new PagePlanView
        {
            JobId = job.Id,
            ProposalId = proposal.Id,
            ProposalRevision = refreshed?.Revision ?? proposal.Revision + 1,
            JobState = job.State,
            Plan = edited,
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

        (ProposalDto proposal, GenerationJobDto job, PagePlanDocument current, PagePlanSubmitRequest submit, PagePlanJobContext envelope) =
            await LoadEditableAsync(proposalId, user, cancellationToken).ConfigureAwait(false);
        if (proposal.Revision != expectedRevision)
            throw new PagePlanningConcurrencyException("The page plan was updated concurrently. Reload and try again.");
        if (_options.CurrentValue.RequireFourEyes && job.RequestedByPrincipalKey == user.Key)
            throw new PagePlanningForbiddenException("Four-eyes review requires another authorized reviewer to approve this plan.");

        ScopedComponentIntelligenceCatalogue scoped = await LoadScopedAsync(submit, user, cancellationToken)
            .ConfigureAwait(false);

        if (!string.Equals(current.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal))
            throw new PagePlanningConcurrencyException("The blocks or their settings changed since this page plan was made. Create the plan again.");

        if (envelope.Business is { IncludeBusinessContext: true })
        {
            await EnsureBusinessFreshForMutationAsync(job, envelope.Business, user, cancellationToken)
                .ConfigureAwait(false);
        }

        PagePlanValidationResult validation = PagePlanValidator.ValidateDocument(
            current with { LifecycleState = PagePlanLifecycleStates.Approved },
            submit,
            scoped);
        if (!validation.Accepted || validation.Plan is null)
        {
            throw new PagePlanningValidationException(
                validation.Errors.FirstOrDefault() ?? "Page plan cannot be approved until validation succeeds.");
        }

        // Approved means approved plan only — never content mutation / publication.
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
            Detail = "page-plan.approved;no-content-write;no-publish",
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
            throw new PagePlanningConcurrencyException("The page plan was updated concurrently. Reload and try again.");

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

    public async Task<ApprovedPagePlan> GetApprovedPlanAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();

        (ProposalDto proposal, GenerationJobDto job, PagePlanDocument plan, PagePlanSubmitRequest submit, PagePlanJobContext envelope) =
            await LoadEditableAsync(proposalId, user, cancellationToken).ConfigureAwait(false);
        if (proposal.Revision != expectedRevision)
            throw new PagePlanningConcurrencyException("The page plan was updated concurrently. Reload and try again.");
        if (plan.LifecycleState != PagePlanLifecycleStates.Approved)
            throw new PagePlanningValidationException("Approve the page plan before writing its content.");

        (ScopedComponentIntelligenceCatalogue scoped, AiConnectionDto connection) =
            await PrepareAuthorizedRequestAsync(submit, user, cancellationToken).ConfigureAwait(false);
        (_, string catalogueFingerprint) = PagePlanPlanningCatalogue.Build(scoped, submit);
        if (!string.Equals(plan.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal)
            || !string.Equals(catalogueFingerprint, envelope.PlanningCatalogueFingerprint, StringComparison.Ordinal))
        {
            throw new PagePlanningConcurrencyException("The blocks or their settings changed since this page plan was made. Create the plan again.");
        }

        if (envelope.Business is { IncludeBusinessContext: true })
            await EnsureBusinessFreshForMutationAsync(job, envelope.Business, user, cancellationToken).ConfigureAwait(false);

        return new ApprovedPagePlan(
            plan,
            new PagePlanJobContext
            {
                Request = submit,
                Business = envelope.Business,
                PlanningCatalogueFingerprint = catalogueFingerprint,
                OutboundConnectionFingerprint = PagePlanConnectionFence.Capture(connection),
                MappingRevision = envelope.MappingRevision,
                ApprovedPlan = plan,
                PlanProposalId = proposalId,
            },
            connection);
    }

    private async Task<(ScopedComponentIntelligenceCatalogue Scoped, AiConnectionDto Connection)> PrepareAuthorizedRequestAsync(
        PagePlanSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        request.IntentKind = NormalizeIntent(request.IntentKind);
        if (request.IntentKind == PagePlanIntentKinds.ImproveExisting && !PagePlanImproveExistingPolicy.Enabled)
            throw new PagePlanningValidationException(PagePlanImproveExistingPolicy.Message);
        if (request.ReferenceDocumentKey is not null || request.ExistingDocumentKey is not null)
            throw new PagePlanningValidationException("Reference and existing page planning are not supported in M4.2.");
        await AuthorizePlanningAsync(request, user, cancellationToken).ConfigureAwait(false);

        ScopedComponentIntelligenceCatalogue scoped = await LoadScopedAsync(request, user, cancellationToken)
            .ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(request.SchemaFingerprint)
            && !string.Equals(request.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal))
        {
            throw new PagePlanningValidationException(
                "Schema fingerprint changed. Refresh Component Intelligence and try again.");
        }

        AiConnectionDto connection = await _connections
                .GetConnectionAsync(request.ProviderConnectionId, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("AI connection was not found.");

        request.SchemaFingerprint = scoped.SchemaFingerprint;
        request.Culture = string.IsNullOrWhiteSpace(request.Culture) ? scoped.Culture : request.Culture.Trim();
        if (!connection.Enabled
            || (connection.SiteScopeKey != Guid.Empty && connection.SiteScopeKey != request.SiteRootKey)
            || (connection.OwnerUserKey != Guid.Empty && connection.OwnerUserKey != user.Key))
        {
            throw new PagePlanningForbiddenException("The selected AI connection is not available for this scope.");
        }
        // Server-owned identity: client hints cannot override the selected connection.
        request.ProviderId = connection.ProviderId;
        request.ModelId = connection.ModelId;

        return (scoped, connection);
    }

    private async Task AuthorizePlanningAsync(
        PagePlanSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have Browse access to the selected website.");

        string intent = NormalizeIntent(request.IntentKind);
        Guid authorityKey = intent == PagePlanIntentKinds.ImproveExisting
            ? request.ExistingDocumentKey ?? Guid.Empty
            : request.ParentDocumentKey ?? Guid.Empty;
        if (authorityKey == Guid.Empty)
            throw new PagePlanningValidationException("Authorized parent or existing document is required.");

        if (!await _access.CanBrowseAsync(user, authorityKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have Browse access to the authorized parent or document.");
        if (!await _access.CanUpdateAsync(user, authorityKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have Update access required to plan content changes.");

        if (request.ReferenceDocumentKey is Guid reference && reference != Guid.Empty
            && !await _access.CanBrowseAsync(user, reference, cancellationToken).ConfigureAwait(false))
        {
            throw new PagePlanningForbiddenException("You do not have Browse access to the reference page.");
        }
    }

    private async Task AuthorizeIdempotentReplayAsync(
        GenerationJobDto existing,
        PagePlanSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        if (existing.RequestedByPrincipalKey != user.Key)
            throw new PagePlanningNotFoundException();

        if (!string.Equals(existing.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal)
            || existing.SiteRootKey != request.SiteRootKey
            || existing.ProviderConnectionId != request.ProviderConnectionId
            || existing.ContentKey != (request.ExistingDocumentKey ?? request.ParentDocumentKey ?? Guid.Empty))
        {
            throw new PagePlanningValidationException(
                "The idempotency key is already associated with a different page-plan request.");
        }

        PagePlanJobContext? envelope = PagePlanJobContextJson.Deserialize(existing.JobContextJson);
        PagePlanSubmitRequest? persisted = envelope?.Request;
        if (persisted is null || !RequestsMatchForIdempotency(persisted, request))
        {
            throw new PagePlanningValidationException(
                "The idempotency key is already associated with a different page-plan request identity.");
        }

        await AuthorizePlanningAsync(request, user, cancellationToken).ConfigureAwait(false);
        GenerationJobView? authorized = await _jobService.GetAuthorizedAsync(existing.Id, user, cancellationToken)
            .ConfigureAwait(false);
        if (authorized is null)
            throw new PagePlanningNotFoundException();
    }

    /// <summary>
    /// Full normalized request identity comparison for explicit and derived idempotency replay.
    /// </summary>
    internal static bool RequestsMatchForIdempotency(PagePlanSubmitRequest a, PagePlanSubmitRequest b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        return a.SiteRootKey == b.SiteRootKey
               && string.Equals(NormalizeCulture(a.Culture), NormalizeCulture(b.Culture), StringComparison.Ordinal)
               && string.Equals(NormalizeIntent(a.IntentKind), NormalizeIntent(b.IntentKind), StringComparison.Ordinal)
               && a.ParentDocumentKey == b.ParentDocumentKey
               && a.ExistingDocumentKey == b.ExistingDocumentKey
               && a.ReferenceDocumentKey == b.ReferenceDocumentKey
               && a.TargetDocumentTypeKey == b.TargetDocumentTypeKey
               && a.TargetPropertyTypeKey == b.TargetPropertyTypeKey
               && a.ProviderConnectionId == b.ProviderConnectionId
               && string.Equals(a.ProviderId?.Trim() ?? string.Empty, b.ProviderId?.Trim() ?? string.Empty, StringComparison.Ordinal)
               && string.Equals(a.ModelId?.Trim() ?? string.Empty, b.ModelId?.Trim() ?? string.Empty, StringComparison.Ordinal)
               && string.Equals(a.SchemaFingerprint ?? string.Empty, b.SchemaFingerprint ?? string.Empty, StringComparison.Ordinal)
               && a.IncludeBusinessContext == b.IncludeBusinessContext
               && string.Equals(a.PageName?.Trim() ?? string.Empty, b.PageName?.Trim() ?? string.Empty, StringComparison.Ordinal)
               && string.Equals(a.Brief?.Trim() ?? string.Empty, b.Brief?.Trim() ?? string.Empty, StringComparison.Ordinal)
               && string.Equals(a.PageObjective?.Trim() ?? string.Empty, b.PageObjective?.Trim() ?? string.Empty, StringComparison.Ordinal)
               && string.Equals(a.TargetAudience?.Trim() ?? string.Empty, b.TargetAudience?.Trim() ?? string.Empty, StringComparison.Ordinal)
               && PreferredKeysEqual(a.PreferredComponentKeys, b.PreferredComponentKeys);
    }

    private static bool PreferredKeysEqual(IReadOnlyList<Guid>? left, IReadOnlyList<Guid>? right)
    {
        string Normalize(IReadOnlyList<Guid>? keys) =>
            string.Join(',', (keys ?? []).Where(k => k != Guid.Empty).OrderBy(k => k).Select(k => k.ToString("N")));
        return string.Equals(Normalize(left), Normalize(right), StringComparison.Ordinal);
    }

    private static string NormalizeCulture(string? culture) =>
        string.IsNullOrWhiteSpace(culture) ? string.Empty : culture.Trim();

    private async Task<bool> CanAccessPlanAsync(
        ProposalDto proposal,
        GenerationJobDto job,
        IUser user,
        CancellationToken cancellationToken)
    {
        // Do not authorize proposal access using only website-root Browse.
        Guid authority = job.ContentKey != Guid.Empty ? job.ContentKey : proposal.ContentKey;
        if (authority == Guid.Empty)
            return false;

        if (!await _access.CanBrowseAsync(user, authority, cancellationToken).ConfigureAwait(false))
            return false;
        if (!await _access.CanUpdateAsync(user, authority, cancellationToken).ConfigureAwait(false)
            && job.RequestedByPrincipalKey != user.Key)
        {
            // Reviewers need Update on the authority document; job requester may read with Browse.
            return false;
        }

        return true;
    }

    private async Task<ScopedComponentIntelligenceCatalogue> LoadScopedAsync(
        PagePlanSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _components.GetScopedCatalogueAsync(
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
    }

    private async Task<ContextIntelligenceJobContext> FreezeBusinessContextAsync(
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped,
        IUser user,
        CancellationToken cancellationToken)
    {
        string culture = request.Culture?.Trim() ?? scoped.Culture;
        // MappingRevision 0: page planning operates on a not-yet-created document, so no live
        // content document exists to supply a real mapping revision. When M4.3+ adds improve-existing
        // support, this must resolve the actual revision from the scoped catalogue or semantic mappings.
        const int mappingRevision = 0;
        string mappingFingerprint = BindingFingerprint.ForMappingFence(request.TargetDocumentTypeKey, mappingRevision);
        ContextIntelligenceBundle bundle = await _contextIntelligence
            .AssembleAsync(
                new ContextIntelligenceRequest
                {
                    SiteRootKey = request.SiteRootKey,
                    ContentTypeKey = request.TargetDocumentTypeKey,
                    Culture = culture,
                    SchemaFingerprint = scoped.SchemaFingerprint,
                    SemanticMappingFingerprint = mappingFingerprint,
                    MappingRevision = 0,
                    RequestedRoles = [],
                    GenerationObjective = GenerationObjectives.GenerateNewText,
                    AudienceHint = request.TargetAudience,
                    ProviderConnectionId = request.ProviderConnectionId,
                },
                includeBusinessContext: true,
                user,
                cancellationToken)
            .ConfigureAwait(false);

        if (!bundle.Included)
        {
            throw new PagePlanningValidationException(
                "Business context was requested but no Active assigned profile with consent is available.");
        }

        ContextIntelligenceJobContext context = ContextIntelligenceJobContext.FromBundle(bundle, 0, []);
        var synthetic = new GenerationJobSubmitRequest
        {
            SiteRootKey = request.SiteRootKey,
            ContentKey = request.ExistingDocumentKey ?? request.ParentDocumentKey ?? Guid.Empty,
            Culture = culture,
            ProviderConnectionId = request.ProviderConnectionId,
            Brief = request.Brief,
            IncludeBusinessContext = true,
            GenerationObjective = GenerationObjectives.GenerateNewText,
            MappingRevision = 0,
            SchemaFingerprint = scoped.SchemaFingerprint,
        };
        string? authFailure = await _authorization
            .ValidateContextIntelligenceSubmitAsync(synthetic, context, user, cancellationToken)
            .ConfigureAwait(false);
        if (authFailure is not null)
        {
            throw new PagePlanningValidationException(BusinessDiscoveryFailureCodes.UserMessage(authFailure));
        }

        return context;
    }

    private async Task EnsureBusinessFreshForMutationAsync(
        GenerationJobDto job,
        ContextIntelligenceJobContext business,
        IUser user,
        CancellationToken cancellationToken)
    {
        string? authFailure = await _authorization
            .ValidateContextIntelligenceExecutionAsync(job, business, user, cancellationToken)
            .ConfigureAwait(false);
        if (authFailure is not null)
            throw new PagePlanningForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(authFailure));

        if (!await ContextIntelligenceFreshness
                .IsFreshAsync(business, _profiles, _knowledge, _contentReader, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new PagePlanningForbiddenException(
                BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
        }
    }

    private async Task<(ProposalDto Proposal, GenerationJobDto Job, PagePlanDocument Plan, PagePlanSubmitRequest Submit, PagePlanJobContext Envelope)>
        LoadEditableAsync(Guid proposalId, IUser user, CancellationToken cancellationToken)
    {
        ProposalDto proposal = await _proposals.GetAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();

        GenerationJobDto job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();
        if (!string.Equals(job.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal))
            throw new PagePlanningNotFoundException();

        if (!await CanAccessPlanAsync(proposal, job, user, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have access to this page plan.");

        if (!ProposalStates.IsReviewable(proposal.State)
            && proposal.State != ProposalStates.PartiallyAccepted)
        {
            throw new PagePlanningValidationException($"Proposal state '{proposal.State}' does not allow edits.");
        }

        PagePlanJobContext envelope = PagePlanJobContextJson.Deserialize(job.JobContextJson)
            ?? throw new PagePlanningValidationException("Page-plan job context is missing.");
        PagePlanSubmitRequest submit = envelope.Request
            ?? throw new PagePlanningValidationException("Page-plan job request is missing.");

        // Authorize the actual viewer, including the frozen knowledge-source manifest.
        string? biFailure = await _proposalAuth.ValidateProposalReadAsync(proposal, job, user, cancellationToken)
            .ConfigureAwait(false);
        if (biFailure is not null)
            throw new PagePlanningForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(biFailure));

        // Recheck Browse/Update on live authority before mutation.
        await AuthorizePlanningAsync(submit, user, cancellationToken).ConfigureAwait(false);

        PagePlanDocument plan = await ReadPlanAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("Stored page plan payload is missing.");

        return (proposal, job, plan, submit, envelope);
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

    private static PagePlanSubmitRequest ToSubmit(PagePlanEstimateRequest request) =>
        new()
        {
            SiteRootKey = request.SiteRootKey,
            Culture = request.Culture,
            IntentKind = request.IntentKind,
            PageName = request.PageName,
            ParentDocumentKey = request.ParentDocumentKey,
            ExistingDocumentKey = request.ExistingDocumentKey,
            ReferenceDocumentKey = request.ReferenceDocumentKey,
            SchemaFingerprint = request.SchemaFingerprint,
            TargetDocumentTypeKey = request.TargetDocumentTypeKey,
            TargetPropertyTypeKey = request.TargetPropertyTypeKey,
            ProviderConnectionId = request.ProviderConnectionId,
            ProviderId = request.ProviderId,
            ModelId = request.ModelId,
            IncludeBusinessContext = request.IncludeBusinessContext,
            Brief = request.Brief,
            PageObjective = request.PageObjective,
            TargetAudience = request.TargetAudience,
            PreferredComponentKeys = request.PreferredComponentKeys,
        };

    private static string NormalizeIntent(string? intent)
    {
        if (string.Equals(intent, PagePlanIntentKinds.ImproveExisting, StringComparison.OrdinalIgnoreCase))
            return PagePlanIntentKinds.ImproveExisting;
        return PagePlanIntentKinds.NewPage;
    }

    private static int EstimateUsage(PagePlanSubmitRequest request, ScopedComponentIntelligenceCatalogue scoped)
    {
        int baseUsage = 900
            + (scoped.AllowedComponents.Count * 40)
            + (scoped.CompositionProperties.Count * 80)
            + (scoped.BlockEditors.Sum(e => e.Blocks.Count) * 25);
        if (!string.IsNullOrWhiteSpace(request.Brief))
            baseUsage += Math.Min(request.Brief.Length / 3, 2_000);
        if (request.IncludeBusinessContext)
            baseUsage += 2_400;
        return Math.Clamp(baseUsage, 256, 100_000);
    }

    private async Task EnsureConfirmationKeyRingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException)
        {
            throw new PagePlanningValidationException("The durable Data Protection key ring is unavailable. Configure or repair it before planning pages.");
        }
    }

    internal static string DeriveIdempotencyKeyForTest(Guid userKey, PagePlanSubmitRequest request) =>
        DeriveIdempotencyKey(userKey, request);

    private static string DeriveIdempotencyKey(Guid userKey, PagePlanSubmitRequest request)
    {
        string preferred = string.Join(
            ',',
            (request.PreferredComponentKeys ?? [])
                .Where(k => k != Guid.Empty)
                .OrderBy(k => k)
                .Select(k => k.ToString("N")));
        string raw = string.Join(
            '|',
            userKey.ToString("N"),
            request.SiteRootKey.ToString("N"),
            request.TargetDocumentTypeKey.ToString("N"),
            request.ParentDocumentKey?.ToString("N") ?? string.Empty,
            request.ExistingDocumentKey?.ToString("N") ?? string.Empty,
            request.ReferenceDocumentKey?.ToString("N") ?? string.Empty,
            NormalizeIntent(request.IntentKind),
            request.PageName?.Trim() ?? string.Empty,
            request.Brief?.Trim() ?? string.Empty,
            request.ProviderConnectionId.ToString("N"),
            request.IncludeBusinessContext.ToString(),
            NormalizeCulture(request.Culture),
            request.ProviderId?.Trim() ?? string.Empty,
            request.ModelId?.Trim() ?? string.Empty,
            request.SchemaFingerprint ?? string.Empty,
            request.PageObjective?.Trim() ?? string.Empty,
            request.TargetAudience?.Trim() ?? string.Empty,
            (request.TargetPropertyTypeKey ?? Guid.Empty).ToString("N"),
            preferred);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }

    private static string ComputePermissionSnapshot(Guid principalKey, Guid contentKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{principalKey:N}:{contentKey:N}")))
            .ToLowerInvariant()[..32];

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
