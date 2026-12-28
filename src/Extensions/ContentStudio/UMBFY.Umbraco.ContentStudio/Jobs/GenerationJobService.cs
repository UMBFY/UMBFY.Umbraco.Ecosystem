using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

public sealed class GenerationJobService : IGenerationJobService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly IGenerationJobStore _store;
    private readonly IContentStudioAccessService _access;
    private readonly IGenerationContentReader _contentReader;
    private readonly IContextIntelligenceAssembler _contextIntelligence;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IAiRoutingService _routing;
    private readonly IBusinessCultureCatalog? _cultures;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;

    public GenerationJobService(
        IGenerationJobStore store,
        IContentStudioAccessService access,
        IGenerationContentReader contentReader,
        IContextIntelligenceAssembler contextIntelligence,
        BusinessDiscoveryAuthorizationGuard authorization,
        IAiRoutingService routing,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        IBusinessCultureCatalog? cultures = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _contextIntelligence = contextIntelligence ?? throw new ArgumentNullException(nameof(contextIntelligence));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _cultures = cultures;
    }

    public async Task<GenerationJobEstimate> EstimateAsync(
        GenerationJobSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        await EnsureCanCreateAsync(user, request, cancellationToken).ConfigureAwait(false);
        AiRoute route = await RouteAsync(user, request, cancellationToken).ConfigureAwait(false);

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        int estimated = Math.Clamp(request.EstimatedUsage ?? EstimateUsage(request), 1, 100_000);
        string bound = BindConfirmation(user.Key, request, route, estimated);
        return new GenerationJobEstimate
        {
            EstimatedUsage = estimated,
            RequiresConfirmation = estimated >= 2_000,
            ContinuesWith = route.NextNames,
            ConfirmationBound = bound,
            ExpiresUtc = DateTime.UtcNow.AddMinutes(15),
        };
    }

    public async Task<GenerationJobView> SubmitAsync(
        GenerationJobSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        await EnsureCanCreateAsync(user, request, cancellationToken).ConfigureAwait(false);
        AiRoute route = await RouteAsync(user, request, cancellationToken).ConfigureAwait(false);

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        int estimated = Math.Clamp(request.EstimatedUsage ?? EstimateUsage(request), 1, 100_000);
        if (estimated >= 2_000)
        {
            string expected = BindConfirmation(user.Key, request, route, estimated);
            if (!string.Equals(request.ConfirmationBound, expected, StringComparison.Ordinal))
                throw new GenerationJobValidationException(
                    "A confirmation bound to this estimate is required before enqueueing large jobs.");
        }

        await EnsureCapsAsync(_store, user.Key, request.SiteRootKey, options, cancellationToken).ConfigureAwait(false);

        DateTime now = DateTime.UtcNow;
        string idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? DeriveIdempotencyKey(user.Key, request)
            : request.IdempotencyKey.Trim();
        if (idempotencyKey.Length > 128)
            throw new GenerationJobValidationException("Idempotency key must be 128 characters or fewer.");

        IReadOnlyList<string> roles = NormalizeRoles(request.RequestedRoles);
        string promptVersion = GenerationPromptTemplates.Version;
        string jobContextJson = string.Empty;

        // Authoritative content identity at submit — reject stale client fences when content is readable.
        GenerationContentSnapshot? liveContent = await _contentReader
            .GetAsync(request.ContentKey, NullIfEmpty(request.Culture), cancellationToken)
            .ConfigureAwait(false);
        string contentVersionId = request.ContentVersionId?.Trim() ?? string.Empty;
        DateTime? contentUpdateUtc = request.ContentUpdateUtc;
        if (liveContent is not null)
        {
            if (!string.IsNullOrWhiteSpace(contentVersionId)
                && !string.Equals(contentVersionId, liveContent.ContentVersionId, StringComparison.Ordinal))
            {
                throw new GenerationJobValidationException(
                    "Content changed since the generation plan was prepared. Refresh the plan and confirm again.");
            }

            contentVersionId = liveContent.ContentVersionId ?? string.Empty;
            contentUpdateUtc = liveContent.UpdateUtc ?? contentUpdateUtc;
        }
        else if (request.IncludeBusinessContext)
        {
            throw new GenerationJobValidationException("Save the document before requesting business context.");
        }

        if (request.IncludeBusinessContext)
        {
            GenerationContentSnapshot content = liveContent
                ?? throw new GenerationJobValidationException("Save the document before requesting business context.");

            string objective = GenerationObjectives.Normalize(request.GenerationObjective);
            string culture = request.Culture?.Trim() ?? string.Empty;
            string schemaFingerprint = request.SchemaFingerprint?.Trim() ?? string.Empty;
            string mappingFingerprint = BindingFingerprint.ForMappingFence(content.ContentTypeKey, request.MappingRevision);
            ContextIntelligenceBundle bundle = await _contextIntelligence
                .AssembleAsync(
                    new ContextIntelligenceRequest
                    {
                        SiteRootKey = request.SiteRootKey,
                        ContentTypeKey = content.ContentTypeKey,
                        Culture = culture,
                        SchemaFingerprint = schemaFingerprint,
                        SemanticMappingFingerprint = mappingFingerprint,
                        MappingRevision = request.MappingRevision,
                        RequestedRoles = roles,
                        GenerationObjective = objective,
                        AudienceHint = request.AudienceHint,
                        ExcludedKnowledgeSourceIds = request.ExcludedKnowledgeSourceIds,
                        ProviderConnectionId = request.ProviderConnectionId,
                    },
                    includeBusinessContext: true,
                    user,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!bundle.Included)
            {
                throw new GenerationJobValidationException(
                    "Business context was requested but no Active assigned profile with consent is available.");
            }

            ContextIntelligenceJobContext context = ContextIntelligenceJobContext.FromBundle(
                bundle,
                request.MappingRevision,
                request.ExcludedKnowledgeSourceIds);
            string? authFailure = await _authorization
                .ValidateContextIntelligenceSubmitAsync(request, context, user, cancellationToken)
                .ConfigureAwait(false);
            if (authFailure is not null)
            {
                throw new GenerationJobValidationException(
                    BusinessDiscoveryFailureCodes.UserMessage(authFailure));
            }

            jobContextJson = ContextIntelligenceJobContextJson.Serialize(context);
            promptVersion = GenerationPromptTemplates.BusinessAwareVersion;
        }

        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Queued,
            Revision = 1,
            SiteRootKey = request.SiteRootKey,
            ContentKey = request.ContentKey,
            Culture = request.Culture?.Trim() ?? ContentStudioPersistenceConstants.AllCulturesSentinel,
            Segment = request.Segment?.Trim() ?? string.Empty,
            ScopeKind = string.IsNullOrWhiteSpace(request.ScopeKind) ? "Improve" : request.ScopeKind.Trim(),
            JobType = string.IsNullOrWhiteSpace(request.JobType) ? "generate-fields" : request.JobType.Trim(),
            RequestedRolesJson = JsonSerializer.Serialize(roles, JsonOptions),
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = ComputePermissionSnapshot(user.Key, request.ContentKey),
            ProviderConnectionId = request.ProviderConnectionId,
            ProviderId = request.ProviderId?.Trim() ?? string.Empty,
            ModelId = request.ModelId?.Trim() ?? string.Empty,
            PromptTemplateVersion = promptVersion,
            JobContextJson = jobContextJson,
            BriefText = NormalizeBrief(request.Brief),
            ContentVersionId = contentVersionId,
            ContentUpdateUtc = contentUpdateUtc,
            SchemaFingerprint = request.SchemaFingerprint?.Trim() ?? string.Empty,
            MappingRevision = request.MappingRevision,
            IdempotencyKey = idempotencyKey,
            AttemptCount = 0,
            MaxAttempts = options.EffectiveMaxAttempts,
            DeadlineUtc = now.AddHours(24),
            LeaseOwner = string.Empty,
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            CancelRequestedBy = Guid.Empty,
            EstimatedTokens = estimated,
            ActualTokens = 0,
            UsageEstimated = true,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(options.EffectiveRetentionDays),
            Priority = request.Priority,
            AiRouteJson = route.Job.Serialize(),
        };

        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = now,
            ActorKey = user.Key,
            Action = GenerationJobAuditActions.JobRequested,
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = $"roles={roles.Count};estimatedUsage={estimated}",
        };

        GenerationJobCreateResult result = await _store.CreateAsync(job, audit, cancellationToken).ConfigureAwait(false);
        if (!result.Created)
        {
            await AuthorizeIdempotentJobReplayAsync(result.Job, request, user, cancellationToken)
                .ConfigureAwait(false);
        }

        return ToView(result.Job);
    }

    /// <summary>
    /// Idempotent CreateAsync hits must not disclose another principal's job or bypass current permissions.
    /// Same-principal retries with matching full generation request identity are re-authorized and returned.
    /// </summary>
    private async Task AuthorizeIdempotentJobReplayAsync(
        GenerationJobDto existing,
        GenerationJobSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        // Different owner → hide existence (no job id / proposal id / metadata disclosure).
        if (existing.RequestedByPrincipalKey != user.Key)
            throw new GenerationJobNotFoundException();

        if (!RequestIdentityMatchesPersistedJob(existing, request))
        {
            throw new GenerationJobValidationException(
                "The idempotency key is already associated with a different generation request.");
        }

        // Re-check current Browse/Update against the persisted job target (permission may have been revoked).
        var persistedIdentity = new GenerationJobSubmitRequest
        {
            SiteRootKey = existing.SiteRootKey,
            ContentKey = existing.ContentKey,
            Culture = string.IsNullOrEmpty(existing.Culture) ? null : existing.Culture,
            ProviderConnectionId = existing.ProviderConnectionId == Guid.Empty
                ? request.ProviderConnectionId
                : existing.ProviderConnectionId,
            ScopeKind = existing.ScopeKind,
            JobType = existing.JobType,
        };
        await EnsureCanCreateAsync(user, persistedIdentity, cancellationToken).ConfigureAwait(false);

        if (!await CanViewAsync(user, existing, cancellationToken).ConfigureAwait(false))
            throw new GenerationJobNotFoundException();
    }

    /// <summary>
    /// Compares the inbound submit request to the persisted job's generation identity.
    /// Includes website/content/culture/operation plus provider, model, segment, roles, brief and BI settings.
    /// </summary>
    internal static bool RequestIdentityMatchesPersistedJob(
        GenerationJobDto existing,
        GenerationJobSubmitRequest request)
    {
        string requestCulture = request.Culture?.Trim() ?? ContentStudioPersistenceConstants.AllCulturesSentinel;
        string requestSegment = request.Segment?.Trim() ?? string.Empty;
        string requestScope = string.IsNullOrWhiteSpace(request.ScopeKind) ? "Improve" : request.ScopeKind.Trim();
        string requestJobType = string.IsNullOrWhiteSpace(request.JobType) ? "generate-fields" : request.JobType.Trim();
        string requestProviderId = request.ProviderId?.Trim() ?? string.Empty;
        string requestModelId = request.ModelId?.Trim() ?? string.Empty;
        string requestBrief = NormalizeBrief(request.Brief);
        IReadOnlyList<string> requestRoles = NormalizeRoles(request.RequestedRoles);
        IReadOnlyList<string> existingRoles = ParseRoles(existing.RequestedRolesJson);

        // The job may have continued with another model since. It is still what the person asked for.
        (Guid askedConnection, string askedProvider, string askedModel) = GenerationJobRoute.RequestedBy(existing);
        if (existing.SiteRootKey != request.SiteRootKey
            || existing.ContentKey != request.ContentKey
            || !string.Equals(existing.Culture, requestCulture, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(existing.Segment, requestSegment, StringComparison.Ordinal)
            || !string.Equals(existing.ScopeKind, requestScope, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(existing.JobType, requestJobType, StringComparison.OrdinalIgnoreCase)
            || askedConnection != request.ProviderConnectionId
            || !string.Equals(askedProvider, requestProviderId, StringComparison.Ordinal)
            || !string.Equals(askedModel, requestModelId, StringComparison.Ordinal)
            || !string.Equals(existing.BriefText, requestBrief, StringComparison.Ordinal)
            || !RolesEqual(existingRoles, requestRoles))
        {
            return false;
        }

        ContextIntelligenceJobContext? existingContext =
            ContextIntelligenceJobContextJson.Deserialize(existing.JobContextJson);
        bool existingIncludesBusiness = existingContext?.IncludeBusinessContext == true;
        if (existingIncludesBusiness != request.IncludeBusinessContext)
            return false;

        if (!request.IncludeBusinessContext)
            return true;

        // Business-context jobs freeze objective / exclusions / audience into jobContextJson.
        string requestObjective = GenerationObjectives.Normalize(request.GenerationObjective);
        string existingObjective = GenerationObjectives.Normalize(existingContext?.GenerationObjective);
        if (!string.Equals(existingObjective, requestObjective, StringComparison.Ordinal))
            return false;

        string? requestAudience = string.IsNullOrWhiteSpace(request.AudienceHint)
            ? null
            : request.AudienceHint.Trim();
        string? existingAudience = string.IsNullOrWhiteSpace(existingContext?.AudienceHint)
            ? null
            : existingContext!.AudienceHint!.Trim();
        if (!string.Equals(existingAudience, requestAudience, StringComparison.Ordinal))
            return false;

        Guid[] requestExcluded = (request.ExcludedKnowledgeSourceIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();
        Guid[] existingExcluded = (existingContext?.ExcludedKnowledgeSourceIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();
        return requestExcluded.SequenceEqual(existingExcluded);
    }

    private static bool RolesEqual(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count != right.Count)
            return false;
        for (int i = 0; i < left.Count; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    public async Task<GenerationJobView?> GetAuthorizedAsync(
        Guid id,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();

        GenerationJobDto? job = await _store.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (job is null)
            return null;
        if (!await CanViewAsync(user, job, cancellationToken).ConfigureAwait(false))
            return null;
        return ToView(job);
    }

    public async Task<GenerationJobListView> ListAuthorizedAsync(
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
        EnsureEnabled();

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        take = Math.Clamp(take <= 0 ? 20 : take, 1, options.EffectiveMaxListPageSize);
        skip = Math.Max(0, skip);

        if (siteRootKey is Guid site && site != Guid.Empty
            && !await _access.CanBrowseAsync(user, site, cancellationToken).ConfigureAwait(false))
        {
            return new GenerationJobListView { Items = [], Total = 0, Skip = skip, Take = take };
        }

        if (contentKey is Guid content && content != Guid.Empty
            && !await _access.CanBrowseAsync(user, content, cancellationToken).ConfigureAwait(false))
        {
            return new GenerationJobListView { Items = [], Total = 0, Skip = skip, Take = take };
        }

        // cultureScoped=true alone (culture omitted) means invariant/blank-only — mirrors knowledge/proposals.
        bool scoped = cultureScoped == true
            || (cultureScoped is null && culture is not null);

        // Scope history to the caller unless they browsed a specific site/document they can access.
        var query = new GenerationJobListQuery
        {
            SiteRootKey = siteRootKey,
            ContentKey = contentKey,
            RequestedByPrincipalKey = siteRootKey is null && contentKey is null ? user.Key : null,
            State = state,
            Culture = culture,
            CultureScoped = scoped,
            Skip = skip,
            Take = take,
        };

        GenerationJobListResult result = await _store.ListAsync(query, cancellationToken).ConfigureAwait(false);
        List<GenerationJobView> views = [];
        int dropped = 0;
        foreach (GenerationJobDto job in result.Items)
        {
            if (await CanViewAsync(user, job, cancellationToken).ConfigureAwait(false))
                views.Add(ToView(job));
            else
                dropped++;
        }

        // Adjust total when this page dropped unauthorized rows so UI pagination is not inflated.
        int total = Math.Max(views.Count, result.Total - dropped);

        return new GenerationJobListView
        {
            Items = views,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<GenerationJobView> CancelAsync(
        Guid id,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();

        GenerationJobDto? job = await _store.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (job is null || !await CanViewAsync(user, job, cancellationToken).ConfigureAwait(false))
            throw new GenerationJobNotFoundException();

        if (!await _access.CanUpdateAsync(user, job.ContentKey, cancellationToken).ConfigureAwait(false)
            && job.RequestedByPrincipalKey != user.Key)
        {
            throw new GenerationJobNotFoundException();
        }

        DateTime now = DateTime.UtcNow;
        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = now,
            ActorKey = user.Key,
            Action = GenerationJobAuditActions.JobCancelled,
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = $"state={job.State}",
        };

        GenerationJobCancelResult result = await _store.TryCancelAsync(id, user.Key, now, audit, cancellationToken)
            .ConfigureAwait(false);
        if (result.Job is null)
            throw new GenerationJobNotFoundException();

        return ToView(result.Job);
    }

    private void EnsureEnabled()
    {
        if (!_options.CurrentValue.Enabled)
            throw new GenerationJobDisabledException();
    }

    /// <summary>Checks the chosen model, and fills in what follows from it.</summary>
    private async Task<AiRoute> RouteAsync(IUser user, GenerationJobSubmitRequest request, CancellationToken cancellationToken)
    {
        try
        {
            AiRoute route = await _routing
                .ResolveAsync(AiTasks.Improve, request.SiteRootKey, request.ProviderConnectionId, request.ModelId, user, cancellationToken)
                .ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(request.ProviderId) && request.ProviderId.Trim() != route.Connection.ProviderId)
                throw new GenerationJobValidationException("The AI connection belongs to another provider. Reload and try again.");
            request.ProviderId = route.Connection.ProviderId;
            request.ModelId = route.Job.Current.ModelId;
            return route;
        }
        catch (PagePlanningException ex)
        {
            throw new GenerationJobValidationException(ex.Message);
        }
    }

    private async Task EnsureCanCreateAsync(IUser user, GenerationJobSubmitRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentKey == Guid.Empty)
            throw new GenerationJobValidationException("contentKey is required.");
        if (request.SiteRootKey == Guid.Empty)
            throw new GenerationJobValidationException("siteRootKey is required.");
        if (request.ProviderConnectionId == Guid.Empty)
            throw new GenerationJobValidationException("providerConnectionId is required.");

        if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new GenerationJobValidationException("Browse permission is required on the site root.");
        if (!await _access.CanUpdateAsync(user, request.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new GenerationJobValidationException("Update permission is required on the target document.");

        await EnsureCultureAccessOrThrowAsync(user, request.Culture, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureCultureAccessOrThrowAsync(IUser user, string? culture, CancellationToken cancellationToken)
    {
        if (_cultures is null)
            return;

        string cultureKey = string.IsNullOrWhiteSpace(culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : culture.Trim();
        try
        {
            await _cultures.EnsureUserMayAccessCultureAsync(user, cultureKey, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileForbiddenException ex)
        {
            throw new GenerationJobValidationException(ex.Message);
        }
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

    internal static async Task EnsureCapsAsync(
        IGenerationJobStore store,
        Guid principalKey,
        Guid siteRootKey,
        ContentStudioAiJobsOptions options,
        CancellationToken cancellationToken,
        int adding = 1)
    {
        int queued = await store.CountByStateAsync(GenerationJobStates.Queued, cancellationToken).ConfigureAwait(false);
        if (queued + adding > options.MaxQueuedJobs)
            throw new GenerationJobCapException($"The maximum number of queued jobs ({options.MaxQueuedJobs}) has been reached.");

        int running = await store.CountByStateAsync(GenerationJobStates.Running, cancellationToken).ConfigureAwait(false);
        if (running >= options.MaxRunningJobs)
            throw new GenerationJobCapException($"The maximum number of running jobs ({options.MaxRunningJobs}) has been reached.");

        DateTime day = DateTime.UtcNow.Date;
        int userDay = await store.CountCreatedByPrincipalOnDayAsync(principalKey, day, cancellationToken).ConfigureAwait(false);
        if (userDay + adding > options.MaxJobsPerUserPerDay)
            throw new GenerationJobCapException($"Daily job cap for this user ({options.MaxJobsPerUserPerDay}) has been reached.");

        int siteDay = await store.CountCreatedBySiteOnDayAsync(siteRootKey, day, cancellationToken).ConfigureAwait(false);
        if (siteDay + adding > options.MaxJobsPerSitePerDay)
            throw new GenerationJobCapException($"Daily job cap for this site ({options.MaxJobsPerSitePerDay}) has been reached.");
    }

    private async Task<bool> CanViewAsync(IUser user, GenerationJobDto job, CancellationToken cancellationToken)
    {
        if (!await UserMayAccessCultureAsync(user, job.Culture, cancellationToken).ConfigureAwait(false))
            return false;

        if (job.RequestedByPrincipalKey == user.Key)
            return await _access.CanBrowseAsync(user, job.ContentKey, cancellationToken).ConfigureAwait(false)
                || await _access.CanBrowseAsync(user, job.SiteRootKey, cancellationToken).ConfigureAwait(false);

        return await _access.CanBrowseAsync(user, job.SiteRootKey, cancellationToken).ConfigureAwait(false)
            && await _access.CanBrowseAsync(user, job.ContentKey, cancellationToken).ConfigureAwait(false);
    }

    internal static GenerationJobView ToView(GenerationJobDto job) =>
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
            RequestedRoles = ParseRoles(job.RequestedRolesJson),
            RequestedByPrincipalKey = job.RequestedByPrincipalKey,
            ProviderConnectionId = job.ProviderConnectionId,
            ProviderId = job.ProviderId,
            ModelId = job.ModelId,
            IdempotencyKey = job.IdempotencyKey,
            AttemptCount = job.AttemptCount,
            MaxAttempts = job.MaxAttempts,
            CancelRequested = job.CancelRequestedUtc is not null,
            FailureKind = string.IsNullOrEmpty(job.FailureKind) ? null : job.FailureKind,
            FailureMessage = string.IsNullOrEmpty(job.FailureMessageScrubbed) ? null : job.FailureMessageScrubbed,
            EstimatedUsage = job.EstimatedTokens,
            ActualUsage = job.ActualTokens,
            UsageEstimated = job.UsageEstimated,
            CorrelationId = job.CorrelationId,
            ProposalId = job.ProposalId,
            CreatedUtc = job.CreatedUtc,
            StartedUtc = job.StartedUtc,
            CompletedUtc = job.CompletedUtc,
            Priority = job.Priority,
            AiName = GenerationJobRoute.Read(job)?.Current.Name ?? string.Empty,
            SwitchedFrom = GenerationJobRoute.Read(job)?.Left ?? [],
            ExpiresUtc = job.ExpiresUtc,
        };

    private static IReadOnlyList<string> NormalizeRoles(IReadOnlyList<string>? roles) =>
        (roles ?? [])
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(32)
            .ToArray();

    private static IReadOnlyList<string> ParseRoles(string json)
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

    private static int EstimateUsage(GenerationJobSubmitRequest request)
    {
        int baseUsage = 100 + (NormalizeRoles(request.RequestedRoles).Count * 40);
        if (request.IncludeBusinessContext)
            baseUsage += Math.Clamp(request.EstimatedUsage ?? 2_000, 512, 16_000);
        return baseUsage;
    }

    private static string DeriveIdempotencyKey(Guid principalKey, GenerationJobSubmitRequest request)
    {
        string material = string.Join('|',
            principalKey.ToString("N"),
            request.ContentKey.ToString("N"),
            request.Culture ?? string.Empty,
            request.ScopeKind,
            string.Join(',', NormalizeRoles(request.RequestedRoles)),
            request.ContentVersionId ?? string.Empty,
            request.ProviderConnectionId.ToString("N"),
            request.ModelId ?? string.Empty,
            request.IncludeBusinessContext.ToString(),
            request.GenerationObjective ?? string.Empty);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string BindConfirmation(Guid principalKey, GenerationJobSubmitRequest request, AiRoute route, int estimatedTokens)
    {
        string material = string.Join('|',
            principalKey.ToString("N"),
            request.ContentKey.ToString("N"),
            request.SiteRootKey.ToString("N"),
            request.Culture ?? string.Empty,
            estimatedTokens.ToString(),
            string.Join(',', NormalizeRoles(request.RequestedRoles)),
            request.ProviderConnectionId.ToString("N"),
            request.ProviderId ?? string.Empty,
            request.ModelId ?? string.Empty,
            route.NextFingerprint,
            request.ContentVersionId ?? string.Empty,
            request.SchemaFingerprint ?? string.Empty,
            request.MappingRevision.ToString(),
            request.IncludeBusinessContext.ToString(),
            request.GenerationObjective ?? string.Empty,
            string.Join(',', (request.ExcludedKnowledgeSourceIds ?? []).OrderBy(id => id)));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ComputePermissionSnapshot(Guid principalKey, Guid contentKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{principalKey:N}:{contentKey:N}"))).ToLowerInvariant()[..32];

    private static string NormalizeBrief(string? brief)
    {
        if (string.IsNullOrWhiteSpace(brief))
            return string.Empty;
        string trimmed = brief.Trim();
        return trimmed.Length <= ContentStudioPersistenceConstants.MaxBriefLength
            ? trimmed
            : trimmed[..ContentStudioPersistenceConstants.MaxBriefLength];
    }
}
