using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Jobs;

public sealed class GenerationJobService : IGenerationJobService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly IGenerationJobStore _store;
    private readonly IContentStudioAccessService _access;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;

    public GenerationJobService(
        IGenerationJobStore store,
        IContentStudioAccessService access,
        IOptionsMonitor<ContentStudioAiJobsOptions> options)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _options = options ?? throw new ArgumentNullException(nameof(options));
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

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        int estimated = Math.Clamp(request.EstimatedUsage ?? EstimateUsage(request), 1, 100_000);
        string bound = BindConfirmation(user.Key, request, estimated);
        return new GenerationJobEstimate
        {
            EstimatedUsage = estimated,
            RequiresConfirmation = estimated >= 2_000,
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

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        int estimated = Math.Clamp(request.EstimatedUsage ?? EstimateUsage(request), 1, 100_000);
        if (estimated >= 2_000)
        {
            string expected = BindConfirmation(user.Key, request, estimated);
            if (!string.Equals(request.ConfirmationBound, expected, StringComparison.Ordinal))
                throw new GenerationJobValidationException(
                    "A confirmation bound to this estimate is required before enqueueing large jobs.");
        }

        await EnsureCapsAsync(user.Key, request.SiteRootKey, options, cancellationToken).ConfigureAwait(false);

        DateTime now = DateTime.UtcNow;
        string idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? DeriveIdempotencyKey(user.Key, request)
            : request.IdempotencyKey.Trim();
        if (idempotencyKey.Length > 128)
            throw new GenerationJobValidationException("Idempotency key must be 128 characters or fewer.");

        IReadOnlyList<string> roles = NormalizeRoles(request.RequestedRoles);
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
            PromptTemplateVersion = GenerationPromptTemplates.Version,
            BriefText = NormalizeBrief(request.Brief),
            ContentVersionId = request.ContentVersionId?.Trim() ?? string.Empty,
            ContentUpdateUtc = request.ContentUpdateUtc,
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
        return ToView(result.Job);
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
        CancellationToken cancellationToken = default)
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

        // Scope history to the caller unless they browsed a specific site/document they can access.
        var query = new GenerationJobListQuery
        {
            SiteRootKey = siteRootKey,
            ContentKey = contentKey,
            RequestedByPrincipalKey = siteRootKey is null && contentKey is null ? user.Key : null,
            State = state,
            Skip = skip,
            Take = take,
        };

        GenerationJobListResult result = await _store.ListAsync(query, cancellationToken).ConfigureAwait(false);
        List<GenerationJobView> views = [];
        foreach (GenerationJobDto job in result.Items)
        {
            if (await CanViewAsync(user, job, cancellationToken).ConfigureAwait(false))
                views.Add(ToView(job));
        }

        return new GenerationJobListView
        {
            Items = views,
            Total = result.Total,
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
    }

    private async Task EnsureCapsAsync(
        Guid principalKey,
        Guid siteRootKey,
        ContentStudioAiJobsOptions options,
        CancellationToken cancellationToken)
    {
        int queued = await _store.CountByStateAsync(GenerationJobStates.Queued, cancellationToken).ConfigureAwait(false);
        if (queued >= options.MaxQueuedJobs)
            throw new GenerationJobCapException($"The maximum number of queued jobs ({options.MaxQueuedJobs}) has been reached.");

        int running = await _store.CountByStateAsync(GenerationJobStates.Running, cancellationToken).ConfigureAwait(false);
        if (running >= options.MaxRunningJobs)
            throw new GenerationJobCapException($"The maximum number of running jobs ({options.MaxRunningJobs}) has been reached.");

        DateTime day = DateTime.UtcNow.Date;
        int userDay = await _store.CountCreatedByPrincipalOnDayAsync(principalKey, day, cancellationToken).ConfigureAwait(false);
        if (userDay >= options.MaxJobsPerUserPerDay)
            throw new GenerationJobCapException($"Daily job cap for this user ({options.MaxJobsPerUserPerDay}) has been reached.");

        int siteDay = await _store.CountCreatedBySiteOnDayAsync(siteRootKey, day, cancellationToken).ConfigureAwait(false);
        if (siteDay >= options.MaxJobsPerSitePerDay)
            throw new GenerationJobCapException($"Daily job cap for this site ({options.MaxJobsPerSitePerDay}) has been reached.");
    }

    private async Task<bool> CanViewAsync(IUser user, GenerationJobDto job, CancellationToken cancellationToken)
    {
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

    private static int EstimateUsage(GenerationJobSubmitRequest request) =>
        100 + (NormalizeRoles(request.RequestedRoles).Count * 40);

    private static string DeriveIdempotencyKey(Guid principalKey, GenerationJobSubmitRequest request)
    {
        string material = string.Join('|',
            principalKey.ToString("N"),
            request.ContentKey.ToString("N"),
            request.Culture ?? string.Empty,
            request.ScopeKind,
            string.Join(',', NormalizeRoles(request.RequestedRoles)),
            request.ContentVersionId ?? string.Empty,
            request.ProviderConnectionId.ToString("N"));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string BindConfirmation(Guid principalKey, GenerationJobSubmitRequest request, int estimatedTokens)
    {
        string material = string.Join('|',
            principalKey.ToString("N"),
            request.ContentKey.ToString("N"),
            request.SiteRootKey.ToString("N"),
            estimatedTokens.ToString(),
            string.Join(',', NormalizeRoles(request.RequestedRoles)),
            request.ProviderConnectionId.ToString("N"));
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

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
