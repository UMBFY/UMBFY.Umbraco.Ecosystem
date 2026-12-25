using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Translation;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Requests;

/// <summary>
/// Turns "improve these pages" or "translate these pages" into one job per page and language. The jobs run in the
/// background and end as proposals to review. Never changes a page by itself.
/// </summary>
public interface IContentRequestService
{
    /// <summary>Which pages are included, which are not and why, and the expected use. Sends nothing to an AI provider.</summary>
    Task<ContentRequestPreview> PreviewAsync(ContentRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<ContentRequestResult> StartAsync(ContentRequestSubmit request, IUser user, CancellationToken cancellationToken = default);

    /// <summary>The person's own latest requests, or everybody's for one page.</summary>
    Task<IReadOnlyList<ContentRequestView>> ListAsync(Guid? contentKey, IUser user, CancellationToken cancellationToken = default);
}

/// <remarks>
/// Permission, language, consent and content rules stay in the services that already own them. This class only decides
/// which pages to ask them about.
/// </remarks>
public sealed class ContentRequestService : IContentRequestService
{
    /// <summary>Pages times languages. Keeps one request reviewable and its estimate quick.</summary>
    public const int MaxJobsPerRequest = 25;

    private const string ImproveJobType = "generate-fields";
    private const int ListSize = 50;

    private readonly IContentRequestPages _pages;
    private readonly IContentStudioAccessService _access;
    private readonly IAiConnectionService _connections;
    private readonly IAiRoutingService _routing;
    private readonly IAiTransmissionConsentService _consent;
    private readonly IGenerationWorkspaceService _workspace;
    private readonly IGenerationJobService _jobs;
    private readonly ITranslationService _translations;
    private readonly IGenerationJobStore _jobStore;
    private readonly IProposalStore _proposals;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly IDataProtector _protector;
    private readonly IContentStudioPlan? _plan;

    public ContentRequestService(
        IContentRequestPages pages,
        IContentStudioAccessService access,
        IAiConnectionService connections,
        IAiRoutingService routing,
        IAiTransmissionConsentService consent,
        IGenerationWorkspaceService workspace,
        IGenerationJobService jobs,
        ITranslationService translations,
        IGenerationJobStore jobStore,
        IProposalStore proposals,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        IDataProtectionProvider dataProtection,
        IContentStudioPlan? plan = null)
    {
        _plan = plan;
        _pages = pages ?? throw new ArgumentNullException(nameof(pages));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _translations = translations ?? throw new ArgumentNullException(nameof(translations));
        _jobStore = jobStore ?? throw new ArgumentNullException(nameof(jobStore));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        ArgumentNullException.ThrowIfNull(dataProtection);
        _protector = dataProtection.CreateProtector("UMBFY.ContentStudio.ContentRequest.Confirmation.v1");
    }

    public async Task<ContentRequestPreview> PreviewAsync(ContentRequest request, IUser user, CancellationToken cancellationToken = default)
    {
        Prepared prepared = await PrepareAsync(request, user, cancellationToken).ConfigureAwait(false);
        Work[] ready = [.. prepared.Work.Where(w => w.Start is not null)];
        DateTime now = DateTime.UtcNow;
        return new ContentRequestPreview
        {
            Items = [.. prepared.Work.Select(w => w.Item)],
            EstimatedUsage = ready.Sum(w => w.Item.EstimatedUsage),
            ConnectionName = prepared.Connection.DisplayName,
            ConnectionHost = prepared.Connection.EndpointHost,
            ModelId = prepared.Route.Job.Current.ModelId,
            ContinuesWith = prepared.Route.NextNames,
            IncludesBusinessContext = ready.Any(w => w.BusinessContext),
            ConfirmationBound = ready.Length == 0
                ? string.Empty
                : PagePlanConfirmation.Issue(_protector, prepared.Binding, now, now.AddMinutes(15)),
        };
    }

    public async Task<ContentRequestResult> StartAsync(ContentRequestSubmit request, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        if (request.RequestId == Guid.Empty)
            throw new PagePlanningValidationException("requestId is required.");

        // A repeated click or a lost response finds the work already in the queue.
        (RequestedPage Page, string Culture)[] targets = await TargetsAsync(request, user, cancellationToken).ConfigureAwait(false);
        int existing = 0;
        foreach ((RequestedPage page, string culture) in targets)
        {
            if (await _jobStore.FindByIdempotencyKeyAsync(Key(request, user, page.Key, culture), cancellationToken).ConfigureAwait(false) is not null)
                existing++;
        }

        if (existing > 0)
            return new ContentRequestResult(existing, []);

        Prepared prepared = await PrepareAsync(request, user, cancellationToken).ConfigureAwait(false);
        if (!PagePlanConfirmation.TryValidate(_protector, request.ConfirmationBound, prepared.Binding, DateTime.UtcNow, out _))
            throw new PagePlanningValidationException("Something changed or the estimate expired. Check the new estimate and send the request again.");

        Work[] ready = [.. prepared.Work.Where(w => w.Start is not null)];
        try
        {
            // All or nothing: a request must not stop halfway because a limit is reached.
            await GenerationJobService.EnsureCapsAsync(
                    _jobStore, user.Key, prepared.SiteRootKey, _options.CurrentValue, cancellationToken, ready.Length)
                .ConfigureAwait(false);
        }
        catch (GenerationJobCapException ex)
        {
            throw new PagePlanningValidationException(ex.Message);
        }

        int started = 0;
        var skipped = prepared.Work.Where(w => w.Start is null).Select(w => w.Item).ToList();
        foreach (Work work in ready)
        {
            if (await ReasonAsync(() => work.Start!(Key(request, user, work.Item.ContentKey, work.Item.Culture))).ConfigureAwait(false) is { } reason)
                skipped.Add(work.Item with { SkippedReason = reason });
            else
                started++;
        }

        return new ContentRequestResult(started, skipped);
    }

    public async Task<IReadOnlyList<ContentRequestView>> ListAsync(Guid? contentKey, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        // This checks what the person may see, for every job.
        GenerationJobListView jobs = await _jobs
            .ListAuthorizedAsync(user, null, contentKey, null, 0, ListSize, cancellationToken)
            .ConfigureAwait(false);
        GenerationJobView[] mine = [.. jobs.Items.Where(j => j.JobType is ImproveJobType or PagePlanJobTypes.PageText or PagePlanJobTypes.Translation)];
        IReadOnlyDictionary<Guid, string> states = await _proposals
            .GetStatesAsync([.. mine.Select(j => j.ProposalId).Where(id => id != Guid.Empty).Distinct()], cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyDictionary<Guid, RequestedPage> pages = _pages.Get([.. mine.Select(j => j.ContentKey).Distinct()]);
        return
        [
            .. mine.Select(j => new ContentRequestView
            {
                JobId = j.Id,
                Kind = j.JobType == PagePlanJobTypes.Translation ? ContentRequestKinds.Translate : ContentRequestKinds.Improve,
                State = State(j, states),
                ContentKey = j.ContentKey,
                PageName = pages.TryGetValue(j.ContentKey, out RequestedPage? page) 
                    ? j.JobType == PagePlanJobTypes.Translation ? page.Name : page.NameIn(j.Culture)
                    : string.Empty,
                Culture = j.Culture,
                HighPriority = j.Priority >= GenerationJobPriorities.High,
                Background = j.Priority != GenerationJobPriorities.Interactive,
                Stopping = j.CancelRequested && j.State == GenerationJobStates.Running,
                Mine = j.RequestedByPrincipalKey == user.Key,
                ProposalId = j.ProposalId,
                Message = j.State == GenerationJobStates.Failed ? j.FailureMessage : null,
                AiName = j.AiName,
                SwitchedFrom = j.SwitchedFrom,
                CreatedUtc = j.CreatedUtc,
                CompletedUtc = j.CompletedUtc,
            }),
        ];
    }

    internal static string State(GenerationJobView job, IReadOnlyDictionary<Guid, string> proposals) => job.State switch
    {
        GenerationJobStates.Queued => ContentRequestStates.Waiting,
        GenerationJobStates.Running => ContentRequestStates.Working,
        GenerationJobStates.Failed => ContentRequestStates.Failed,
        GenerationJobStates.Cancelled => ContentRequestStates.Cancelled,
        _ => ReviewState(proposals.GetValueOrDefault(job.ProposalId, string.Empty)),
    };

    private static string ReviewState(string proposal) =>
        ProposalStates.IsReviewable(proposal) ? ContentRequestStates.Ready
        : proposal == ProposalStates.Applied ? ContentRequestStates.Applied
        : ContentRequestStates.Closed;

    private async Task<Prepared> PrepareAsync(ContentRequest request, IUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        (RequestedPage Page, string Culture)[] targets = await TargetsAsync(request, user, cancellationToken).ConfigureAwait(false);
        Guid site = targets[0].Page.SiteRootKey;

        AiConnectionView connection =
            (await _connections.ListAuthorizedAsync(user, cancellationToken).ConfigureAwait(false)).FirstOrDefault(c =>
                c.Id == request.ProviderConnectionId
                && c is { Enabled: true, Status: AiConnectionStatus.Available }
                && (c.SiteScopeKey == Guid.Empty || c.SiteScopeKey == site))
            ?? throw new PagePlanningValidationException("Choose an AI connection that is ready to use for this website.");
        if (!await _consent.HasValidConsentAsync(connection.Id, site, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningValidationException("An administrator must first allow this AI connection to receive content of this website.");

        AiRoute route = await _routing
            .ResolveAsync(
                request.Kind == ContentRequestKinds.Translate ? AiTasks.Translate : AiTasks.Improve,
                site, connection.Id, request.ModelId, user, cancellationToken)
            .ConfigureAwait(false);
        request.ModelId = route.Job.Current.ModelId;

        var work = new List<Work>(targets.Length);
        foreach ((RequestedPage page, string culture) in targets)
        {
            Work? prepared = null;
            string? reason = await PendingAsync(request, page, culture, cancellationToken).ConfigureAwait(false)
                ?? await ReasonAsync(async () => prepared = request.Kind == ContentRequestKinds.Translate
                    ? await TranslationAsync(request, page, culture, user, cancellationToken).ConfigureAwait(false)
                    : WholePage(request.Operation)
                        ? await PageTextAsync(request, page, culture, user, cancellationToken).ConfigureAwait(false)
                        : await FieldsAsync(request, page, culture, connection, user, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
            work.Add(prepared ?? new Work(Item(request, page, culture, 0) with { SkippedReason = reason }, null));
        }

        if (_plan is not null && request.Kind == ContentRequestKinds.Translate)
        {
            await _plan.EnsurePagesLeftAsync(
                    [.. work.Where(w => w.Start is not null).Select(w => ContentStudioPlan.TranslatedPage(w.Item.ContentKey, w.Item.Culture))],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // The confirmation covers what the person saw: the same pages, the same estimates, the same connection.
        string binding = Hash(JsonSerializer.Serialize(new
        {
            user.Key,
            request.Kind,
            request.Culture,
            request.Operation,
            request.Instructions,
            connection.Id,
            connection.Revision,
            request.ModelId,
            continuesWith = route.NextFingerprint,
            items = work.Select(w => new { w.Item.ContentKey, w.Item.Culture, w.Item.EstimatedUsage, included = w.Start is not null, w.BusinessContext }),
        }));
        return new Prepared(site, connection, route, work, binding);
    }

    /// <summary>The pages the person may see, once for each language.</summary>
    private async Task<(RequestedPage Page, string Culture)[]> TargetsAsync(ContentRequest request, IUser user, CancellationToken cancellationToken)
    {
        request.Culture = string.IsNullOrWhiteSpace(request.Culture) ? null : request.Culture.Trim();
        bool translate = request.Kind == ContentRequestKinds.Translate;
        if (!translate && request.Kind != ContentRequestKinds.Improve)
            throw new PagePlanningValidationException("Choose what should be done: improve or translate.");
        string[] languages = translate
            ? [.. request.TargetCultures.Select(c => c.Trim()).Where(c => c.Length > 0 && !string.Equals(c, request.Culture, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)]
            : [string.Empty];
        if (languages.Length == 0)
            throw new PagePlanningValidationException("Choose at least one other language to translate into.");

        if (!await _access.CanBrowseAsync(user, request.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningNotFoundException();
        RequestedPages found = _pages.Find(request.ContentKey, request.IncludePagesBelow, MaxJobsPerRequest / languages.Length);
        if (found.Total == 0)
            throw new PagePlanningNotFoundException();
        if (found.Total * languages.Length > MaxJobsPerRequest)
        {
            throw new PagePlanningValidationException(
                $"This would be {found.Total * languages.Length} jobs ({found.Total} pages). One request can have up to {MaxJobsPerRequest}. Start from a page lower in the tree, or choose fewer languages.");
        }

        var pages = new List<RequestedPage>();
        foreach (RequestedPage page in found.Pages)
        {
            if (await _access.CanBrowseAsync(user, page.Key, cancellationToken).ConfigureAwait(false))
                pages.Add(page);
        }

        return
        [
            .. pages.SelectMany(p => languages.Select(l => (p, translate ? l : p.VariesByCulture ? request.Culture ?? string.Empty : string.Empty))),
        ];
    }

    private async Task<Work> TranslationAsync(
        ContentRequest request, RequestedPage page, string culture, IUser user, CancellationToken cancellationToken)
    {
        var translation = new TranslationStartRequest
        {
            SiteRootKey = page.SiteRootKey,
            ContentKey = page.Key,
            SourceCulture = request.Culture ?? string.Empty,
            TargetCulture = culture,
            ProviderConnectionId = request.ProviderConnectionId,
            ModelId = request.ModelId,
            Priority = Priority(request),
        };
        TranslationPreview preview = await _translations.PreviewAsync(translation, user, cancellationToken).ConfigureAwait(false);
        if (preview.TextsToTranslate == 0)
            throw new PagePlanningValidationException("Every text is already translated.");
        translation.ConfirmationBound = preview.ConfirmationBound;
        return new Work(Item(request, page, culture, preview.EstimatedUsage), key =>
        {
            translation.IdempotencyKey = key;
            return _translations.StartAsync(translation, user, cancellationToken);
        });
    }

    /// <summary>Every text a visitor reads, on the page and in its blocks. Needs no linked fields.</summary>
    private async Task<Work> PageTextAsync(
        ContentRequest request, RequestedPage page, string culture, IUser user, CancellationToken cancellationToken)
    {
        var improvement = new TranslationStartRequest
        {
            SiteRootKey = page.SiteRootKey,
            ContentKey = page.Key,
            SourceCulture = culture,
            ProviderConnectionId = request.ProviderConnectionId,
            ModelId = request.ModelId,
            Improvement = new PageImprovement(request.Operation, Instructions(request)),
            Priority = Priority(request),
        };
        TranslationPreview preview = await _translations.PreviewAsync(improvement, user, cancellationToken).ConfigureAwait(false);
        if (preview.TextsToTranslate == 0)
            throw new PagePlanningValidationException(TranslationService.NothingToImprove);
        improvement.ConfirmationBound = preview.ConfirmationBound;
        return new Work(
            Item(request, page, culture, preview.EstimatedUsage),
            key =>
            {
                improvement.IdempotencyKey = key;
                return _translations.StartAsync(improvement, user, cancellationToken);
            },
            preview.IncludesBusinessContext);
    }

    private static string? Instructions(ContentRequest request)
    {
        string text = request.Instructions?.Trim() ?? string.Empty;
        return text.Length == 0 ? null : text[..Math.Min(text.Length, ContentStudioPersistenceConstants.MaxBriefLength)];
    }

    private static bool WholePage(string operation) =>
        operation is GenerationWorkspaceOperations.ImproveExisting or GenerationWorkspaceOperations.RewriteBrandVoice;

    /// <summary>The page's linked fields, such as the search title. These are written even when they are still empty.</summary>
    private async Task<Work> FieldsAsync(
        ContentRequest request, RequestedPage page, string culture, AiConnectionView connection, IUser user, CancellationToken cancellationToken)
    {
        GenerationPlanPreviewView plan = await _workspace.PreviewPlanAsync(
                new GenerationPlanPreviewRequest
                {
                    ContentKey = page.Key,
                    SiteRootKey = page.SiteRootKey,
                    Culture = culture,
                    Operation = request.Operation,
                },
                user,
                cancellationToken)
            .ConfigureAwait(false);
        if (plan.Items.Count == 0)
            throw new PagePlanningValidationException("Content Studio does not know the text fields of this page type. Choose them in the Content Studio tab of the document type.");

        string[] roles = [.. plan.Items.Select(i => i.Role)];
        string objective = GenerationWorkspaceOperations.ToGenerationObjective(request.Operation);
        ContextIntelligencePreflightView business = await _workspace.ContextPreflightAsync(
                new ContextIntelligencePreflightRequest
                {
                    SiteRootKey = page.SiteRootKey,
                    ContentKey = page.Key,
                    Culture = culture,
                    ProviderConnectionId = connection.Id,
                    GenerationObjective = objective,
                    IncludeBusinessContext = true,
                    RequestedRoles = roles,
                },
                user,
                cancellationToken)
            .ConfigureAwait(false);
        var submit = new GenerationJobSubmitRequest
        {
            SiteRootKey = page.SiteRootKey,
            ContentKey = page.Key,
            Culture = culture,
            ScopeKind = plan.ScopeKind,
            JobType = ImproveJobType,
            RequestedRoles = roles,
            ProviderConnectionId = connection.Id,
            ProviderId = connection.ProviderId,
            ModelId = request.ModelId,
            ContentVersionId = plan.ContentVersionId,
            SchemaFingerprint = plan.SchemaFingerprint,
            MappingRevision = plan.MappingRevision,
            Brief = request.Instructions,
            IncludeBusinessContext = business is { BusinessContextAvailable: true, ConsentIncludesBusinessKnowledge: true, Blockers.Count: 0 },
            GenerationObjective = objective,
            Priority = Priority(request),
        };
        GenerationJobEstimate estimate = await _jobs.EstimateAsync(submit, user, cancellationToken).ConfigureAwait(false);
        submit.ConfirmationBound = estimate.ConfirmationBound;
        return new Work(
            Item(request, page, culture, estimate.EstimatedUsage),
            key =>
            {
                submit.IdempotencyKey = key;
                return _jobs.SubmitAsync(submit, user, cancellationToken);
            },
            submit.IncludeBusinessContext);
    }

    /// <summary>Why the same work must not be paid for again, or null.</summary>
    private async Task<string?> PendingAsync(ContentRequest request, RequestedPage page, string culture, CancellationToken cancellationToken)
    {
        bool translate = request.Kind == ContentRequestKinds.Translate;
        string type = translate ? PagePlanJobTypes.Translation : WholePage(request.Operation) ? PagePlanJobTypes.PageText : ImproveJobType;
        GenerationJobListResult recent = await _jobStore
            .ListAsync(new GenerationJobListQuery { ContentKey = page.Key, Take = ListSize }, cancellationToken)
            .ConfigureAwait(false);
        GenerationJobDto[] same =
        [
            .. recent.Items.Where(j => j.JobType == type && string.Equals(j.Culture, culture, StringComparison.OrdinalIgnoreCase)),
        ];
        if (same.Any(j => j.State is GenerationJobStates.Queued or GenerationJobStates.Running))
            return "This is already in the queue.";

        // Better text can be asked for again with other instructions. A translation of the same text would be the same.
        Guid[] current = [.. same.Where(j => translate && j.ProposalId != Guid.Empty && j.CreatedUtc >= page.ChangedUtc).Select(j => j.ProposalId)];
        IReadOnlyDictionary<Guid, string> states = await _proposals.GetStatesAsync(current, cancellationToken).ConfigureAwait(false);
        return states.Values.Any(ProposalStates.IsReviewable) ? "A translation is waiting for your review." : null;
    }

    /// <summary>Runs one step and returns why it was refused, or null.</summary>
    private static async Task<string?> ReasonAsync(Func<Task> step)
    {
        try
        {
            await step().ConfigureAwait(false);
            return null;
        }
        catch (PagePlanningNotFoundException)
        {
            return "This page cannot be read.";
        }
        catch (Exception ex) when (ex is GenerationJobServiceException or PagePlanningException)
        {
            return ex.Message;
        }
    }

    private static ContentRequestItem Item(ContentRequest request, RequestedPage page, string culture, int usage) => new()
    {
        ContentKey = page.Key,
        PageName = page.NameIn(request.Culture),
        Culture = culture,
        EstimatedUsage = usage,
    };

    private static int Priority(ContentRequest request) =>
        request.HighPriority ? GenerationJobPriorities.High : GenerationJobPriorities.Background;

    private static string Key(ContentRequestSubmit request, IUser user, Guid contentKey, string culture) =>
        Hash($"request:{user.Key:N}:{request.RequestId:N}:{request.Kind}:{contentKey:N}:{culture.ToUpperInvariant()}");

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private sealed record Work(ContentRequestItem Item, Func<string, Task>? Start, bool BusinessContext = false);

    private sealed record Prepared(Guid SiteRootKey, AiConnectionView Connection, AiRoute Route, IReadOnlyList<Work> Work, string Binding);
}
