using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

public sealed class KnowledgeExtractionService : IKnowledgeExtractionService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _store;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessKnowledgeContentValidator _knowledgeContent;
    private readonly IContentInventoryService _inventory;
    private readonly IGenerationContentReader _contentReader;
    private readonly ISchemaDiscoveryService _schema;
    private readonly ISemanticMappingService _mappings;
    private readonly IKnowledgePropertyExtractionRouter _router;
    private readonly IOptionsMonitor<ContentStudioKnowledgeExtractionOptions> _options;
    private readonly ILogger<KnowledgeExtractionService> _logger;

    public KnowledgeExtractionService(
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore store,
        IContentStudioAccessService access,
        IBusinessWebsiteRootValidator websiteRoots,
        IBusinessCultureCatalog cultures,
        IBusinessKnowledgeContentValidator knowledgeContent,
        IContentInventoryService inventory,
        IGenerationContentReader contentReader,
        ISchemaDiscoveryService schema,
        ISemanticMappingService mappings,
        IKnowledgePropertyExtractionRouter router,
        IOptionsMonitor<ContentStudioKnowledgeExtractionOptions> options,
        ILogger<KnowledgeExtractionService> logger)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _knowledgeContent = knowledgeContent ?? throw new ArgumentNullException(nameof(knowledgeContent));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<KnowledgeDiscoverResponse> DiscoverEligibleAsync(
        Guid profileId,
        KnowledgeDiscoverRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        EnsureSettingsManager(user);
        await EnsureProfileExistsAsync(profileId, cancellationToken).ConfigureAwait(false);
        await EnsureSiteBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false);

        ContentStudioKnowledgeExtractionOptions options = _options.CurrentValue;
        int max = Math.Clamp(
            request.MaxDescendants ?? options.EffectiveMaxExtractionDescendants,
            1,
            options.EffectiveMaxExtractionDescendants);
        string culture = await NormalizeCultureAsync(request.Culture, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<KnowledgeSourceDto> existing = await _profiles.ListKnowledgeSourcesAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        var byContent = existing
            .Where(s => s.SiteRootKey == request.SiteRootKey && s.ContentKey != Guid.Empty)
            .GroupBy(s => s.ContentKey)
            .ToDictionary(g => g.Key, g => g.First());

        var candidates = new List<KnowledgeEligibleContentView>();
        bool truncated = false;
        int limit = max;

        IReadOnlyList<Guid> seeds = request.ContentKeys is { Count: > 0 }
            ? request.ContentKeys.Where(k => k != Guid.Empty).Distinct().ToArray()
            : [request.SiteRootKey];

        foreach (Guid seed in seeds)
        {
            if (candidates.Count >= limit)
            {
                truncated = true;
                break;
            }

            try
            {
                await _knowledgeContent.EnsureContentScopedToSiteAsync(user, seed, request.SiteRootKey, culture, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (BusinessProfileValidationException)
            {
                continue;
            }
            catch (BusinessProfileForbiddenException)
            {
                continue;
            }

            ContentInventoryItem? item = await _inventory.GetItemAsync(user, seed, culture, cancellationToken)
                .ConfigureAwait(false);
            if (item is null)
                continue;

            AddCandidate(candidates, byContent, item, request.SiteRootKey, culture);

            if (!request.IncludeDescendants)
                continue;

            ContentInventoryPage page = await _inventory.GetPageAsync(
                    user,
                    new ContentInventoryQuery
                    {
                        SiteRootKey = request.SiteRootKey,
                        Culture = string.IsNullOrEmpty(culture) ? null : culture,
                        Skip = 0,
                        Take = ContentInventoryQuery.MaxTake,
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            foreach (ContentInventoryItem descendant in page.Items)
            {
                if (descendant.Key == seed)
                    continue;
                if (candidates.Count >= limit)
                {
                    truncated = true;
                    break;
                }

                AddCandidate(candidates, byContent, descendant, request.SiteRootKey, culture);
            }
        }

        return new KnowledgeDiscoverResponse
        {
            Candidates = candidates,
            TruncatedAt = limit,
            Truncated = truncated,
        };
    }

    public async Task<KnowledgeExtractionPreflightResult> PreflightAsync(
        Guid profileId,
        KnowledgeExtractionPreflightRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        EnsureSettingsManager(user);
        await EnsureProfileExistsAsync(profileId, cancellationToken).ConfigureAwait(false);
        await EnsureSiteBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false);

        var blockers = new List<string>();
        var warnings = new List<string>();
        ContentStudioKnowledgeExtractionOptions options = _options.CurrentValue;

        IReadOnlyList<KnowledgeSourceDto> sources = await ResolveTargetSourcesAsync(
                profileId,
                request.SiteRootKey,
                request.SourceIds,
                request.ContentKeys,
                user,
                await NormalizeCultureAsync(request.Culture, cancellationToken).ConfigureAwait(false),
                cancellationToken)
            .ConfigureAwait(false);

        int eligibleSources = 0;
        int eligibleNodes = 0;
        foreach (KnowledgeSourceDto source in sources)
        {
            if (source.SourceKind == KnowledgeSourceKind.Manual)
            {
                warnings.Add($"Manual source '{source.Id:D}' cannot be content-extracted.");
                continue;
            }

            if (source.ContentKey == Guid.Empty)
            {
                warnings.Add($"Source '{source.Id:D}' has no content key.");
                continue;
            }

            try
            {
                await _knowledgeContent.EnsureContentScopedToSiteAsync(
                        user,
                        source.ContentKey,
                        source.SiteRootKey,
                        source.Culture,
                        cancellationToken)
                    .ConfigureAwait(false);
                eligibleSources++;
                eligibleNodes++;
            }
            catch (BusinessProfileValidationException ex)
            {
                warnings.Add($"Source '{source.Id:D}' inaccessible: {ex.Message}");
            }
            catch (BusinessProfileForbiddenException)
            {
                warnings.Add($"Source '{source.Id:D}' browse denied.");
            }
        }

        if (eligibleSources == 0)
            blockers.Add("No extractable knowledge sources in scope.");

        int estimated = Math.Min(
            eligibleSources * 32,
            options.EffectiveMaxItemsPerSource * Math.Max(1, eligibleSources));

        return new KnowledgeExtractionPreflightResult
        {
            CanExtract = blockers.Count == 0,
            EligibleSources = eligibleSources,
            EligibleContentNodes = eligibleNodes,
            EstimatedMaxItems = estimated,
            BlockingReasons = blockers,
            Warnings = warnings,
        };
    }

    public async Task<KnowledgeExtractionJobView> StartExtractionAsync(
        Guid profileId,
        KnowledgeExtractionStartRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        EnsureSettingsManager(user);
        await EnsureProfileExistsAsync(profileId, cancellationToken).ConfigureAwait(false);
        await EnsureSiteBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false);

        KnowledgeExtractionPreflightResult preflight = await PreflightAsync(
                profileId,
                new KnowledgeExtractionPreflightRequest
                {
                    SiteRootKey = request.SiteRootKey,
                    Culture = request.Culture,
                    ContentKeys = request.ContentKeys,
                    IncludeDescendants = request.IncludeDescendants,
                    MaxDescendants = request.MaxDescendants,
                    SourceIds = request.SourceIds,
                },
                user,
                cancellationToken)
            .ConfigureAwait(false);
        if (!preflight.CanExtract)
            throw new KnowledgeExtractionValidationException(
                string.Join(' ', preflight.BlockingReasons.DefaultIfEmpty("Extraction preflight failed.")));

        ContentStudioKnowledgeExtractionOptions options = _options.CurrentValue;
        string culture = await NormalizeCultureAsync(request.Culture, cancellationToken).ConfigureAwait(false);
        string idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? DeriveIdempotencyKey(profileId, user.Key, request)
            : request.IdempotencyKey.Trim();
        if (idempotencyKey.Length > 128)
            throw new KnowledgeExtractionValidationException("Idempotency key must be 128 characters or fewer.");

        var scope = new KnowledgeExtractionScope
        {
            SiteRootKey = request.SiteRootKey,
            Culture = culture,
            ContentKeys = request.ContentKeys?.Where(k => k != Guid.Empty).Distinct().ToList() ?? [],
            IncludeDescendants = request.IncludeDescendants,
            MaxDescendants = Math.Clamp(
                request.MaxDescendants ?? options.EffectiveMaxExtractionDescendants,
                1,
                options.EffectiveMaxExtractionDescendants),
            SourceIds = request.SourceIds?.Where(k => k != Guid.Empty).Distinct().ToList() ?? [],
        };

        DateTime now = DateTime.UtcNow;
        var job = new KnowledgeExtractionJobDto
        {
            Id = Guid.NewGuid(),
            ProfileId = profileId,
            State = KnowledgeExtractionJobStates.Queued,
            Revision = 1,
            SiteRootKey = request.SiteRootKey,
            Culture = culture,
            ScopeJson = JsonSerializer.Serialize(scope, JsonOptions),
            RequestedBy = user.Key,
            ProgressJson = JsonSerializer.Serialize(new KnowledgeExtractionProgress(), JsonOptions),
            FailureMessage = string.Empty,
            LeaseOwner = string.Empty,
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            AttemptCount = 0,
            MaxAttempts = options.EffectiveMaxAttempts,
            IdempotencyKey = idempotencyKey,
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(options.EffectiveRetentionDays),
        };

        KnowledgeExtractionJobCreateResult created = await _store.CreateJobAsync(job, cancellationToken)
            .ConfigureAwait(false);
        return ToJobView(created.Job);
    }

    public async Task<KnowledgeExtractionJobView?> GetJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureSettingsManager(user);
        KnowledgeExtractionJobDto? job = await _store.GetJobAsync(jobId, cancellationToken).ConfigureAwait(false);
        if (job is null || job.ProfileId != profileId)
            return null;
        if (!await _access.CanBrowseAsync(user, job.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new KnowledgeExtractionForbiddenException("Browse permission is required on the job website root.");
        return ToJobView(job);
    }

    public async Task<KnowledgeExtractionJobView> CancelJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        EnsureSettingsManager(user);
        KnowledgeExtractionJobDto? existing = await _store.GetJobAsync(jobId, cancellationToken).ConfigureAwait(false)
            ?? throw new KnowledgeExtractionNotFoundException("Extraction job was not found.");
        if (existing.ProfileId != profileId)
            throw new KnowledgeExtractionNotFoundException("Extraction job was not found.");
        if (!await _access.CanBrowseAsync(user, existing.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new KnowledgeExtractionForbiddenException("Browse permission is required on the job website root.");

        KnowledgeExtractionJobCancelResult result = await _store.TryCancelAsync(jobId, DateTime.UtcNow, cancellationToken)
            .ConfigureAwait(false);
        if (result.Job is null)
            throw new KnowledgeExtractionNotFoundException("Extraction job was not found.");
        return ToJobView(result.Job);
    }

    public async Task<KnowledgeInventoryPage> ListInventoryAsync(
        Guid profileId,
        KnowledgeInventoryQuery query,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(user);
        EnsureSettingsManager(user);
        await EnsureProfileExistsAsync(profileId, cancellationToken).ConfigureAwait(false);

        ContentStudioKnowledgeExtractionOptions options = _options.CurrentValue;
        int take = Math.Clamp(query.Take <= 0 ? 25 : query.Take, 1, options.EffectiveMaxListPageSize);
        KnowledgeItemListResult page = await _store.ListItemsAsync(
                new KnowledgeItemListQuery
                {
                    ProfileId = profileId,
                    SourceId = query.SourceId,
                    Status = query.Status,
                    SemanticRole = query.SemanticRole,
                    Search = query.Search,
                    Skip = Math.Max(0, query.Skip),
                    Take = take,
                },
                cancellationToken)
            .ConfigureAwait(false);

        var views = new List<KnowledgeItemView>(page.Items.Count);
        foreach (KnowledgeItemDto item in page.Items)
        {
            views.Add(await ToItemViewAsync(user, item, cancellationToken).ConfigureAwait(false));
        }

        return new KnowledgeInventoryPage
        {
            Items = views,
            Total = page.Total,
            Skip = Math.Max(0, query.Skip),
            Take = take,
        };
    }

    public async Task<KnowledgeSourceDetailView> GetSourceDetailAsync(
        Guid sourceId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureSettingsManager(user);
        KnowledgeSourceDto source = await _profiles.GetKnowledgeSourceAsync(sourceId, cancellationToken).ConfigureAwait(false)
            ?? throw new KnowledgeExtractionNotFoundException("Knowledge source was not found.");

        if (!await _access.CanBrowseAsync(user, source.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new KnowledgeExtractionForbiddenException("Browse permission is required on the knowledge source website root.");

        KnowledgeSourceView view = await ToAuthorizedSourceViewAsync(user, source, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<KnowledgeItemDto> items = view.ContentAccessible
            ? await _store.ListItemsBySourceAsync(sourceId, cancellationToken).ConfigureAwait(false)
            : [];

        string? currentRevision = null;
        bool stale = false;
        if (view.ContentAccessible && source.ContentKey != Guid.Empty)
        {
            GenerationContentSnapshot? snapshot = await _contentReader
                .GetAsync(source.ContentKey, string.IsNullOrEmpty(source.Culture) ? null : source.Culture, cancellationToken)
                .ConfigureAwait(false);
            currentRevision = snapshot?.ContentVersionId;
            if (!string.IsNullOrEmpty(source.SourceRevision)
                && currentRevision is not null
                && !string.Equals(source.SourceRevision, currentRevision, StringComparison.Ordinal))
            {
                stale = true;
            }
        }

        var sample = new List<KnowledgeItemView>();
        foreach (KnowledgeItemDto item in items.Take(20))
            sample.Add(await ToItemViewAsync(user, item, cancellationToken).ConfigureAwait(false));

        return new KnowledgeSourceDetailView
        {
            Source = view,
            ItemCount = items.Count,
            SampleItems = sample,
            IsStale = stale,
            CurrentContentRevision = currentRevision,
        };
    }

    public async Task<KnowledgeExtractionJobView> ReextractStaleAsync(
        Guid sourceId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        EnsureSettingsManager(user);
        KnowledgeSourceDto source = await _profiles.GetKnowledgeSourceAsync(sourceId, cancellationToken).ConfigureAwait(false)
            ?? throw new KnowledgeExtractionNotFoundException("Knowledge source was not found.");

        if (source.SourceKind == KnowledgeSourceKind.Manual || source.ContentKey == Guid.Empty)
            throw new KnowledgeExtractionValidationException("Manual knowledge sources cannot be re-extracted from content.");

        await _knowledgeContent.EnsureContentScopedToSiteAsync(
                user,
                source.ContentKey,
                source.SiteRootKey,
                source.Culture,
                cancellationToken)
            .ConfigureAwait(false);

        return await StartExtractionAsync(
                source.ProfileId,
                new KnowledgeExtractionStartRequest
                {
                    SiteRootKey = source.SiteRootKey,
                    Culture = source.Culture,
                    SourceIds = [source.Id],
                    ContentKeys = [source.ContentKey],
                    IncludeDescendants = false,
                    IdempotencyKey = $"reextract:{source.Id:N}:{DateTime.UtcNow:yyyyMMddHHmm}",
                },
                user,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task DeleteExtractedKnowledgeAsync(
        Guid sourceId,
        KnowledgeDeleteItemsRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureSettingsManager(user);
        KnowledgeSourceDto source = await _profiles.GetKnowledgeSourceAsync(sourceId, cancellationToken).ConfigureAwait(false)
            ?? throw new KnowledgeExtractionNotFoundException("Knowledge source was not found.");

        if (!await _access.CanBrowseAsync(user, source.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new KnowledgeExtractionForbiddenException("Browse permission is required on the knowledge source website root.");

        if (request.ExpectedSourceRevision is int expected && expected != source.Revision)
            throw new KnowledgeExtractionConcurrencyException("Knowledge source was modified concurrently.");

        await _store.DeleteItemsBySourceAsync(sourceId, cancellationToken).ConfigureAwait(false);

        if (request.DeleteSource)
        {
            bool deleted = await _profiles.DeleteKnowledgeSourceAsync(
                    sourceId,
                    source.Revision,
                    new BusinessAuditDto
                    {
                        Id = Guid.NewGuid(),
                        OccurredUtc = DateTime.UtcNow,
                        ActorKey = user.Key,
                        Action = BusinessAuditAction.KnowledgeItemsDelete,
                        EntityKind = BusinessAuditEntityKind.KnowledgeSource,
                        EntityId = sourceId,
                        ProfileId = source.ProfileId,
                        Detail = "source+items",
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            if (!deleted)
                throw new KnowledgeExtractionConcurrencyException("Knowledge source was modified concurrently.");
            return;
        }

        int expectedRevision = source.Revision;
        source.ItemCount = 0;
        source.ContentFingerprint = null;
        source.ExtractedUtc = null;
        source.SourceRevision = null;
        source.LastError = null;
        source.Status = KnowledgeSourceStatus.Registered;
        source.Revision = expectedRevision + 1;
        source.UpdatedUtc = DateTime.UtcNow;
        source.UpdatedBy = user.Key;
        await _store.UpdateSourceExtractionMetaAsync(source, expectedRevision, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteJobAsync(
        Guid jobId,
        string leaseOwner,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        KnowledgeExtractionJobDto? job = await _store.GetJobAsync(jobId, cancellationToken).ConfigureAwait(false);
        if (job is null
            || job.State != KnowledgeExtractionJobStates.Running
            || !string.Equals(job.LeaseOwner, leaseOwner, StringComparison.Ordinal))
        {
            return;
        }

        if (job.CancelRequestedUtc is not null)
        {
            await _store.TryCancelRunningAsync(job, leaseOwner, job.Revision, cancellationToken).ConfigureAwait(false);
            return;
        }

        ContentStudioKnowledgeExtractionOptions options = _options.CurrentValue;
        var progress = new KnowledgeExtractionProgress();
        try
        {
            KnowledgeExtractionScope scope = JsonSerializer.Deserialize<KnowledgeExtractionScope>(job.ScopeJson, JsonOptions)
                ?? new KnowledgeExtractionScope { SiteRootKey = job.SiteRootKey, Culture = job.Culture };

            // Worker runs without an interactive user — revalidation uses content existence + site membership via
            // the content reader and registered knowledge content validator with a synthetic fail-closed path:
            // only process sources already registered on the profile for this site.
            IReadOnlyList<KnowledgeSourceDto> all = await _profiles.ListKnowledgeSourcesAsync(job.ProfileId, cancellationToken)
                .ConfigureAwait(false);
            List<KnowledgeSourceDto> targets = all
                .Where(s => s.SiteRootKey == job.SiteRootKey)
                .Where(s => scope.SourceIds.Count == 0 || scope.SourceIds.Contains(s.Id))
                .Where(s => scope.ContentKeys.Count == 0 || scope.ContentKeys.Contains(s.ContentKey))
                .Where(s => s.SourceKind != KnowledgeSourceKind.Manual && s.ContentKey != Guid.Empty)
                .ToList();

            progress.Discovered = targets.Count;
            SchemaSnapshot schema = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);

            foreach (KnowledgeSourceDto source in targets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                job = await _store.GetJobAsync(jobId, CancellationToken.None).ConfigureAwait(false);
                if (job is null || job.LeaseOwner != leaseOwner || job.State != KnowledgeExtractionJobStates.Running)
                    return;
                if (job.CancelRequestedUtc is not null)
                {
                    await _store.TryCancelRunningAsync(job, leaseOwner, job.Revision, CancellationToken.None)
                        .ConfigureAwait(false);
                    return;
                }

                try
                {
                    await ExtractOneSourceAsync(source, job, options, schema, progress, cancellationToken)
                        .ConfigureAwait(false);
                    progress.SourcesCompleted++;
                }
                catch (Exception ex)
                {
                    progress.SourcesFailed++;
                    progress.Failed++;
                    _logger.LogWarning(
                        ex,
                        "Knowledge extraction failed for source {SourceId} on job {JobId}.",
                        source.Id,
                        jobId);
                    // Never log extracted text — message is scrubbed metadata only.
                    int expected = source.Revision;
                    source.Status = KnowledgeSourceStatus.Failed;
                    source.LastError = Truncate(ex.Message, ContentStudioPersistenceConstants.MaxFailureMessageLength);
                    source.Revision = expected + 1;
                    source.UpdatedUtc = DateTime.UtcNow;
                    source.UpdatedBy = job.RequestedBy;
                    try
                    {
                        await _store.UpdateSourceExtractionMetaAsync(source, expected, CancellationToken.None)
                            .ConfigureAwait(false);
                    }
                    catch (Exception updateEx)
                    {
                        _logger.LogWarning(updateEx, "Failed to persist Failed status for source {SourceId}.", source.Id);
                    }
                }

                job.ProgressJson = JsonSerializer.Serialize(progress, JsonOptions);
                await _store.UpdateJobProgressAsync(job.Id, leaseOwner, job.Revision, job.ProgressJson, CancellationToken.None)
                    .ConfigureAwait(false);
                // Refresh revision after progress write.
                job = await _store.GetJobAsync(jobId, CancellationToken.None).ConfigureAwait(false)
                    ?? job;
            }

            job = await _store.GetJobAsync(jobId, CancellationToken.None).ConfigureAwait(false);
            if (job is null || job.LeaseOwner != leaseOwner)
                return;

            job.ProgressJson = JsonSerializer.Serialize(progress, JsonOptions);
            job.CompletedUtc = DateTime.UtcNow;
            if (progress.SourcesFailed > 0 && progress.SourcesCompleted == 0)
            {
                job.FailureMessage = "All sources failed extraction.";
                await _store.TryFailJobAsync(job, leaseOwner, job.Revision, CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                await _store.TryCompleteJobAsync(job, leaseOwner, job.Revision, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Knowledge extraction job {JobId} failed.", jobId);
            KnowledgeExtractionJobDto? current = await _store.GetJobAsync(jobId, CancellationToken.None).ConfigureAwait(false);
            if (current is not null && current.LeaseOwner == leaseOwner)
            {
                current.FailureMessage = Truncate(ex.Message, ContentStudioPersistenceConstants.MaxFailureMessageLength);
                current.CompletedUtc = DateTime.UtcNow;
                await _store.TryFailJobAsync(current, leaseOwner, current.Revision, CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
    }

    private async Task ExtractOneSourceAsync(
        KnowledgeSourceDto source,
        KnowledgeExtractionJobDto job,
        ContentStudioKnowledgeExtractionOptions options,
        SchemaSnapshot schema,
        KnowledgeExtractionProgress progress,
        CancellationToken cancellationToken)
    {
        int expectedRevision = source.Revision;
        source.Status = KnowledgeSourceStatus.Extracting;
        source.LastError = null;
        source.Revision = expectedRevision + 1;
        source.UpdatedUtc = DateTime.UtcNow;
        source.UpdatedBy = job.RequestedBy;
        await _store.UpdateSourceExtractionMetaAsync(source, expectedRevision, cancellationToken).ConfigureAwait(false);
        expectedRevision = source.Revision;

        string? culture = string.IsNullOrEmpty(source.Culture) ? null : source.Culture;
        GenerationContentSnapshot? snapshot = await _contentReader
            .GetAsync(source.ContentKey, culture, cancellationToken)
            .ConfigureAwait(false);

        if (snapshot is null)
        {
            source.Status = KnowledgeSourceStatus.Missing;
            source.LastError = "Content node was not found.";
            source.Revision = expectedRevision + 1;
            source.UpdatedUtc = DateTime.UtcNow;
            await _store.UpdateSourceExtractionMetaAsync(source, expectedRevision, cancellationToken).ConfigureAwait(false);
            progress.Failed++;
            return;
        }

        if (snapshot.IsExcluded)
        {
            source.Status = KnowledgeSourceStatus.Inaccessible;
            source.LastError = snapshot.ExclusionReason ?? "Content type is excluded.";
            source.Revision = expectedRevision + 1;
            source.UpdatedUtc = DateTime.UtcNow;
            await _store.UpdateSourceExtractionMetaAsync(source, expectedRevision, cancellationToken).ConfigureAwait(false);
            progress.Skipped++;
            return;
        }

        ContentTypeProfile? typeProfile = schema.DocumentTypes.FirstOrDefault(t => t.Key == snapshot.ContentTypeKey)
            ?? schema.ElementTypes.FirstOrDefault(t => t.Key == snapshot.ContentTypeKey);

        SemanticEffectiveMappingsResponse effective = await _mappings
            .GetEffectiveAsync(snapshot.ContentTypeKey, source.SiteRootKey, culture, cancellationToken)
            .ConfigureAwait(false);
        var roleByAlias = effective.Mappings
            .Where(m => string.Equals(m.Disposition, SemanticMappingDisposition.Property, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(m.PropertyAlias))
            .GroupBy(m => m.PropertyAlias!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Role, StringComparer.OrdinalIgnoreCase);

        PropertyCapability? ResolveElementProperty(Guid elementTypeKey, string propertyAlias)
        {
            ContentTypeProfile? element = schema.ElementTypes.FirstOrDefault(t => t.Key == elementTypeKey)
                ?? schema.DocumentTypes.FirstOrDefault(t => t.Key == elementTypeKey);
            return element?.Properties.FirstOrDefault(p =>
                string.Equals(p.Alias, propertyAlias, StringComparison.OrdinalIgnoreCase));
        }

        var fragments = new List<KnowledgeExtractedFragment>();
        IReadOnlyList<PropertyCapability> properties = typeProfile?.Properties ?? [];
        foreach (PropertyCapability property in properties)
        {
            snapshot.PropertyValues.TryGetValue(property.Alias, out string? raw);
            roleByAlias.TryGetValue(property.Alias, out string? role);
            var ctx = new KnowledgePropertyExtractionContext
            {
                ContentKey = source.ContentKey,
                ContentTypeKey = snapshot.ContentTypeKey,
                PropertyAlias = property.Alias,
                EditorKind = property.Kind,
                RawValue = raw,
                Culture = source.Culture,
                SourceRevision = snapshot.ContentVersionId,
                SemanticRole = role,
                MaxTextLength = options.EffectiveMaxExtractedTextLength,
                MaxBlockNestingDepth = options.EffectiveMaxBlockNestingDepth,
                MaxBlockItemsPerProperty = options.EffectiveMaxBlockItemsPerProperty,
                ResolveElementProperty = ResolveElementProperty,
            };

            if (!property.Supported)
            {
                fragments.Add(new KnowledgeExtractedFragment
                {
                    PropertyAlias = property.Alias,
                    SemanticRole = role,
                    Text = string.Empty,
                    Status = KnowledgeItemExtractionStatus.SkippedUnsupported,
                    SkipReason = property.UnsupportedReason ?? "Unsupported editor.",
                });
                continue;
            }

            fragments.AddRange(_router.Extract(ctx));
        }

        DateTime now = DateTime.UtcNow;
        var items = new List<KnowledgeItemDto>();
        int skippedHere = 0;
        int failedHere = 0;
        int truncatedHere = 0;
        foreach (KnowledgeExtractedFragment fragment in fragments)
        {
            if (fragment.Status == KnowledgeItemExtractionStatus.SkippedUnsupported
                || fragment.Status == KnowledgeItemExtractionStatus.Failed)
            {
                if (fragment.Status == KnowledgeItemExtractionStatus.SkippedUnsupported)
                {
                    skippedHere++;
                    progress.Skipped++;
                }
                else
                {
                    failedHere++;
                    progress.Failed++;
                }

                // Persist skipped/failed markers only when they carry text; empty unsupported rows stay uncounted in storage.
                if (string.IsNullOrWhiteSpace(fragment.Text))
                    continue;
            }

            if (items.Count >= options.EffectiveMaxItemsPerSource)
            {
                truncatedHere++;
                progress.Truncated++;
                break;
            }

            string fingerprint = KnowledgeFingerprint.ComputeItem(
                source.ContentKey,
                source.Culture,
                snapshot.ContentVersionId,
                fragment.PropertyAlias,
                fragment.BlockElementKey,
                fragment.Text);

            items.Add(new KnowledgeItemDto
            {
                Id = Guid.NewGuid(),
                ProfileId = source.ProfileId,
                SourceId = source.Id,
                SiteRootKey = source.SiteRootKey,
                ContentKey = source.ContentKey,
                ContentTypeKey = snapshot.ContentTypeKey,
                PropertyAlias = Truncate(fragment.PropertyAlias, 255),
                BlockElementKey = fragment.BlockElementKey,
                Culture = source.Culture,
                SemanticRole = fragment.SemanticRole?.Trim() ?? string.Empty,
                ExtractedText = fragment.Text,
                SourceRevision = snapshot.ContentVersionId,
                ExtractedUtc = now,
                ContentFingerprint = fingerprint,
                ExtractionStatus = fragment.Status,
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = job.RequestedBy,
                UpdatedUtc = now,
                UpdatedBy = job.RequestedBy,
            });

            if (fragment.Status is KnowledgeItemExtractionStatus.Extracted or KnowledgeItemExtractionStatus.Truncated)
                progress.Extracted++;

            if (fragment.Status == KnowledgeItemExtractionStatus.Truncated)
            {
                truncatedHere++;
                progress.Truncated++;
            }
        }

        string sourceFingerprint = KnowledgeFingerprint.ComputeSource(
            items
                .OrderBy(i => i.ContentKey)
                .ThenBy(i => i.PropertyAlias, StringComparer.Ordinal)
                .ThenBy(i => i.BlockElementKey)
                .ThenBy(i => i.Culture, StringComparer.Ordinal)
                .ThenBy(i => i.ContentFingerprint, StringComparer.Ordinal)
                .Select(i => i.ContentFingerprint));

        bool partial = skippedHere > 0 || failedHere > 0 || truncatedHere > 0
            || items.Any(i => i.ExtractionStatus == KnowledgeItemExtractionStatus.Truncated);

        source.SourceRevision = snapshot.ContentVersionId;
        source.ExtractedUtc = now;
        source.ContentFingerprint = sourceFingerprint;
        source.LastError = null;
        source.ItemCount = items.Count;
        source.Status = partial ? KnowledgeSourceStatus.PartiallyExtracted : KnowledgeSourceStatus.Extracted;
        source.Revision = expectedRevision + 1;
        source.UpdatedUtc = now;
        source.UpdatedBy = job.RequestedBy;

        await _store.ReplaceSourceItemsAsync(source, expectedRevision, items, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<KnowledgeSourceDto>> ResolveTargetSourcesAsync(
        Guid profileId,
        Guid siteRootKey,
        IReadOnlyList<Guid>? sourceIds,
        IReadOnlyList<Guid>? contentKeys,
        IUser user,
        string culture,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeSourceDto> all = await _profiles.ListKnowledgeSourcesAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        IEnumerable<KnowledgeSourceDto> query = all.Where(s => s.SiteRootKey == siteRootKey);

        if (sourceIds is { Count: > 0 })
            query = query.Where(s => sourceIds.Contains(s.Id));
        if (contentKeys is { Count: > 0 })
            query = query.Where(s => contentKeys.Contains(s.ContentKey));

        // Auto-register content nodes as sources when only content keys were supplied and no source exists yet.
        List<KnowledgeSourceDto> list = query.ToList();
        if (contentKeys is { Count: > 0 })
        {
            foreach (Guid contentKey in contentKeys.Where(k => k != Guid.Empty))
            {
                if (list.Any(s => s.ContentKey == contentKey))
                    continue;

                try
                {
                    await _knowledgeContent.EnsureContentScopedToSiteAsync(user, contentKey, siteRootKey, culture, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (BusinessProfileServiceException)
                {
                    continue;
                }

                ContentInventoryItem? item = await _inventory.GetItemAsync(user, contentKey, culture, cancellationToken)
                    .ConfigureAwait(false);
                DateTime now = DateTime.UtcNow;
                var dto = new KnowledgeSourceDto
                {
                    Id = Guid.NewGuid(),
                    ProfileId = profileId,
                    SourceKind = KnowledgeSourceKind.ContentNode,
                    ContentKey = contentKey,
                    SiteRootKey = siteRootKey,
                    Culture = culture,
                    DisplayLabel = item?.Name,
                    Status = KnowledgeSourceStatus.Registered,
                    Revision = 1,
                    CreatedUtc = now,
                    CreatedBy = user.Key,
                    UpdatedUtc = now,
                    UpdatedBy = user.Key,
                };
                await _profiles.InsertKnowledgeSourceAsync(
                        dto,
                        new BusinessAuditDto
                        {
                            Id = Guid.NewGuid(),
                            OccurredUtc = now,
                            ActorKey = user.Key,
                            Action = BusinessAuditAction.KnowledgeRegister,
                            EntityKind = BusinessAuditEntityKind.KnowledgeSource,
                            EntityId = dto.Id,
                            ProfileId = profileId,
                            Detail = "auto-register-for-extraction",
                        },
                        cancellationToken)
                    .ConfigureAwait(false);
                list.Add(dto);
            }
        }

        return list;
    }

    private async Task<KnowledgeSourceView> ToAuthorizedSourceViewAsync(
        IUser user,
        KnowledgeSourceDto dto,
        CancellationToken cancellationToken)
    {
        var view = new KnowledgeSourceView
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            SourceKind = dto.SourceKind,
            ContentKey = dto.ContentKey == Guid.Empty ? null : dto.ContentKey,
            SiteRootKey = dto.SiteRootKey,
            Culture = dto.Culture,
            DisplayLabel = dto.DisplayLabel,
            ManualText = dto.ManualText,
            SourceRevision = dto.SourceRevision,
            ExtractedUtc = dto.ExtractedUtc,
            ContentFingerprint = dto.ContentFingerprint,
            LastError = dto.LastError,
            ItemCount = dto.ItemCount,
            Status = dto.Status,
            Revision = dto.Revision,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
            ContentAccessible = true,
        };

        if (dto.ContentKey == Guid.Empty)
            return view;

        try
        {
            await _knowledgeContent.EnsureContentScopedToSiteAsync(
                    user,
                    dto.ContentKey,
                    dto.SiteRootKey,
                    dto.Culture,
                    cancellationToken)
                .ConfigureAwait(false);
            return view;
        }
        catch (BusinessProfileValidationException)
        {
            return RedactSource(view);
        }
        catch (BusinessProfileForbiddenException)
        {
            return RedactSource(view);
        }
    }

    private async Task<KnowledgeItemView> ToItemViewAsync(
        IUser user,
        KnowledgeItemDto item,
        CancellationToken cancellationToken)
    {
        bool accessible = true;
        Guid? contentKey = item.ContentKey;
        string text = item.ExtractedText;
        try
        {
            await _knowledgeContent.EnsureContentScopedToSiteAsync(
                    user,
                    item.ContentKey,
                    item.SiteRootKey,
                    item.Culture,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (BusinessProfileServiceException)
        {
            accessible = false;
            contentKey = null;
            text = string.Empty;
        }

        string? role = string.IsNullOrWhiteSpace(item.SemanticRole) ? null : item.SemanticRole;
        return new KnowledgeItemView
        {
            Id = item.Id,
            ProfileId = item.ProfileId,
            SourceId = item.SourceId,
            SiteRootKey = item.SiteRootKey,
            ContentKey = contentKey,
            ContentTypeKey = item.ContentTypeKey,
            PropertyAlias = item.PropertyAlias,
            BlockElementKey = item.BlockElementKey == Guid.Empty ? null : item.BlockElementKey,
            Culture = item.Culture,
            SemanticRole = role,
            KnowledgeCategory = KnowledgeSemanticCategories.FromSemanticRole(role),
            ExtractedText = text,
            SourceRevision = item.SourceRevision,
            ExtractedUtc = item.ExtractedUtc,
            ContentFingerprint = item.ContentFingerprint,
            ExtractionStatus = item.ExtractionStatus,
            Revision = item.Revision,
            ContentAccessible = accessible,
        };
    }

    private static KnowledgeSourceView RedactSource(KnowledgeSourceView view) =>
        new()
        {
            Id = view.Id,
            ProfileId = view.ProfileId,
            SourceKind = view.SourceKind,
            ContentKey = null,
            SiteRootKey = view.SiteRootKey,
            Culture = view.Culture,
            DisplayLabel = "(content inaccessible)",
            ManualText = null,
            SourceRevision = null,
            ExtractedUtc = view.ExtractedUtc,
            ContentFingerprint = null,
            LastError = null,
            ItemCount = view.ItemCount,
            Status = view.Status,
            Revision = view.Revision,
            UpdatedUtc = view.UpdatedUtc,
            UpdatedBy = view.UpdatedBy,
            ContentAccessible = false,
        };

    private static void AddCandidate(
        List<KnowledgeEligibleContentView> candidates,
        Dictionary<Guid, KnowledgeSourceDto> byContent,
        ContentInventoryItem item,
        Guid siteRootKey,
        string culture)
    {
        if (candidates.Any(c => c.ContentKey == item.Key))
            return;

        byContent.TryGetValue(item.Key, out KnowledgeSourceDto? existing);
        candidates.Add(new KnowledgeEligibleContentView
        {
            ContentKey = item.Key,
            Name = item.Name,
            ContentTypeKey = Guid.Empty,
            ContentTypeAlias = item.DocumentTypeAlias,
            SiteRootKey = siteRootKey,
            Culture = string.IsNullOrEmpty(culture) ? item.Culture : culture,
            AlreadyRegistered = existing is not null,
            ExistingSourceId = existing?.Id,
        });
    }

    private static KnowledgeExtractionJobView ToJobView(KnowledgeExtractionJobDto job)
    {
        KnowledgeExtractionProgress progress;
        try
        {
            progress = JsonSerializer.Deserialize<KnowledgeExtractionProgress>(job.ProgressJson, JsonOptions)
                ?? new KnowledgeExtractionProgress();
        }
        catch (JsonException)
        {
            progress = new KnowledgeExtractionProgress();
        }

        return new KnowledgeExtractionJobView
        {
            Id = job.Id,
            ProfileId = job.ProfileId,
            State = job.State,
            Revision = job.Revision,
            SiteRootKey = job.SiteRootKey,
            Culture = job.Culture,
            Progress = progress,
            FailureMessage = string.IsNullOrWhiteSpace(job.FailureMessage) ? null : job.FailureMessage,
            AttemptCount = job.AttemptCount,
            CreatedUtc = job.CreatedUtc,
            UpdatedUtc = job.UpdatedUtc,
            CompletedUtc = job.CompletedUtc,
            CancelRequested = job.CancelRequestedUtc is not null,
        };
    }

    private void EnsureEnabled()
    {
        if (!_options.CurrentValue.Enabled)
            throw new KnowledgeExtractionValidationException("Knowledge extraction is disabled.");
    }

    private void EnsureSettingsManager(IUser user)
    {
        if (!_access.HasSettingsSection(user))
            throw new KnowledgeExtractionForbiddenException(
                "Settings section access is required to manage knowledge extraction.");
    }

    private async Task EnsureProfileExistsAsync(Guid profileId, CancellationToken cancellationToken)
    {
        BusinessProfileDto? profile = await _profiles.GetProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
            throw new KnowledgeExtractionNotFoundException("Business profile was not found.");
    }

    private async Task EnsureSiteBrowseAsync(IUser user, Guid siteRootKey, CancellationToken cancellationToken)
    {
        if (siteRootKey == Guid.Empty)
            throw new KnowledgeExtractionValidationException("siteRootKey is required.");
        await _websiteRoots.EnsureWebsiteRootAsync(siteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            throw new KnowledgeExtractionForbiddenException("Browse permission is required on the website root.");
    }

    private async Task<string> NormalizeCultureAsync(string? culture, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(culture))
            return ContentStudioPersistenceConstants.AllCulturesSentinel;
        return await _cultures.NormalizeConfiguredCultureAsync(culture, cancellationToken).ConfigureAwait(false);
    }

    private static string DeriveIdempotencyKey(Guid profileId, Guid userKey, KnowledgeExtractionStartRequest request)
    {
        string raw = string.Join(
            '|',
            profileId.ToString("N"),
            userKey.ToString("N"),
            request.SiteRootKey.ToString("N"),
            request.Culture ?? string.Empty,
            string.Join(',', (request.SourceIds ?? []).OrderBy(x => x)),
            string.Join(',', (request.ContentKeys ?? []).OrderBy(x => x)),
            request.IncludeDescendants,
            request.MaxDescendants);
        return "kx:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)))[..40].ToLowerInvariant();
    }

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
