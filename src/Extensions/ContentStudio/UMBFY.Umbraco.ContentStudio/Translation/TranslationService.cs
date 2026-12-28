using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Translation;

/// <summary>Translates one page into another language, or improves its texts, for review, and saves accepted texts as a draft. Never publishes.</summary>
public interface ITranslationService
{
    /// <summary>What would be translated, what would not and why, and the expected use. Sends nothing to an AI provider.</summary>
    Task<TranslationPreview> PreviewAsync(TranslationRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<GenerationJobView> StartAsync(TranslationStartRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<TranslationView?> GetAsync(Guid proposalId, IUser user, CancellationToken cancellationToken = default);

    Task<TranslationView> ApplyAsync(Guid proposalId, TranslationApplyRequest request, IUser user, CancellationToken cancellationToken = default);

    /// <summary>Closes a translation that nobody wants. The page does not change.</summary>
    Task<TranslationView> RejectAsync(Guid proposalId, int expectedRevision, IUser user, CancellationToken cancellationToken = default);
}

public sealed class TranslationService : ITranslationService
{
    internal const string NothingToImprove = "This page has no text to improve yet.";

    private readonly TranslationSource _source;
    private readonly ITranslationContent _content;
    private readonly IGenerationJobStore _jobs;
    private readonly IProposalStore _proposals;
    private readonly IAiRoutingService _routing;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly IAiKeyRingHealthService _keyRing;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly PageTextBusinessContext _business;
    private readonly IDataProtector _protector;
    private readonly ILogger<TranslationService> _logger;
    private readonly IContentStudioPlan? _plan;

    public TranslationService(
        TranslationSource source,
        ITranslationContent content,
        IGenerationJobStore jobs,
        IProposalStore proposals,
        IAiRoutingService routing,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        IAiKeyRingHealthService keyRing,
        BusinessDiscoveryAuthorizationGuard authorization,
        PageTextBusinessContext business,
        IDataProtectionProvider dataProtection,
        ILogger<TranslationService> logger,
        IContentStudioPlan? plan = null)
    {
        _plan = plan;
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _business = business ?? throw new ArgumentNullException(nameof(business));
        ArgumentNullException.ThrowIfNull(dataProtection);
        _protector = dataProtection.CreateProtector("UMBFY.ContentStudio.Translation.Confirmation.v1");
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<TranslationPreview> PreviewAsync(TranslationRequest request, IUser user, CancellationToken cancellationToken = default)
    {
        Prepared prepared = await PrepareAsync(request, user, cancellationToken).ConfigureAwait(false);
        if (await _authorization.PageTextRefusalAsync(
                new GenerationJobDto
                {
                    SiteRootKey = request.SiteRootKey,
                    ContentKey = request.ContentKey,
                    ProviderConnectionId = request.ProviderConnectionId,
                    BriefText = request.Improvement?.Instructions ?? string.Empty,
                },
                cancellationToken).ConfigureAwait(false) is { } refused)
        {
            throw new PagePlanningValidationException(refused);
        }

        if (_plan is not null && request.Improvement is null)
        {
            await _plan.EnsurePagesLeftAsync([ContentStudioPlan.TranslatedPage(request.ContentKey, request.TargetCulture)], cancellationToken)
                .ConfigureAwait(false);
        }

        DateTime now = DateTime.UtcNow;
        DateTime expires = now.AddMinutes(15);
        IEnumerable<string> states = prepared.Page.States.Values;
        return new TranslationPreview
        {
            PageName = prepared.Page.Page.SourceName!,
            TextsToTranslate = prepared.Page.ToTranslate(request.ReplaceExisting).Count,
            MissingTexts = states.Count(s => s == TranslationTextStates.Missing),
            OutdatedTexts = states.Count(s => s == TranslationTextStates.Outdated),
            ExistingTexts = states.Count(s => s == TranslationTextStates.Existing),
            Skipped = [.. prepared.Page.Map.Skipped.Distinct()],
            EstimatedUsage = prepared.Estimate,
            IncludesBusinessContext = prepared.Business is not null,
            ContinuesWith = prepared.Route.NextNames,
            ConfirmationBound = PagePlanConfirmation.Issue(_protector, prepared.Binding, now, expires),
            ExpiresUtc = expires,
        };
    }

    public async Task<GenerationJobView> StartAsync(TranslationStartRequest request, IUser user, CancellationToken cancellationToken = default)
    {
        Prepared prepared = await PrepareAsync(request, user, cancellationToken).ConfigureAwait(false);
        if (prepared.Page.ToTranslate(request.ReplaceExisting).Count == 0)
            throw new PagePlanningValidationException(request.Improvement is null ? "Every text is already translated." : NothingToImprove);
        if (!PagePlanConfirmation.TryValidate(_protector, request.ConfirmationBound, prepared.Binding, DateTime.UtcNow, out _))
            throw new PagePlanningValidationException("The page changed or the estimate expired. Check the new estimate and confirm again.");

        string context = JsonSerializer.Serialize(new TranslationJobContext(
            request.SourceCulture, request.TargetCulture, request.ReplaceExisting, PagePlanConnectionFence.Capture(prepared.Route.Connection),
            request.Improvement, prepared.Business));
        string? supplied = request.IdempotencyKey?.Trim();
        if (supplied is { Length: > 128 })
            throw new PagePlanningValidationException("Idempotency key must be 128 characters or fewer.");
        string key = string.IsNullOrEmpty(supplied) ? Hash($"translation:{prepared.Binding}") : supplied;
        if (await _jobs.FindByIdempotencyKeyAsync(key, cancellationToken).ConfigureAwait(false) is { } existing)
            return Replay(existing);

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        try
        {
            await GenerationJobService.EnsureCapsAsync(_jobs, user.Key, request.SiteRootKey, options, cancellationToken).ConfigureAwait(false);
        }
        catch (GenerationJobCapException ex)
        {
            throw new PagePlanningValidationException(ex.Message);
        }

        DateTime now = DateTime.UtcNow;
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Queued,
            Revision = 1,
            SiteRootKey = request.SiteRootKey,
            ContentKey = request.ContentKey,
            Culture = request.TargetCulture,
            ScopeKind = "Document",
            JobType = JobType(request.Improvement),
            JobContextJson = context,
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = Hash($"{user.Key:N}:{request.ContentKey:N}"),
            ProviderConnectionId = request.ProviderConnectionId,
            ProviderId = prepared.Route.Connection.ProviderId,
            ModelId = prepared.Route.Connection.ModelId ?? string.Empty,
            AiRouteJson = prepared.Route.Job.Serialize(),
            PromptTemplateVersion = request.Improvement is null ? PagePlanPromptTemplates.TranslationVersion : PagePlanPromptTemplates.PageTextVersion,
            BriefText = request.Improvement?.Instructions ?? string.Empty,
            IdempotencyKey = key,
            MaxAttempts = options.EffectiveMaxAttempts,
            DeadlineUtc = now.AddHours(24),
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            EstimatedTokens = prepared.Estimate,
            UsageEstimated = true,
            SchemaFingerprint = prepared.Page.SchemaFingerprint,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(options.EffectiveRetentionDays),
            Priority = request.Priority,
        };
        GenerationJobCreateResult created = await _jobs.CreateAsync(
                job,
                Audit(job, user.Key, GenerationJobAuditActions.JobRequested,
                    $"{job.JobType};from={request.SourceCulture};to={request.TargetCulture};estimated={prepared.Estimate}"),
                cancellationToken)
            .ConfigureAwait(false);
        return created.Created ? GenerationJobService.ToView(created.Job) : Replay(created.Job);

        GenerationJobView Replay(GenerationJobDto stored)
        {
            if (stored.RequestedByPrincipalKey != user.Key)
                throw new PagePlanningNotFoundException();
            return stored.JobType == JobType(request.Improvement) && stored.ContentKey == request.ContentKey && stored.JobContextJson == context
                ? GenerationJobService.ToView(stored)
                : throw new PagePlanningValidationException("The idempotency key already belongs to a different request.");
        }
    }

    public async Task<TranslationView?> GetAsync(Guid proposalId, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (await FindAsync(proposalId, user, cancellationToken).ConfigureAwait(false) is not { } stored)
            return null;
        TranslationSnapshot? page = null;
        try
        {
            page = await LoadAsync(stored, user, null, cancellationToken).ConfigureAwait(false);
        }
        catch (PagePlanningValidationException)
        {
            // The page or its type changed. The translation stays readable, but nothing of it can be applied.
        }

        return View(stored, stored.Proposal.Revision, stored.Proposal.State, page);
    }

    public async Task<TranslationView> ApplyAsync(
        Guid proposalId, TranslationApplyRequest request, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        Stored stored = await FindAsync(proposalId, user, cancellationToken).ConfigureAwait(false) ?? throw new PagePlanningNotFoundException();
        ProposalDto proposal = stored.Proposal;

        // A repeated click or a lost response gets the same answer.
        if (proposal.State == ProposalStates.Applied)
            return View(stored, proposal.Revision, proposal.State, null);
        if (!ProposalStates.IsReviewable(proposal.State))
            throw new PagePlanningValidationException($"A translation in state '{proposal.State}' cannot be used.");
        if (proposal.Revision != request.ExpectedRevision)
            throw new PagePlanningConcurrencyException("This translation was updated by someone else. Reload and try again.");
        if (_options.CurrentValue.RequireFourEyes && stored.Job.RequestedByPrincipalKey == user.Key)
            throw new PagePlanningForbiddenException("Four-eyes review: another person must accept this translation.");

        Dictionary<string, TranslationText> accepted = stored.Groups.SelectMany(g => g.Texts)
            .Where(t => t.Translation.Length > 0 && request.AcceptedTextIds.Contains(t.Id, StringComparer.Ordinal))
            .ToDictionary(t => t.Id, StringComparer.Ordinal);
        if (accepted.Count == 0)
            throw new PagePlanningValidationException("Accept at least one translated text.");

        TranslationSnapshot page = await LoadAsync(
                stored, user, accepted.ToDictionary(t => t.Key, t => t.Value.Translation, StringComparer.Ordinal), cancellationToken)
            .ConfigureAwait(false);
        if (Changed(accepted.Values, page, stored.Context).Count > 0)
            throw new PagePlanningConcurrencyException("The page changed after it was translated. Translate the changed texts again.");

        for (int i = 0; i < stored.Items.Count; i++)
        {
            string[] ids = [.. stored.Groups[i].Texts.Select(t => t.Id).Where(accepted.ContainsKey)];
            ProposalItemDto item = stored.Items[i];
            item.ConstraintsJson = JsonSerializer.Serialize(stored.Groups[i] with { Applied = ids });
            if (item.ItemState != ProposalItemStates.Unsupported)
                item.Decision = item.ItemState = ids.Length > 0 ? ProposalItemStates.Accepted : ProposalItemStates.Rejected;
            item.DecidedBy = user.Key;
            item.DecidedUtc = DateTime.UtcNow;
        }

        // Taking the revision first means only one of two simultaneous requests goes on to save the page.
        if (!await _proposals.TryApplyDecisionsAsync(
                    proposal.Id, proposal.Revision, ProposalStates.PartiallyAccepted, stored.Items,
                    Audit(stored.Job, user.Key, ProposalAuditActions.ItemAccepted, $"{stored.Job.JobType};accepted={accepted.Count}"),
                    cancellationToken)
                .ConfigureAwait(false))
        {
            throw new PagePlanningConcurrencyException("This translation was updated by someone else. Reload and try again.");
        }

        string? name = stored.Context.Improvement is not null ? null
            : accepted.TryGetValue(TranslationMap.PageNameId, out TranslationText? translatedName) ? translatedName.Translation
            : page.Page.TargetName ?? page.Page.SourceName!;

        // A name in the original language is no title for this one, so only a translated name is used.
        StoredWrite? title = stored.Context.Improvement is null && (accepted.ContainsKey(TranslationMap.PageNameId) || page.Page.TargetName is not null)
            ? TranslationSource.SearchTitle(page, name)
            : null;
        if (!_content.SaveDraft(
                proposal.ContentKey, stored.Context.TargetCulture, name, title is null ? page.Map.Writes : [.. page.Map.Writes, title], user))
            throw new PagePlanningValidationException("Umbraco did not save the page.");

        foreach (ProposalItemDto item in stored.Items.Where(i => i.ItemState == ProposalItemStates.Accepted))
            item.ItemState = ProposalItemStates.Applied;

        // The page is saved now, so a cancelled request must not stop it from being recorded.
        bool recorded = await _proposals.TryApplyDecisionsAsync(
                proposal.Id, proposal.Revision + 1, ProposalStates.Applied, stored.Items,
                Audit(stored.Job, user.Key, ProposalAuditActions.Applied, $"{stored.Job.JobType};to={stored.Context.TargetCulture};draft-only"),
                CancellationToken.None)
            .ConfigureAwait(false);
        if (!recorded)
            _logger.LogWarning("A translation of {ContentKey} was saved but its proposal could not be marked applied.", proposal.ContentKey);

        return View(
            stored with { Groups = TranslationSource.ReadGroups(stored.Items) },
            proposal.Revision + (recorded ? 2 : 1), ProposalStates.Applied, null);
    }

    public async Task<TranslationView> RejectAsync(
        Guid proposalId, int expectedRevision, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        Stored stored = await FindAsync(proposalId, user, cancellationToken).ConfigureAwait(false) ?? throw new PagePlanningNotFoundException();
        ProposalDto proposal = stored.Proposal;
        if (proposal.State == ProposalStates.Rejected)
            return View(stored, proposal.Revision, proposal.State, null);
        if (!ProposalStates.IsReviewable(proposal.State))
            throw new PagePlanningValidationException($"A translation in state '{proposal.State}' cannot be rejected.");

        foreach (ProposalItemDto item in stored.Items.Where(i => i.ItemState != ProposalItemStates.Unsupported))
        {
            item.Decision = item.ItemState = ProposalItemStates.Rejected;
            item.DecidedBy = user.Key;
            item.DecidedUtc = DateTime.UtcNow;
        }

        if (proposal.Revision != expectedRevision
            || !await _proposals.TryApplyDecisionsAsync(
                    proposal.Id, proposal.Revision, ProposalStates.Rejected, stored.Items,
                    Audit(stored.Job, user.Key, ProposalAuditActions.RejectAll, stored.Job.JobType), cancellationToken)
                .ConfigureAwait(false))
        {
            throw new PagePlanningConcurrencyException("This translation was updated by someone else. Reload and try again.");
        }

        return View(stored, proposal.Revision + 1, ProposalStates.Rejected, null);
    }

    private async Task<Prepared> PrepareAsync(TranslationRequest request, IUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureEnabled();
        request.SourceCulture = request.SourceCulture.Trim();
        request.TargetCulture = request.TargetCulture.Trim();
        if (request.Improvement is not null)
        {
            request.TargetCulture = request.SourceCulture;
            request.ReplaceExisting = true;
        }
        else if (request.SourceCulture.Length == 0 || request.TargetCulture.Length == 0
            || string.Equals(request.SourceCulture, request.TargetCulture, StringComparison.OrdinalIgnoreCase))
        {
            throw new PagePlanningValidationException("Choose two different languages.");
        }

        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException)
        {
            throw new PagePlanningValidationException("The durable Data Protection key ring is unavailable. Repair it before translating.");
        }

        AiRoute route = await _routing
            .ResolveAsync(
                request.Improvement is null ? AiTasks.Translate : AiTasks.Improve,
                request.SiteRootKey, request.ProviderConnectionId, request.ModelId, user, cancellationToken)
            .ConfigureAwait(false);

        TranslationSnapshot page = await _source
            .LoadAsync(
                user, request.SiteRootKey, request.ContentKey, request.SourceCulture, request.TargetCulture, request.ReplaceExisting, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<TranslationText> texts = page.ToTranslate(request.ReplaceExisting);
        int estimate = TranslationPrompt.Estimate(texts);
        ContextIntelligenceJobContext? business = request.Improvement is null || texts.Count == 0
            ? null
            : await _business.FreezeAsync(request, page, user, cancellationToken).ConfigureAwait(false);
        if (business is null && texts.Count > 0 && request.Improvement?.Operation == GenerationWorkspaceOperations.RewriteBrandVoice)
        {
            throw new PagePlanningValidationException(
                "There is no active brand profile that this AI connection may use for this website. Fill in Business & Brand first, or choose another kind of improvement.");
        }

        // The confirmation covers the texts themselves: what the person saw is what is sent.
        string binding = Hash(JsonSerializer.Serialize(new
        {
            user.Key,
            request.SiteRootKey,
            request.ContentKey,
            request.SourceCulture,
            request.TargetCulture,
            request.ReplaceExisting,
            request.Improvement,
            profile = business is null ? null : $"{business.ProfileId:N}:{business.ProfileRevision}",
            connection = PagePlanConnectionFence.Capture(route.Connection),
            continuesWith = route.NextFingerprint,
            route.Connection.Revision,
            texts = texts.Select(t => new { t.Id, t.Source, t.Existing }),
            estimate,
        }));
        return new Prepared(page, route, estimate, binding, business);
    }

    private Task<TranslationSnapshot> LoadAsync(
        Stored stored, IUser user, IReadOnlyDictionary<string, string>? accepted, CancellationToken cancellationToken) =>
        _source.LoadAsync(
            user, stored.Proposal.SiteRootKey, stored.Proposal.ContentKey, stored.Context.SourceCulture, stored.Context.TargetCulture,
            stored.Context.ReplaceExisting, cancellationToken, accepted);

    private async Task<Stored?> FindAsync(Guid proposalId, IUser user, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        ProposalDto? proposal = await _proposals.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        GenerationJobDto? job = proposal is null ? null : await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || job?.JobType is not (PagePlanJobTypes.Translation or PagePlanJobTypes.PageText) || TranslationJobExecutor.ReadContext(job) is not { } context)
            return null;

        try
        {
            await _source
                .EnsureAllowedAsync(user, proposal.ContentKey, context.SourceCulture, context.TargetCulture, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (PagePlanningForbiddenException)
        {
            // A person who may not edit the page learns nothing, not even that a translation exists.
            return null;
        }

        IReadOnlyList<ProposalItemDto> items = await _proposals.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        return new Stored(proposal, job, context, items, TranslationSource.ReadGroups(items));
    }

    /// <summary>
    /// Texts whose original changed, or whose translation someone else edited. A text that already holds this translation is
    /// fine: an earlier attempt saved it and stopped before recording that.
    /// </summary>
    private static IReadOnlyList<string> Changed(IEnumerable<TranslationText> texts, TranslationSnapshot page, TranslationJobContext context)
    {
        Dictionary<string, TranslationText> live = page.Texts.ToDictionary(t => t.Id, StringComparer.Ordinal);
        return
        [
            .. texts.Where(t => !live.TryGetValue(t.Id, out TranslationText? now)
                                || (now.Source != t.Source && (context.Improvement is null || now.Source != t.Translation))
                                || (now.Existing != t.Existing && now.Existing != t.Translation))
                .Select(t => t.Id),
        ];
    }

    private static TranslationView View(Stored stored, int revision, string state, TranslationSnapshot? page)
    {
        TranslationText[] texts = [.. stored.Groups.SelectMany(g => g.Texts)];
        return new TranslationView
        {
            JobId = stored.Job.Id,
            ProposalId = stored.Proposal.Id,
            ProposalRevision = revision,
            State = state,
            ContentKey = stored.Proposal.ContentKey,
            SourceCulture = stored.Context.SourceCulture,
            TargetCulture = stored.Context.TargetCulture,
            Texts = texts,
            ChangedTextIds = state == ProposalStates.Applied ? [] : page is null ? [.. texts.Select(t => t.Id)] : Changed(texts, page, stored.Context),
            Improvement = stored.Context.Improvement is not null,
            AppliedTextIds = state == ProposalStates.Applied ? [.. stored.Groups.SelectMany(g => g.Applied ?? [])] : [],
        };
    }

    private static string JobType(PageImprovement? improvement) =>
        improvement is null ? PagePlanJobTypes.Translation : PagePlanJobTypes.PageText;

    private void EnsureEnabled()
    {
        if (!_options.CurrentValue.Enabled)
            throw new PagePlanningValidationException("Generation jobs are disabled for this deployment.");
    }

    private static GenerationJobAuditDto Audit(GenerationJobDto job, Guid actor, string action, string detail) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = actor,
            Action = action,
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = detail,
        };

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant()[..32];

    private sealed record Prepared(TranslationSnapshot Page, AiRoute Route, int Estimate, string Binding, ContextIntelligenceJobContext? Business);

    private sealed record Stored(
        ProposalDto Proposal,
        GenerationJobDto Job,
        TranslationJobContext Context,
        IReadOnlyList<ProposalItemDto> Items,
        IReadOnlyList<TranslationGroup> Groups);
}
