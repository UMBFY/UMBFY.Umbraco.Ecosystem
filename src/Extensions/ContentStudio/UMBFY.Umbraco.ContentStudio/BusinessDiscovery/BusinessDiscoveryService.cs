using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class BusinessDiscoveryService : IBusinessDiscoveryService
{
    private static readonly JsonSerializerOptions ScopesJsonOptions = new() { WriteIndented = false };

    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IBusinessDiscoveryProposalStore _discovery;
    private readonly IGenerationJobStore _jobs;
    private readonly IGenerationJobService _jobService;
    private readonly IAiConnectionStore _connectionStore;
    private readonly IBusinessDiscoveryApplyService _apply;
    private readonly IAiTransmissionConsentService _consent;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessProfileService _profileService;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;

    public BusinessDiscoveryService(
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IBusinessDiscoveryProposalStore discovery,
        IGenerationJobStore jobs,
        IGenerationJobService jobService,
        IAiConnectionStore connectionStore,
        IAiTransmissionConsentService consent,
        IBusinessDiscoveryApplyService apply,
        IContentStudioAccessService access,
        IBusinessWebsiteRootValidator websiteRoots,
        IBusinessCultureCatalog cultures,
        IBusinessProfileService profileService,
        BusinessDiscoveryAuthorizationGuard authorization,
        IOptionsMonitor<ContentStudioAiJobsOptions> options)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _jobService = jobService ?? throw new ArgumentNullException(nameof(jobService));
        _connectionStore = connectionStore ?? throw new ArgumentNullException(nameof(connectionStore));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public IReadOnlyList<string> ListScopes() => BusinessDiscoveryScopes.All;

    public Task<BusinessDiscoveryPreflightResult> PreflightAsync(
        Guid profileId,
        BusinessDiscoveryPreflightRequest request,
        IUser user,
        CancellationToken cancellationToken = default) =>
        BuildPreflightAsync(profileId, request, user, cancellationToken);

    public async Task<GenerationJobView> StartAsync(
        Guid profileId,
        BusinessDiscoveryStartRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();
        EnsureDiscoveryRunner(user);

        BusinessDiscoveryPreflightResult preflight = await BuildPreflightAsync(profileId, request, user, cancellationToken)
            .ConfigureAwait(false);
        if (!preflight.CanStart)
        {
            throw new BusinessDiscoveryValidationException(
                preflight.Blockers.FirstOrDefault() ?? "Discovery cannot start.");
        }

        if (preflight.RequiresConsent && !request.ConsentAcknowledged)
        {
            throw new BusinessDiscoveryValidationException(
                "Transmission consent for business knowledge must be acknowledged before starting discovery.");
        }

        BusinessProfileDto profile = await RequireProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        if (profile.Revision != request.ExpectedProfileRevision)
        {
            throw new BusinessDiscoveryConcurrencyException(
                "The business profile was updated. Reload and try again.");
        }

        ResolvedKnowledge knowledge = await ResolveKnowledgeAsync(
                profileId,
                request,
                user,
                cancellationToken)
            .ConfigureAwait(false);

        AiConnectionDto connection = await _connectionStore
                .GetConnectionAsync(request.ProviderConnectionId, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new BusinessDiscoveryValidationException("AI connection was not found.");

        string culture = await NormalizeCultureAsync(request.Culture, cancellationToken).ConfigureAwait(false);
        string[] scopes = NormalizeScopes(request.Scopes);
        var context = new BusinessDiscoveryJobContext
        {
            ProfileId = profileId,
            ProfileRevision = profile.Revision,
            SourceIds = knowledge.SourceIds.ToArray(),
            ManualSourceIds = knowledge.ManualSourceIds.ToArray(),
            Scopes = scopes,
            IncludeCurrentDocuments = request.IncludeCurrentDocuments,
            SourceFingerprints = knowledge.SourceFingerprints,
            ItemFingerprints = knowledge.ItemFingerprints,
            ManualSourceRevisions = knowledge.ManualSourceRevisions,
            ContentVersionIds = knowledge.ContentVersionIds,
            AuthorizedSourceIds = knowledge.AuthorizedSourceIds.ToArray(),
            AuthorizedItemIds = knowledge.AuthorizedItemIds.ToArray(),
        };

        DateTime now = DateTime.UtcNow;
        string idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? DeriveIdempotencyKey(user.Key, profileId, request)
            : request.IdempotencyKey.Trim();
        if (idempotencyKey.Length > 128)
            throw new BusinessDiscoveryValidationException("Idempotency key must be 128 characters or fewer.");

        GenerationJobDto? existing = await _jobs.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            GenerationJobView? view = await _jobService.GetAuthorizedAsync(existing.Id, user, cancellationToken)
                .ConfigureAwait(false);
            if (view is not null)
                return view;
        }

        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Queued,
            Revision = 1,
            SiteRootKey = request.SiteRootKey,
            ContentKey = Guid.Empty,
            Culture = culture,
            Segment = string.Empty,
            ScopeKind = "Discover",
            JobType = BusinessDiscoveryJobTypes.BusinessDiscovery,
            RequestedRolesJson = JsonSerializer.Serialize(scopes, ScopesJsonOptions),
            JobContextJson = BusinessDiscoveryJobContextJson.Serialize(context),
            BriefText = string.Empty,
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = string.Empty,
            ProviderConnectionId = request.ProviderConnectionId,
            ProviderId = connection.ProviderId,
            ModelId = connection.ModelId ?? string.Empty,
            PromptTemplateVersion = BusinessDiscoveryPromptTemplates.Version,
            IdempotencyKey = idempotencyKey,
            AttemptCount = 0,
            MaxAttempts = _options.CurrentValue.EffectiveMaxAttempts,
            DeadlineUtc = now.AddHours(24),
            LeaseOwner = string.Empty,
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            CancelRequestedBy = Guid.Empty,
            EstimatedTokens = preflight.EstimatedTokens,
            ActualTokens = 0,
            UsageEstimated = true,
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
            Detail = $"business-discovery;scopes={scopes.Length};sources={knowledge.SourceIds.Count}",
        };

        GenerationJobCreateResult created = await _jobs.CreateAsync(job, audit, cancellationToken).ConfigureAwait(false);
        GenerationJobDto persisted = created.Job;
        return MapJob(persisted);
    }

    public async Task<GenerationJobView?> GetJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();
        if (!await CanViewProfileSiteAsync(profileId, user, cancellationToken).ConfigureAwait(false))
            return null;

        GenerationJobView? view = await _jobService.GetAuthorizedAsync(jobId, user, cancellationToken).ConfigureAwait(false);
        if (view is null || !string.Equals(view.JobType, BusinessDiscoveryJobTypes.BusinessDiscovery, StringComparison.Ordinal))
            return null;

        BusinessDiscoveryJobContext? context = BusinessDiscoveryJobContextJson.Deserialize(
            (await _jobs.GetAsync(jobId, cancellationToken).ConfigureAwait(false))?.JobContextJson);
        if (context?.ProfileId != profileId)
            return null;

        return view;
    }

    public async Task<GenerationJobView> CancelJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();
        EnsureDiscoveryRunner(user);
        _ = await GetJobAsync(profileId, jobId, user, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();
        return await _jobService.CancelAsync(jobId, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BusinessDiscoveryProposalListView> ListProposalsAsync(
        Guid profileId,
        string? state,
        int skip,
        int take,
        IUser user,
        CancellationToken cancellationToken = default,
        Guid? siteRootKey = null,
        string? culture = null,
        bool? cultureScoped = null)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!await CanReviewAsync(profileId, user, cancellationToken).ConfigureAwait(false))
        {
            return new BusinessDiscoveryProposalListView
            {
                Items = [],
                Total = 0,
                Skip = Math.Max(0, skip),
                Take = Math.Clamp(take <= 0 ? 20 : take, 1, 100),
            };
        }

        take = Math.Clamp(take <= 0 ? 20 : take, 1, 100);
        skip = Math.Max(0, skip);

        if (siteRootKey is Guid site && site != Guid.Empty
            && !await _access.CanBrowseAsync(user, site, cancellationToken).ConfigureAwait(false))
        {
            return new BusinessDiscoveryProposalListView
            {
                Items = [],
                Total = 0,
                Skip = skip,
                Take = take,
            };
        }

        bool scopedCulture = cultureScoped == true
            || (cultureScoped is null && culture is not null);

        BusinessDiscoveryProposalListResult result = await _discovery.ListByProfileAsync(
                new BusinessDiscoveryProposalListQuery
                {
                    ProfileId = profileId,
                    State = string.IsNullOrWhiteSpace(state) ? null : state.Trim(),
                    SiteRootKey = siteRootKey is Guid scoped && scoped != Guid.Empty ? scoped : null,
                    Culture = culture,
                    CultureScoped = scopedCulture,
                    Skip = skip,
                    Take = take,
                },
                cancellationToken)
            .ConfigureAwait(false);

        var summaries = new List<BusinessDiscoveryProposalSummaryView>();
        int dropped = 0;
        foreach (BusinessDiscoveryProposalDto proposal in result.Items)
        {
            // Defense in depth: never enumerate proposals for sites or cultures the user cannot access.
            // Omitted/blank proposal culture maps to the all-cultures sentinel inside ValidateProposalAccessAsync.
            string? accessFailure = await _authorization
                .ValidateProposalAccessAsync(proposal, context: null, user, cancellationToken)
                .ConfigureAwait(false);
            if (accessFailure is not null)
            {
                dropped++;
                continue;
            }

            IReadOnlyList<BusinessDiscoveryItemDto> items =
                await _discovery.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
            summaries.Add(new BusinessDiscoveryProposalSummaryView
            {
                Id = proposal.Id,
                JobId = proposal.JobId,
                State = proposal.State,
                Revision = proposal.Revision,
                SiteRootKey = proposal.SiteRootKey,
                Culture = proposal.Culture,
                CreatedUtc = proposal.CreatedUtc,
                ExpiresUtc = proposal.ExpiresUtc,
                ItemCount = items.Count,
            });
        }

        // Adjust total when this page dropped unauthorized rows so UI pagination is not inflated.
        int total = Math.Max(summaries.Count, result.Total - dropped);
        return new BusinessDiscoveryProposalListView
        {
            Items = summaries,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<BusinessDiscoveryProposalView?> GetProposalAsync(
        Guid profileId,
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        BusinessDiscoveryProposalDto? proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || proposal.ProfileId != profileId)
            return null;
        if (!await CanReviewAsync(profileId, user, cancellationToken).ConfigureAwait(false))
            return null;

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        BusinessDiscoveryJobContext? context = BusinessDiscoveryJobContextJson.Deserialize(job?.JobContextJson);
        string? accessFailure = await _authorization.ValidateProposalAccessAsync(proposal, context, user, cancellationToken)
            .ConfigureAwait(false);
        if (accessFailure is not null)
            return null;

        if (context is not null
            && !await BusinessDiscoveryFreshness.IsFreshAsync(context, _profiles, _knowledge, cancellationToken)
                .ConfigureAwait(false)
            && !string.Equals(proposal.State, BusinessDiscoveryProposalStates.Stale, StringComparison.Ordinal))
        {
            var staleAudit = new GenerationJobAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = DateTime.UtcNow,
                ActorKey = user.Key,
                Action = BusinessDiscoveryAuditActions.Decisions,
                JobId = proposal.JobId,
                CorrelationId = proposal.CorrelationId,
                Detail = "marked-stale",
            };
            await _discovery.TryMarkStaleAsync(proposalId, proposal.Revision, staleAudit, cancellationToken)
                .ConfigureAwait(false);
            proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
            if (proposal is null)
                return null;
        }

        return await ToProposalViewAsync(proposal, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BusinessDiscoveryProposalView> ApplyDecisionsAsync(
        Guid profileId,
        Guid proposalId,
        BusinessDiscoveryDecisionRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        BusinessDiscoveryProposalDto proposal = await LoadForDecisionAsync(
                profileId,
                proposalId,
                request.ExpectedRevision,
                user,
                cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<BusinessDiscoveryItemDto> items =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        var byId = items.ToDictionary(i => i.Id);
        foreach (BusinessDiscoveryItemDecision decision in request.Decisions ?? [])
        {
            if (!byId.TryGetValue(decision.ItemId, out BusinessDiscoveryItemDto? item))
                continue;
            string decisionText = (decision.Decision ?? string.Empty).Trim();
            switch (decisionText)
            {
                case "accept":
                    item.ItemState = BusinessDiscoveryItemStates.Accepted;
                    item.ReviewStatus = BusinessDiscoveryItemStates.Accepted;
                    item.Decision = "accept";
                    break;
                case "reject":
                    item.ItemState = BusinessDiscoveryItemStates.Rejected;
                    item.ReviewStatus = BusinessDiscoveryItemStates.Rejected;
                    item.Decision = "reject";
                    break;
                case "edit":
                    item.ItemState = BusinessDiscoveryItemStates.Edited;
                    item.ReviewStatus = BusinessDiscoveryItemStates.Edited;
                    item.Decision = "edit";
                    if (!string.IsNullOrWhiteSpace(decision.EditedValue))
                        item.ProposedValue = decision.EditedValue.Trim();
                    break;
                default:
                    continue;
            }

            item.DecidedBy = user.Key;
            item.DecidedUtc = DateTime.UtcNow;
        }

        string newState = DeriveProposalState(byId.Values);
        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = BusinessDiscoveryAuditActions.Decisions,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = $"state={newState}",
        };

        bool updated = await _discovery.TryApplyDecisionsAsync(
                proposalId,
                request.ExpectedRevision,
                newState,
                byId.Values.ToArray(),
                audit,
                cancellationToken)
            .ConfigureAwait(false);
        if (!updated)
            throw new BusinessDiscoveryConcurrencyException("The proposal was updated by another reviewer. Reload and try again.");

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        BusinessDiscoveryJobContext? context = BusinessDiscoveryJobContextJson.Deserialize(job?.JobContextJson);
        if (context is not null
            && !await BusinessDiscoveryFreshness.IsFreshAsync(context, _profiles, _knowledge, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new BusinessDiscoveryStaleException("Knowledge sources changed since discovery. Re-run discovery.");
        }

        BusinessDiscoveryProposalDto? refreshed = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        return await ToProposalViewAsync(refreshed!, user, cancellationToken).ConfigureAwait(false);
    }

    public Task<BusinessDiscoveryProposalView> ApplyAcceptedAsync(
        Guid profileId,
        Guid proposalId,
        BusinessDiscoveryApplyRequest request,
        IUser user,
        CancellationToken cancellationToken = default) =>
        _apply.ApplyAcceptedAsync(profileId, proposalId, request, user, cancellationToken);

    public Task<BusinessDiscoveryProposalView> ReconcileApplyAsync(
        Guid profileId,
        Guid proposalId,
        int expectedProposalRevision,
        IUser user,
        CancellationToken cancellationToken = default) =>
        _apply.ReconcileApplyAsync(profileId, proposalId, expectedProposalRevision, user, cancellationToken);

    private async Task<BusinessDiscoveryPreflightResult> BuildPreflightAsync(
        Guid profileId,
        BusinessDiscoveryPreflightRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureJobsEnabled();
        EnsureDiscoveryRunner(user);

        var blockers = new List<string>();
        var warnings = new List<string>();

        BusinessProfileDto profile = await RequireProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            blockers.Add("Profile is archived.");
        if (!BusinessProfileStatus.IsEligibleForAiContext(profile.Status)
            && !string.Equals(profile.Status, BusinessProfileStatus.Draft, StringComparison.Ordinal))
        {
            blockers.Add("Profile status does not allow discovery.");
        }

        await _websiteRoots.EnsureWebsiteRootAsync(request.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessDiscoveryForbiddenException("Browse permission is required on the website root.");

        BusinessSiteAssignmentDto? assignment =
            await _profiles.GetAssignmentBySiteAsync(request.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (assignment is null || assignment.ProfileId != profileId)
            blockers.Add("Profile is not assigned to the website root.");

        string[] scopes = NormalizeScopes(request.Scopes);
        if (scopes.Length == 0)
            blockers.Add("Select at least one discovery scope.");

        ResolvedKnowledge knowledge;
        try
        {
            knowledge = await ResolveKnowledgeAsync(profileId, request, user, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessDiscoveryValidationException ex)
        {
            blockers.Add(ex.Message);
            knowledge = ResolvedKnowledge.Empty;
        }

        if (knowledge.SourceIds.Count == 0 && knowledge.ManualSourceIds.Count == 0)
            blockers.Add("No eligible knowledge sources were selected.");

        AiConnectionDto? connection = await _connectionStore
            .GetConnectionAsync(request.ProviderConnectionId, cancellationToken)
            .ConfigureAwait(false);
        if (connection is null)
            blockers.Add("AI connection was not found.");

        bool requiresConsent = true;
        string? destinationHost = connection?.EndpointHost;
        string policyVersion = _consent.GetPolicy().PolicyVersion;
        var consentRequired = new List<string> { AiConsentDataCategory.BusinessKnowledgeText };
        if (connection is not null)
        {
            bool hasConsent = await _consent.HasValidConsentAsync(
                    connection.Id,
                    request.SiteRootKey,
                    cancellationToken)
                .ConfigureAwait(false);
            if (hasConsent)
            {
                AiConsentDto? row = await _connectionStore
                    .GetActiveConsentAsync(connection.Id, request.SiteRootKey, cancellationToken)
                    .ConfigureAwait(false);
                row ??= await _connectionStore
                    .GetActiveConsentAsync(connection.Id, ContentStudioPersistenceConstants.InstallationWideSentinel, cancellationToken)
                    .ConfigureAwait(false);
                requiresConsent = row is null
                    || !ParseCategories(row.DataCategoriesJson).Contains(AiConsentDataCategory.BusinessKnowledgeText, StringComparer.Ordinal);
            }
        }

        BusinessDocument? business = null;
        BrandDocument? brand = null;
        if (request.IncludeCurrentDocuments)
        {
            business = await _profileService.GetEffectiveBusinessAsync(profileId, request.Culture, user, cancellationToken)
                .ConfigureAwait(false);
            brand = await _profileService.GetEffectiveBrandAsync(profileId, request.Culture, user, cancellationToken)
                .ConfigureAwait(false);
        }

        BusinessDiscoveryContextBundle bundle = BusinessDiscoveryContextAssembler.Assemble(
            knowledge.Sources,
            knowledge.Items,
            knowledge.ManualNotes,
            business,
            brand,
            scopes,
            request.IncludeCurrentDocuments);

        int estimatedTokens = Math.Clamp(bundle.TotalChars / 4, 256, 32_000);
        string normalizedCulture = await NormalizeCultureAsync(request.Culture, cancellationToken).ConfigureAwait(false);
        try
        {
            // Omitted culture normalizes to all-cultures; require language authorization either way.
            await _cultures.EnsureUserMayAccessCultureAsync(user, normalizedCulture, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (BusinessProfileForbiddenException ex)
        {
            blockers.Add(ex.Message);
        }
        catch (BusinessProfileValidationException ex)
        {
            blockers.Add(ex.Message);
        }

        string applyTarget = string.Equals(
            normalizedCulture,
            ContentStudioPersistenceConstants.AllCulturesSentinel,
            StringComparison.Ordinal)
            ? "global"
            : "culture";

        return new BusinessDiscoveryPreflightResult
        {
            CanStart = blockers.Count == 0,
            Blockers = blockers,
            Warnings = warnings.Concat(knowledge.Warnings).ToArray(),
            SelectedSourceCount = knowledge.SourceIds.Count + knowledge.ManualSourceIds.Count,
            EstimatedContextChars = bundle.TotalChars,
            EstimatedTokens = estimatedTokens,
            IncludedCategories = consentRequired,
            ExcludedSources = knowledge.ExcludedSources,
            DestinationHost = destinationHost,
            RequiresConsent = requiresConsent,
            ConsentPolicyVersion = policyVersion,
            ConsentCategoriesRequired = consentRequired,
            ApplyTarget = applyTarget,
            ApplyTargetCulture = applyTarget == "culture" ? normalizedCulture : null,
        };
    }

    private async Task<ResolvedKnowledge> ResolveKnowledgeAsync(
        Guid profileId,
        BusinessDiscoveryPreflightRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeSourceDto> all =
            await _profiles.ListKnowledgeSourcesAsync(profileId, cancellationToken).ConfigureAwait(false);
        var wantedSources = (request.SourceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToHashSet();
        var wantedManual = (request.ManualSourceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToHashSet();
        if (wantedSources.Count == 0 && wantedManual.Count == 0)
            wantedSources = all.Where(s => s.SiteRootKey == request.SiteRootKey).Select(s => s.Id).ToHashSet();

        var excluded = new List<BusinessDiscoveryExcludedSource>();
        var warnings = new List<string>();
        var sources = new List<KnowledgeSourceDto>();
        var manualIds = new List<Guid>();
        var items = new List<KnowledgeItemDto>();
        var manualNotes = new Dictionary<Guid, string>();
        var sourceFingerprints = new Dictionary<Guid, string>();
        var itemFingerprints = new Dictionary<Guid, string>();
        var manualSourceRevisions = new Dictionary<Guid, int>();
        var contentVersionIds = new Dictionary<Guid, string>();
        var authorizedSourceIds = new HashSet<Guid>();
        var authorizedItemIds = new HashSet<Guid>();

        foreach (KnowledgeSourceDto source in all)
        {
            bool selected = wantedSources.Contains(source.Id) || wantedManual.Contains(source.Id);
            if (!selected || source.SiteRootKey != request.SiteRootKey)
                continue;

            if (string.Equals(source.SourceKind, KnowledgeSourceKind.Manual, StringComparison.Ordinal))
            {
                if (wantedManual.Contains(source.Id) || wantedSources.Contains(source.Id))
                {
                    manualIds.Add(source.Id);
                    authorizedSourceIds.Add(source.Id);
                    sources.Add(source);
                    if (!string.IsNullOrWhiteSpace(source.ManualText))
                        manualNotes[source.Id] = source.ManualText!;
                    sourceFingerprints[source.Id] = source.ContentFingerprint ?? string.Empty;
                    manualSourceRevisions[source.Id] = source.Revision;
                    if (!string.IsNullOrWhiteSpace(source.SourceRevision))
                        contentVersionIds[source.Id] = source.SourceRevision!;
                }

                continue;
            }

            if (IsExcludedSourceStatus(source.Status))
            {
                excluded.Add(new BusinessDiscoveryExcludedSource { Id = source.Id, Reason = source.Status });
                continue;
            }

            sources.Add(source);
            authorizedSourceIds.Add(source.Id);
            sourceFingerprints[source.Id] = source.ContentFingerprint ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(source.SourceRevision))
                contentVersionIds[source.Id] = source.SourceRevision!;

            IReadOnlyList<KnowledgeItemDto> sourceItems =
                await _knowledge.ListItemsBySourceAsync(source.Id, cancellationToken).ConfigureAwait(false);
            foreach (KnowledgeItemDto item in sourceItems)
            {
                if (string.Equals(item.ExtractionStatus, KnowledgeItemExtractionStatus.Failed, StringComparison.Ordinal)
                    || string.Equals(item.ExtractionStatus, KnowledgeItemExtractionStatus.Truncated, StringComparison.Ordinal))
                {
                    continue;
                }

                items.Add(item);
                authorizedItemIds.Add(item.Id);
                itemFingerprints[item.Id] = item.ContentFingerprint;
            }
        }

        return new ResolvedKnowledge(
            sources,
            items,
            manualNotes,
            sources.Select(s => s.Id).Except(manualIds).ToArray(),
            manualIds,
            excluded,
            warnings,
            sourceFingerprints,
            itemFingerprints,
            manualSourceRevisions,
            contentVersionIds,
            authorizedSourceIds,
            authorizedItemIds);
    }

    private async Task<BusinessDiscoveryProposalView> ToProposalViewAsync(
        BusinessDiscoveryProposalDto proposal,
        IUser user,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<BusinessDiscoveryItemDto> items =
            await _discovery.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        bool canDecide = await CanReviewAsync(proposal.ProfileId, user, cancellationToken).ConfigureAwait(false);
        return BusinessDiscoveryViewMapper.ToProposalView(proposal, items, canDecide);
    }

    private async Task<BusinessDiscoveryProposalDto> LoadForDecisionAsync(
        Guid profileId,
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken)
    {
        if (!await CanReviewAsync(profileId, user, cancellationToken).ConfigureAwait(false))
            throw new BusinessDiscoveryForbiddenException("You do not have permission to review discovery suggestions.");

        BusinessDiscoveryProposalDto? proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || proposal.ProfileId != profileId)
            throw new BusinessDiscoveryNotFoundException();
        if (!BusinessDiscoveryProposalStates.IsReviewable(proposal.State))
            throw new BusinessDiscoveryValidationException($"Proposal state '{proposal.State}' does not allow decisions.");
        if (proposal.Revision != expectedRevision)
            throw new BusinessDiscoveryConcurrencyException("The proposal was updated by another reviewer. Reload and try again.");

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        BusinessDiscoveryJobContext? context = BusinessDiscoveryJobContextJson.Deserialize(job?.JobContextJson);
        string? accessFailure = await _authorization.ValidateProposalAccessAsync(proposal, context, user, cancellationToken)
            .ConfigureAwait(false);
        if (accessFailure is not null)
            throw new BusinessDiscoveryForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(accessFailure));

        return proposal;
    }

    private static string DeriveProposalState(IEnumerable<BusinessDiscoveryItemDto> items)
    {
        bool anyAccepted = items.Any(i =>
            i.ItemState is BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited);
        bool anyPending = items.Any(i => i.ItemState == BusinessDiscoveryItemStates.Pending);
        bool allRejected = items.All(i => i.ItemState == BusinessDiscoveryItemStates.Rejected);
        if (allRejected)
            return BusinessDiscoveryProposalStates.Rejected;
        if (anyAccepted && anyPending)
            return BusinessDiscoveryProposalStates.PartiallyAccepted;
        if (anyAccepted)
            return BusinessDiscoveryProposalStates.PartiallyAccepted;
        return BusinessDiscoveryProposalStates.ReadyForReview;
    }

    private async Task<bool> CanReviewAsync(Guid profileId, IUser user, CancellationToken cancellationToken)
    {
        if (!await CanViewProfileSiteAsync(profileId, user, cancellationToken).ConfigureAwait(false))
            return false;
        IReadOnlyList<BusinessSiteAssignmentDto> assignments =
            await _profiles.ListAssignmentsAsync(profileId, cancellationToken).ConfigureAwait(false);
        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                return true;
        }

        return _access.HasSettingsSection(user);
    }

    private async Task<bool> CanViewProfileSiteAsync(Guid profileId, IUser user, CancellationToken cancellationToken)
    {
        IReadOnlyList<BusinessSiteAssignmentDto> assignments =
            await _profiles.ListAssignmentsAsync(profileId, cancellationToken).ConfigureAwait(false);
        if (assignments.Count == 0)
            return _access.HasSettingsSection(user);
        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                return true;
        }

        return false;
    }

    private async Task<BusinessProfileDto> RequireProfileAsync(Guid profileId, CancellationToken cancellationToken)
    {
        BusinessProfileDto? profile = await _profiles.GetProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        return profile ?? throw new BusinessDiscoveryNotFoundException();
    }

    private async Task<string> NormalizeCultureAsync(string? culture, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(culture))
            return ContentStudioPersistenceConstants.AllCulturesSentinel;
        return await _cultures.NormalizeConfiguredCultureAsync(culture, cancellationToken).ConfigureAwait(false);
    }

    private static string[] NormalizeScopes(IReadOnlyList<string>? scopes)
    {
        if (scopes is null || scopes.Count == 0)
            return [];
        return scopes
            .Where(BusinessDiscoveryScopes.IsKnown)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static bool IsExcludedSourceStatus(string status) =>
        string.Equals(status, KnowledgeSourceStatus.Failed, StringComparison.Ordinal)
        || string.Equals(status, KnowledgeSourceStatus.Inaccessible, StringComparison.Ordinal)
        || string.Equals(status, KnowledgeSourceStatus.Missing, StringComparison.Ordinal)
        || string.Equals(status, KnowledgeSourceStatus.Extracting, StringComparison.Ordinal);

    private void EnsureJobsEnabled()
    {
        if (!_options.CurrentValue.Enabled)
            throw new BusinessDiscoveryValidationException("Generation jobs are disabled.");
    }

    private void EnsureDiscoveryRunner(IUser user)
    {
        if (!_access.HasSettingsSection(user))
            throw new BusinessDiscoveryForbiddenException("Settings access is required to run business discovery.");
    }

    private static string DeriveIdempotencyKey(Guid userKey, Guid profileId, BusinessDiscoveryStartRequest request)
    {
        var builder = new StringBuilder();
        builder.Append(userKey.ToString("N"));
        builder.Append('|');
        builder.Append(profileId.ToString("N"));
        builder.Append('|');
        builder.Append(request.SiteRootKey.ToString("N"));
        builder.Append('|');
        builder.Append(request.ProviderConnectionId.ToString("N"));
        builder.Append('|');
        builder.Append(string.Join(',', NormalizeScopes(request.Scopes)));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash)[..64].ToLowerInvariant();
    }

    private static IReadOnlyList<string> ParseScopes(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static IReadOnlyList<Guid> ParseGuidList(string json)
    {
        try
        {
            Guid[]? ids = JsonSerializer.Deserialize<Guid[]>(json);
            return ids ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static IReadOnlyList<string> ParseCategories(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static GenerationJobView MapJob(GenerationJobDto job) =>
        new()
        {
            Id = job.Id,
            State = job.State,
            Revision = job.Revision,
            SiteRootKey = job.SiteRootKey,
            ContentKey = job.ContentKey,
            Culture = job.Culture,
            ScopeKind = job.ScopeKind,
            JobType = job.JobType,
            RequestedRoles = ParseScopes(job.RequestedRolesJson),
            RequestedByPrincipalKey = job.RequestedByPrincipalKey,
            ProviderConnectionId = job.ProviderConnectionId,
            ProviderId = job.ProviderId,
            ModelId = job.ModelId,
            IdempotencyKey = job.IdempotencyKey,
            AttemptCount = job.AttemptCount,
            MaxAttempts = job.MaxAttempts,
            CancelRequested = job.CancelRequestedUtc is not null,
            FailureKind = string.IsNullOrWhiteSpace(job.FailureKind) ? null : job.FailureKind,
            FailureMessage = string.IsNullOrWhiteSpace(job.FailureMessageScrubbed) ? null : job.FailureMessageScrubbed,
            EstimatedUsage = job.EstimatedTokens,
            ActualUsage = job.ActualTokens,
            UsageEstimated = job.UsageEstimated,
            CorrelationId = job.CorrelationId,
            ProposalId = job.ProposalId,
            CreatedUtc = job.CreatedUtc,
            StartedUtc = job.StartedUtc,
            CompletedUtc = job.CompletedUtc,
            ExpiresUtc = job.ExpiresUtc,
        };

    private sealed record ResolvedKnowledge(
        IReadOnlyList<KnowledgeSourceDto> Sources,
        IReadOnlyList<KnowledgeItemDto> Items,
        IReadOnlyDictionary<Guid, string> ManualNotes,
        IReadOnlyList<Guid> SourceIds,
        IReadOnlyList<Guid> ManualSourceIds,
        IReadOnlyList<BusinessDiscoveryExcludedSource> ExcludedSources,
        IReadOnlyList<string> Warnings,
        Dictionary<Guid, string> SourceFingerprints,
        Dictionary<Guid, string> ItemFingerprints,
        Dictionary<Guid, int> ManualSourceRevisions,
        Dictionary<Guid, string> ContentVersionIds,
        HashSet<Guid> AuthorizedSourceIds,
        HashSet<Guid> AuthorizedItemIds)
    {
        public static ResolvedKnowledge Empty { get; } = new(
            [],
            [],
            new Dictionary<Guid, string>(),
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            [],
            []);
    }
}