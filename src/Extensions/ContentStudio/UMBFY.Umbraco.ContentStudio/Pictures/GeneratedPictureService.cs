using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Pictures;

/// <summary>
/// Makes pictures for the picture places of a written page. A picture stays private until a person approves it; only then
/// does it become a media item. Every method first checks that the user may open the page's content.
/// </summary>
public interface IGeneratedPictureService
{
    /// <summary>Null when the page does not exist for this user.</summary>
    Task<GeneratedPicturesView?> GetAsync(Guid pageProposalId, IUser user, CancellationToken cancellationToken = default);

    Task<GenerationJobView> StartAsync(
        Guid pageProposalId, GeneratePictureRequest request, IUser user, CancellationToken cancellationToken = default);

    /// <summary>The unapproved picture itself, for the reviewer to look at.</summary>
    Task<GeneratedPictureFile?> GetFileAsync(Guid pageProposalId, Guid pictureId, IUser user, CancellationToken cancellationToken = default);

    Task<ApprovedPictureView> ApproveAsync(Guid pageProposalId, Guid pictureId, IUser user, CancellationToken cancellationToken = default);
}

public sealed class GeneratedPictureService : IGeneratedPictureService
{
    public const int RetentionDays = 7;

    private readonly IPageContentService _content;
    private readonly IGeneratedPictureStore _pictures;
    private readonly IPictureLibrary _library;
    private readonly IGenerationJobStore _jobs;
    private readonly IProposalStore _proposals;
    private readonly IAiRoutingService _routing;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IContentStudioAccessService _access;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<GeneratedPictureService> _logger;

    public GeneratedPictureService(
        IPageContentService content,
        IGeneratedPictureStore pictures,
        IPictureLibrary library,
        IGenerationJobStore jobs,
        IProposalStore proposals,
        IAiRoutingService routing,
        IContentStudioAiProviderRegistry providers,
        IContentStudioAccessService access,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<GeneratedPictureService> logger)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GeneratedPicturesView?> GetAsync(Guid pageProposalId, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (await _content.GetAsync(pageProposalId, user, cancellationToken).ConfigureAwait(false) is not { } page)
            return null;

        var pictures = new List<GeneratedPictureView>();
        foreach (GeneratedPictureDto picture in await _pictures.ListWaitingAsync(page.PlanProposalId, cancellationToken).ConfigureAwait(false))
        {
            // A picture whose job did not complete was replaced or abandoned.
            if (await _jobs.GetAsync(picture.JobId, cancellationToken).ConfigureAwait(false) is { State: GenerationJobStates.Completed } job)
            {
                pictures.Add(new GeneratedPictureView(
                    picture.JobId, picture.SectionId, picture.Slot, picture.Description, MayApprove(job, user)));
            }
        }

        GenerationJobDto? source = await _jobs.GetAsync(page.JobId, cancellationToken).ConfigureAwait(false);
        AiChoicesView? choices = source is null
            ? null
            : await _routing.GetAsync(source.SiteRootKey, user, cancellationToken).ConfigureAwait(false);
        return new GeneratedPicturesView
        {
            Options = choices is null ? [] : Options(choices, source!),
            Order = choices?.Tasks[AiTasks.Picture] ?? [],
            Pictures = pictures,
        };
    }

    public async Task<GenerationJobView> StartAsync(
        Guid pageProposalId, GeneratePictureRequest request, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        PageContentView page = await _content.GetAsync(pageProposalId, user, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();
        if (!ProposalStates.IsReviewable(page.State))
            throw new PagePlanningValidationException("This page can no longer be changed here.");
        string description = request.Description?.Trim() ?? string.Empty;
        if (description.Length is < GeneratePictureRequest.MinDescriptionLength or > GeneratePictureRequest.MaxDescriptionLength)
        {
            throw new PagePlanningValidationException(
                $"Describe the picture in {GeneratePictureRequest.MinDescriptionLength} to {GeneratePictureRequest.MaxDescriptionLength} characters.");
        }

        IReadOnlyList<PagePictureSlot> slots =
            await _content.GetPicturesAsync(pageProposalId, user, cancellationToken).ConfigureAwait(false) ?? [];
        PagePictureSlot slot = slots.FirstOrDefault(s => s.SectionId == request.SectionId && s.Slot == request.Slot)
            ?? throw new PagePlanningValidationException("The page has no such place for a picture.");
        GenerationJobDto source = await _jobs.GetAsync(page.JobId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();
        if (!await _access.CanUpdateAsync(user, source.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have permission to write pages here.");
        if (!await _library.CanAddAsync(user, slot.PickerDataTypeKey, cancellationToken).ConfigureAwait(false))
        {
            throw new PagePlanningForbiddenException(
                "You cannot add a picture to the media library for this field, or the field does not accept images.");
        }

        AiModelChoice choice = request.ProviderConnectionId != Guid.Empty
            ? new AiModelChoice(request.ProviderConnectionId, request.ModelId ?? string.Empty)
            : Options(await _routing.GetAsync(source.SiteRootKey, user, cancellationToken).ConfigureAwait(false), source).FirstOrDefault() is { } option
                ? new AiModelChoice(option.ConnectionId, option.ModelId)
                : throw new PagePlanningValidationException("No AI connection can make pictures here yet. An administrator can add a picture model or give consent under AI connectors.");
        AiRoute route = await _routing
            .ResolveAsync(AiTasks.Picture, source.SiteRootKey, choice.ConnectionId, choice.ModelId, user, cancellationToken)
            .ConfigureAwait(false);

        string context = JsonSerializer.Serialize(new PictureJobContext(
            page.PlanProposalId, slot.SectionId, slot.Slot, description, PicturePrompt.Shape(slot.Size), route.Job.Current.Fingerprint));
        string? supplied = request.IdempotencyKey?.Trim();
        if (supplied is { Length: > 128 })
            throw new PagePlanningValidationException("Idempotency key must be 128 characters or fewer.");

        // Asking again for the same description is a wish for another picture, so without a key every request is new.
        string key = string.IsNullOrEmpty(supplied) ? Guid.NewGuid().ToString("N") : supplied;
        if (await _jobs.FindByIdempotencyKeyAsync(key, cancellationToken).ConfigureAwait(false) is { } existing)
            return Replay(existing);

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        try
        {
            await GenerationJobService.EnsureCapsAsync(_jobs, user.Key, source.SiteRootKey, options, cancellationToken).ConfigureAwait(false);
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
            SiteRootKey = source.SiteRootKey,
            ContentKey = source.ContentKey,
            Culture = source.Culture,
            ScopeKind = source.ScopeKind,
            JobType = PagePlanJobTypes.Picture,
            JobContextJson = context,
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = Hash($"{user.Key:N}:{source.ContentKey:N}"),
            ProviderConnectionId = route.Job.Current.ConnectionId,
            ProviderId = route.Job.Current.ProviderId,
            ModelId = route.Job.Current.ModelId,
            AiRouteJson = route.Job.Serialize(),
            PromptTemplateVersion = PicturePrompt.Version,
            IdempotencyKey = key,
            MaxAttempts = options.EffectiveMaxAttempts,
            DeadlineUtc = now.AddHours(24),
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,

            // Services charge for a picture in different ways, so only the text that is sent can be estimated.
            EstimatedTokens = PicturePrompt.Build(description, AiImageShape.Square).Length / 3,
            UsageEstimated = true,
            SchemaFingerprint = source.SchemaFingerprint,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(options.EffectiveRetentionDays),
        };
        GenerationJobCreateResult created = await _jobs.CreateAsync(
                job, Audit(job, user.Key, GenerationJobAuditActions.JobRequested, $"picture;plan={page.PlanProposalId:N}"), cancellationToken)
            .ConfigureAwait(false);
        return created.Created ? GenerationJobService.ToView(created.Job) : Replay(created.Job);

        GenerationJobView Replay(GenerationJobDto stored)
        {
            if (stored.RequestedByPrincipalKey != user.Key)
                throw new PagePlanningNotFoundException();
            return stored.JobType == PagePlanJobTypes.Picture && stored.JobContextJson == context
                ? GenerationJobService.ToView(stored)
                : throw new PagePlanningValidationException("The idempotency key already belongs to a different request.");
        }
    }

    public async Task<GeneratedPictureFile?> GetFileAsync(
        Guid pageProposalId, Guid pictureId, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        return await FindAsync(pageProposalId, pictureId, user, cancellationToken).ConfigureAwait(false) is { Picture.Content.Length: > 0 } found
            ? new GeneratedPictureFile(found.Picture.Content, found.Picture.MediaType)
            : null;
    }

    public async Task<ApprovedPictureView> ApproveAsync(
        Guid pageProposalId, Guid pictureId, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        Found found = await FindAsync(pageProposalId, pictureId, user, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();
        GeneratedPictureDto picture = found.Picture;

        // A repeated click or a lost response gets the same media item.
        if (picture.MediaKey != Guid.Empty)
            return new ApprovedPictureView(picture.MediaKey, picture.Description);
        if (!MayApprove(found.Job, user))
            throw new PagePlanningForbiddenException("Four-eyes review: another person must approve this picture.");
        if (!await _access.CanUpdateAsync(user, found.Job.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have permission to write pages here.");
        ProposalDto proposal = await _proposals.GetAsync(found.Job.ProposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();
        if (!ProposalStates.IsReviewable(proposal.State))
            throw new PagePlanningValidationException($"A picture in state '{proposal.State}' cannot be used.");

        IReadOnlyList<PagePictureSlot> slots =
            await _content.GetPicturesAsync(pageProposalId, user, cancellationToken).ConfigureAwait(false) ?? [];
        PagePictureSlot slot = slots.FirstOrDefault(s => s.SectionId == picture.SectionId && s.Slot == picture.Slot)
            ?? throw new PagePlanningValidationException("The page no longer has a place for this picture.");
        if (!await _library.CanAddAsync(user, slot.PickerDataTypeKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have permission to add this picture to the media library.");

        IReadOnlyList<ProposalItemDto> items = await _proposals.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
        foreach (ProposalItemDto item in items)
        {
            item.ItemState = item.Decision = ProposalItemStates.Accepted;
            item.DecidedBy = user.Key;
            item.DecidedUtc = DateTime.UtcNow;
        }

        // Taking the revision first means only one of two simultaneous requests goes on to add the picture.
        if (!await _proposals.TryApplyDecisionsAsync(
                    proposal.Id, proposal.Revision, ProposalStates.PartiallyAccepted, items,
                    Audit(found.Job, user.Key, ProposalAuditActions.ItemAccepted, "picture"), cancellationToken)
                .ConfigureAwait(false))
        {
            throw new PagePlanningConcurrencyException("This picture was updated by someone else. Reload and try again.");
        }

        // The media item takes the picture's own id, so a repeat after a failure finds it instead of adding a second one.
        if (!await _library
                .AddAsync(
                    user, slot.PickerDataTypeKey, picture.JobId, MediaName(picture.Description), picture.Content, picture.MediaType, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new PagePlanningValidationException("Umbraco did not save the picture.");
        }

        // The media item exists now, so a cancelled request must not stop it from being recorded.
        await _pictures.MarkApprovedAsync(picture.JobId, picture.JobId, CancellationToken.None).ConfigureAwait(false);
        foreach (ProposalItemDto item in items)
            item.ItemState = ProposalItemStates.Applied;
        if (!await _proposals.TryApplyDecisionsAsync(
                    proposal.Id, proposal.Revision + 1, ProposalStates.Applied, items,
                    Audit(found.Job, user.Key, ProposalAuditActions.Applied, $"picture;media={picture.JobId:N}"), CancellationToken.None)
                .ConfigureAwait(false))
        {
            _logger.LogWarning("Picture {MediaKey} was added to the media library but its proposal could not be marked applied.", picture.JobId);
        }

        return new ApprovedPictureView(picture.JobId, picture.Description);
    }

    /// <summary>The name says how the picture was made, wherever the media item is moved to.</summary>
    internal static string MediaName(string description)
    {
        const string label = " (AI-generated)";
        const int maxLength = 120;
        string name = description.ReplaceLineEndings(" ").Trim();
        return (name.Length <= maxLength ? name : name[..maxLength].TrimEnd() + "…") + label;
    }

    private bool MayApprove(GenerationJobDto job, IUser user) =>
        !_options.CurrentValue.RequireFourEyes || job.RequestedByPrincipalKey != user.Key;

    private async Task<Found?> FindAsync(Guid pageProposalId, Guid pictureId, IUser user, CancellationToken cancellationToken) =>
        await _content.GetAsync(pageProposalId, user, cancellationToken).ConfigureAwait(false) is { } page
        && await _pictures.GetAsync(pictureId, cancellationToken).ConfigureAwait(false) is { } picture
        && picture.PlanProposalId == page.PlanProposalId
        && await _jobs.GetAsync(pictureId, cancellationToken).ConfigureAwait(false) is { State: GenerationJobStates.Completed } job
            ? new Found(picture, job)
            : null;

    /// <summary>What an administrator chose for pictures comes first, then the connection that wrote the page.</summary>
    /// <summary>The suggested model first: what an administrator chose, else one from the connection that wrote the page.</summary>
    private static IReadOnlyList<AiModelOption> Options(AiChoicesView choices, GenerationJobDto source)
    {
        AiModelChoice? chosen = choices.Tasks[AiTasks.Picture].Count > 0 ? choices.Defaults[AiTasks.Picture] : null;
        return
        [
            .. choices.Options.Where(o => o.Picture).OrderBy(o =>
                chosen is not null && chosen.ConnectionId == o.ConnectionId && chosen.ModelId == o.ModelId ? 0
                : o.ConnectionId == source.ProviderConnectionId ? 1
                : 2),
        ];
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

    private sealed record Found(GeneratedPictureDto Picture, GenerationJobDto Job);
}
