using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Semantics;

/// <summary>Lets AI choose fields for the roles that nobody decided. A person starts it and can change every choice.</summary>
public interface IAiMappingService
{
    Task<AiMappingStatus> GetStatusAsync(Guid? contentTypeKey, IUser user, CancellationToken cancellationToken = default);

    Task<AiMappingRun> StartAsync(AiMappingRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<AiMappingRun?> GetAsync(Guid jobId, IUser user, CancellationToken cancellationToken = default);
}

public sealed class AiMappingService : IAiMappingService
{
    internal const string ConsentMissing =
        "The AI connection may not receive guidance about your content types. Grant consent for it under AI connections first.";

    private const string NoConnection = "Add an AI connection and allow it to receive content first.";

    private readonly AiMappingGaps _gaps;
    private readonly ISchemaDiscoveryService _schema;
    private readonly IComponentIntelligenceService _components;
    private readonly IAiConnectionService _connections;
    private readonly IAiConnectionStore _connectionStore;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IContentStudioAccessService _access;
    private readonly IContentService _content;
    private readonly IGenerationJobStore _jobs;
    private readonly IProposalStore _proposals;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;

    public AiMappingService(
        AiMappingGaps gaps,
        ISchemaDiscoveryService schema,
        IComponentIntelligenceService components,
        IAiConnectionService connections,
        IAiConnectionStore connectionStore,
        BusinessDiscoveryAuthorizationGuard authorization,
        IContentStudioAccessService access,
        IContentService content,
        IGenerationJobStore jobs,
        IProposalStore proposals,
        IOptionsMonitor<ContentStudioAiJobsOptions> options)
    {
        _gaps = gaps ?? throw new ArgumentNullException(nameof(gaps));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _connectionStore = connectionStore ?? throw new ArgumentNullException(nameof(connectionStore));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<AiMappingStatus> GetStatusAsync(Guid? contentTypeKey, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        int open = (await _gaps.FindAsync(contentTypeKey, cancellationToken).ConfigureAwait(false)).Count
            + (await OpenBlocksAsync(contentTypeKey, cancellationToken).ConfigureAwait(false)).Count;
        if (open == 0)
            return new AiMappingStatus(0, null, null, null, null, false);
        (Usable? usable, string? reason) = await FindConnectionAsync(user, cancellationToken).ConfigureAwait(false);
        GenerationJobDto? running = await FindRunningAsync(contentTypeKey, user, cancellationToken).ConfigureAwait(false);
        bool asked = (await ListFinishedAsync(user, cancellationToken).ConfigureAwait(false))
            .Any(r => !r.Result.Incomplete && (r.ContentTypeKey is null || r.ContentTypeKey == contentTypeKey));
        return new AiMappingStatus(open, usable?.Connection.DisplayName, usable?.Connection.EndpointHost, reason, running?.Id, asked);
    }

    public async Task<AiMappingRun> StartAsync(AiMappingRequest request, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        if (!_access.HasSettingsSection(user))
            throw new PagePlanningForbiddenException("Changing field mappings needs access to Settings.");
        if (request.RequestId == Guid.Empty)
            throw new PagePlanningValidationException("requestId is required.");

        string key = Hash($"field-mapping:{user.Key:N}:{request.RequestId:N}:{request.ContentTypeKey:N}");
        if (await _jobs.FindByIdempotencyKeyAsync(key, cancellationToken).ConfigureAwait(false) is { } repeated)
            return View(repeated, []);

        if (await FindRunningAsync(request.ContentTypeKey, user, cancellationToken).ConfigureAwait(false) is { } running)
            return View(running, []);

        (Usable? usable, string? reason) = await FindConnectionAsync(user, cancellationToken).ConfigureAwait(false);
        if (usable is null)
            throw new PagePlanningValidationException(reason ?? NoConnection);
        AiConnectionDto connection = await _connectionStore.GetConnectionAsync(usable.Connection.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningValidationException(NoConnection);
        IReadOnlyList<AiMappingType> open = await _gaps.FindAsync(request.ContentTypeKey, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ComponentIntelligenceEntry> blocks = await OpenBlocksAsync(request.ContentTypeKey, cancellationToken).ConfigureAwait(false);
        if (open.Count == 0 && blocks.Count == 0)
            throw new PagePlanningValidationException("Every field that Content Studio can use has been decided already.");

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        try
        {
            await GenerationJobService.EnsureCapsAsync(_jobs, user.Key, usable.Site, options, cancellationToken).ConfigureAwait(false);
        }
        catch (GenerationJobCapException ex)
        {
            throw new PagePlanningValidationException(ex.Message);
        }

        AiMappingItem? last = (await ListFinishedAsync(user, cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(r => r.ContentTypeKey == request.ContentTypeKey).Result;
        string? resumeAfter = last is { Incomplete: true } ? last.Reached : null;
        open = [.. open.Where(t => string.CompareOrdinal(t.Type.Alias, resumeAfter) > 0)];

        DateTime now = DateTime.UtcNow;
        int estimate = AiMappingPrompt.Estimate(open) + AiBlockPurposes.Estimate(blocks);
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Queued,
            Revision = 1,
            SiteRootKey = usable.Site,
            ContentKey = usable.Site,
            ScopeKind = "Schema",
            JobType = PagePlanJobTypes.FieldMapping,
            JobContextJson = JsonSerializer.Serialize(new AiMappingJobContext(request.ContentTypeKey, PagePlanConnectionFence.Capture(connection), resumeAfter)),
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = Hash($"{user.Key:N}:{usable.Site:N}"),
            ProviderConnectionId = connection.Id,
            ProviderId = connection.ProviderId,
            ModelId = connection.ModelId ?? string.Empty,
            PromptTemplateVersion = AiMappingPrompt.Version,
            IdempotencyKey = key,
            MaxAttempts = options.EffectiveMaxAttempts,
            DeadlineUtc = now.AddHours(24),
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            EstimatedTokens = estimate,
            UsageEstimated = true,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(options.EffectiveRetentionDays),
        };
        GenerationJobCreateResult created = await _jobs.CreateAsync(
                job,
                new GenerationJobAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = user.Key,
                    Action = GenerationJobAuditActions.JobRequested,
                    JobId = job.Id,
                    CorrelationId = job.CorrelationId,
                    Detail = $"{job.JobType};types={open.Count};blocks={blocks.Count};estimated={estimate}",
                },
                cancellationToken)
            .ConfigureAwait(false);
        return View(created.Job, []);
    }

    public async Task<AiMappingRun?> GetAsync(Guid jobId, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        GenerationJobDto? job = await _jobs.GetAsync(jobId, cancellationToken).ConfigureAwait(false);
        if (job?.JobType != PagePlanJobTypes.FieldMapping
            || !_access.HasSettingsSection(user)
            || !await _access.CanBrowseAsync(user, job.SiteRootKey, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return View(job, job.ProposalId == Guid.Empty
            ? []
            : await _proposals.ListItemsAsync(job.ProposalId, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<ComponentIntelligenceEntry>> OpenBlocksAsync(Guid? contentTypeKey, CancellationToken cancellationToken) =>
        AiBlockPurposes.Open(await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false), contentTypeKey);

    private async Task<GenerationJobDto?> FindRunningAsync(Guid? contentTypeKey, IUser user, CancellationToken cancellationToken) =>
        (await ListRecentAsync(user, cancellationToken).ConfigureAwait(false)).FirstOrDefault(j =>
            GenerationJobStates.IsActive(j.State)
            && j.CancelRequestedUtc is null
            && AiMappingJobExecutor.ReadContext(j)?.ContentTypeKey == contentTypeKey);

    /// <summary>
    /// This person's finished runs since the last change of a type, newest first. A gap that AI left open stays open, so
    /// without this the same question would be offered on every visit.
    /// </summary>
    private async Task<IReadOnlyList<(Guid? ContentTypeKey, AiMappingItem Result)>> ListFinishedAsync(IUser user, CancellationToken cancellationToken)
    {
        string fingerprint = (await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false)).Fingerprint;
        List<(Guid?, AiMappingItem)> runs = [];
        foreach (GenerationJobDto job in (await ListRecentAsync(user, cancellationToken).ConfigureAwait(false)).Where(j => j.State == GenerationJobStates.Completed))
        {
            if (await _proposals.GetAsync(job.ProposalId, cancellationToken).ConfigureAwait(false) is not { } result || result.SchemaFingerprint != fingerprint)
                break;
            IReadOnlyList<ProposalItemDto> items = await _proposals.ListItemsAsync(result.Id, cancellationToken).ConfigureAwait(false);
            if (AiMappingJobExecutor.ReadContext(job) is { } context && items.Select(i => Read(i.ConstraintsJson)).FirstOrDefault() is { } item)
                runs.Add((context.ContentTypeKey, item));
        }

        return runs;
    }

    private async Task<IEnumerable<GenerationJobDto>> ListRecentAsync(IUser user, CancellationToken cancellationToken) =>
        (await _jobs
            .ListAsync(new GenerationJobListQuery { RequestedByPrincipalKey = user.Key, Take = 50 }, cancellationToken)
            .ConfigureAwait(false)).Items.Where(j => j.JobType == PagePlanJobTypes.FieldMapping);

    /// <summary>
    /// The first connection that is ready and allowed for a website of this person. Mappings count for every website, so
    /// it does not matter which one, and nobody has to choose.
    /// </summary>
    private async Task<(Usable? Usable, string? Reason)> FindConnectionAsync(IUser user, CancellationToken cancellationToken)
    {
        if (!_options.CurrentValue.Enabled)
            return (null, "Generation jobs are disabled for this deployment.");

        AiConnectionView[] ready =
        [
            .. (await _connections.ListAuthorizedAsync(user, cancellationToken).ConfigureAwait(false))
                .Where(c => c is { Enabled: true, Status: AiConnectionStatus.Available }),
        ];
        if (ready.Length == 0)
            return (null, NoConnection);

        List<Guid> sites = [];
        foreach (IContent root in _content.GetRootContent().Where(c => !c.Trashed).OrderBy(c => c.SortOrder))
        {
            if (await _access.CanBrowseAsync(user, root.Key, cancellationToken).ConfigureAwait(false))
                sites.Add(root.Key);
        }

        foreach (AiConnectionView connection in ready)
        {
            foreach (Guid site in sites.Where(s => connection.SiteScopeKey == Guid.Empty || connection.SiteScopeKey == s))
            {
                var probe = new GenerationJobDto { SiteRootKey = site, ContentKey = site, ProviderConnectionId = connection.Id };
                if (await _authorization.HasConsentForAsync(probe, AiConsentDataCategory.SemanticGuidance, cancellationToken).ConfigureAwait(false))
                    return (new Usable(connection, site), null);
            }
        }

        return (null, ConsentMissing);
    }

    private static AiMappingRun View(GenerationJobDto job, IReadOnlyList<ProposalItemDto> items)
    {
        AiMappingItem[] read = [.. items.Select(i => Read(i.ConstraintsJson)).OfType<AiMappingItem>()];
        return new AiMappingRun(
            job.Id,
            job.State,
            string.IsNullOrEmpty(job.FailureMessageScrubbed) ? null : job.FailureMessageScrubbed,
            [.. read.SelectMany(i => i.Types)],
            read.Any(i => i.Incomplete));
    }

    private static AiMappingItem? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<AiMappingItem>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];

    private sealed record Usable(AiConnectionView Connection, Guid Site);
}
