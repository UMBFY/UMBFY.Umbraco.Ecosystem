using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

public sealed class PageContentService : IPageContentService
{
    private const int ConfirmationThreshold = 2_000;

    private readonly IPagePlanningService _plans;
    private readonly IAiRoutingService _routing;
    private readonly IGenerationJobStore _jobs;
    private readonly IProposalStore _proposals;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessAwareProposalAuthorization _proposalAuthorization;
    private readonly IComponentIntelligenceService _components;
    private readonly ISemanticMappingService _mappings;
    private readonly IContentStudioPageCreator _creator;
    private readonly IPictureLibrary _pictures;
    private readonly IPageLinkLibrary _links;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly IAiKeyRingHealthService _keyRing;
    private readonly IDataProtector _protector;
    private readonly ILogger<PageContentService> _logger;
    private readonly IContentStudioPlan? _plan;

    public PageContentService(
        IPagePlanningService plans,
        IAiRoutingService routing,
        IGenerationJobStore jobs,
        IProposalStore proposals,
        IContentStudioAccessService access,
        IBusinessAwareProposalAuthorization proposalAuthorization,
        IComponentIntelligenceService components,
        ISemanticMappingService mappings,
        IContentStudioPageCreator creator,
        IPictureLibrary pictures,
        IPageLinkLibrary links,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        IAiKeyRingHealthService keyRing,
        IDataProtectionProvider dataProtection,
        ILogger<PageContentService> logger,
        IContentStudioPlan? plan = null)
    {
        _plan = plan;
        _plans = plans ?? throw new ArgumentNullException(nameof(plans));
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _proposalAuthorization = proposalAuthorization ?? throw new ArgumentNullException(nameof(proposalAuthorization));
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _creator = creator ?? throw new ArgumentNullException(nameof(creator));
        _pictures = pictures ?? throw new ArgumentNullException(nameof(pictures));
        _links = links ?? throw new ArgumentNullException(nameof(links));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));
        ArgumentNullException.ThrowIfNull(dataProtection);
        _protector = dataProtection.CreateProtector("UMBFY.ContentStudio.PageContent.Confirmation.v1");
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GenerationJobEstimate> EstimateAsync(
        PageContentRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ApprovedPagePlan approved = await _plans
            .GetApprovedPlanAsync(request.PlanProposalId, request.ExpectedPlanRevision, user, cancellationToken)
            .ConfigureAwait(false);
        await EnsureKeyRingAsync(cancellationToken).ConfigureAwait(false);

        if (_plan is not null)
        {
            await _plan.EnsureAsync(ContentStudioFeatures.Pages, cancellationToken).ConfigureAwait(false);
            await _plan.EnsurePagesLeftAsync([ContentStudioPlan.NewPage(request.PlanProposalId)], cancellationToken).ConfigureAwait(false);
        }

        int estimate = Estimate(approved);
        DateTime now = DateTime.UtcNow;
        DateTime expires = now.AddMinutes(15);
        return new GenerationJobEstimate
        {
            EstimatedUsage = estimate,
            RequiresConfirmation = estimate >= ConfirmationThreshold,
            ConfirmationBound = PagePlanConfirmation.Issue(_protector, Binding(approved, request, user, estimate), now, expires),
            ExpiresUtc = expires,
            ContinuesWith = approved.Route.NextNames,
        };
    }

    public async Task<GenerationJobView> StartAsync(
        PageContentStartRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ApprovedPagePlan approved = await _plans
            .GetApprovedPlanAsync(request.PlanProposalId, request.ExpectedPlanRevision, user, cancellationToken)
            .ConfigureAwait(false);

        int estimate = Estimate(approved);
        if (estimate >= ConfirmationThreshold)
        {
            await EnsureKeyRingAsync(cancellationToken).ConfigureAwait(false);
            if (!PagePlanConfirmation.TryValidate(
                    _protector,
                    request.ConfirmationBound,
                    Binding(approved, request, user, estimate),
                    DateTime.UtcNow,
                    out string? failure))
            {
                throw new PagePlanningValidationException(failure ?? "Confirm the estimate before writing the page.");
            }
        }

        return await QueueAsync(
                approved.Context,
                approved.Route,
                IdempotencyKey(request.IdempotencyKey, $"{user.Key:N}:{request.PlanProposalId:N}:{request.ExpectedPlanRevision}"),
                estimate,
                user,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<GenerationJobView> RewriteSectionAsync(
        Guid proposalId,
        string sectionId,
        PageContentRewriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        Loaded loaded = await LoadAsync(proposalId, user, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();
        string instruction = request.Instruction?.Trim() ?? string.Empty;
        if (instruction.Length > PageContentRewriteRequest.MaxInstructionLength)
            throw new PagePlanningValidationException($"Use at most {PageContentRewriteRequest.MaxInstructionLength} characters to describe the change.");
        if (loaded.Sections.FirstOrDefault(s => s.SectionId == sectionId) is not { State: not PageSectionStates.NoText })
            throw new PagePlanningValidationException("This section has no text to rewrite.");
        if (loaded.Proposal.Revision != request.ExpectedRevision || loaded.Proposal.State != ProposalStates.ReadyForReview)
            throw new PagePlanningConcurrencyException("This version of the page can no longer be changed. Reload and try again.");
        if (!await _access.CanUpdateAsync(user, loaded.Proposal.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have permission to write pages here.");

        PagePlanJobContext context = loaded.Context;
        context.Rewrite = new PageContentRewrite(proposalId, sectionId, instruction);

        AiRoute route = await _routing
            .ResolveAsync(
                AiTasks.Page, context.Request.SiteRootKey, context.Request.ProviderConnectionId, context.Request.ModelId, user, cancellationToken)
            .ConfigureAwait(false);

        // One section is a small, bounded cost that the reviewer asked for, so it needs no separate confirmation.
        return await QueueAsync(
                context,
                route,
                IdempotencyKey(request.IdempotencyKey, $"{user.Key:N}:{proposalId:N}:{sectionId}:{instruction}"),
                EstimatePerCall(context.Request),
                user,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<GenerationJobView> QueueAsync(
        PagePlanJobContext context,
        AiRoute route,
        string idempotencyKey,
        int estimate,
        IUser user,
        CancellationToken cancellationToken)
    {
        GenerationJobDto? existing =
            await _jobs.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
            return Replay(existing, context, user);

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        PagePlanSubmitRequest submit = context.Request;
        try
        {
            await GenerationJobService
                .EnsureCapsAsync(_jobs, user.Key, submit.SiteRootKey, options, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (GenerationJobCapException ex)
        {
            throw new PagePlanningValidationException(ex.Message);
        }

        Guid parent = submit.ParentDocumentKey!.Value;
        DateTime now = DateTime.UtcNow;
        var job = new GenerationJobDto
        {
            Id = Guid.NewGuid(),
            State = GenerationJobStates.Queued,
            Revision = 1,
            SiteRootKey = submit.SiteRootKey,
            ContentKey = parent,
            Culture = submit.Culture ?? string.Empty,
            Segment = string.Empty,
            ScopeKind = "Create",
            JobType = PagePlanJobTypes.PageContent,
            RequestedRolesJson = "[]",
            JobContextJson = PagePlanJobContextJson.Serialize(context),
            BriefText = Truncate(submit.Brief, ContentStudioPersistenceConstants.MaxBriefLength),
            RequestedByPrincipalKey = user.Key,
            PermissionSnapshotHash = Hash($"{user.Key:N}:{parent:N}"),
            ProviderConnectionId = submit.ProviderConnectionId,
            ProviderId = route.Connection.ProviderId,
            ModelId = route.Connection.ModelId ?? string.Empty,
            AiRouteJson = route.Job.Serialize(),
            PromptTemplateVersion = PagePlanPromptTemplates.PageContentVersion,
            IdempotencyKey = idempotencyKey,
            MaxAttempts = options.EffectiveMaxAttempts,
            DeadlineUtc = now.AddHours(24),
            LeaseOwner = string.Empty,
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            EstimatedTokens = estimate,
            UsageEstimated = true,
            SchemaFingerprint = context.ApprovedPlan!.SchemaFingerprint,
            MappingRevision = context.MappingRevision,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(options.EffectiveRetentionDays),
        };

        GenerationJobCreateResult created = await _jobs.CreateAsync(
                job,
                Audit(job, user.Key, GenerationJobAuditActions.JobRequested,
                    context.Rewrite is { } rewrite
                        ? $"page-content;rewrite={rewrite.SourceProposalId:N};section={rewrite.SectionId};estimated={estimate}"
                        : $"page-content;plan={context.PlanProposalId:N};sections={context.ApprovedPlan.Sections.Count};estimated={estimate}"),
                cancellationToken)
            .ConfigureAwait(false);
        return created.Created ? GenerationJobService.ToView(created.Job) : Replay(created.Job, context, user);
    }

    public async Task<PageContentView?> GetAsync(Guid proposalId, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        Loaded? loaded = await LoadAsync(proposalId, user, cancellationToken).ConfigureAwait(false);
        return loaded is null ? null : View(loaded, loaded.Proposal.Revision, loaded.Proposal.State, []);
    }

    public async Task<IReadOnlyList<PagePictureSlot>?> GetPicturesAsync(
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        Loaded? loaded = await LoadAsync(proposalId, user, cancellationToken).ConfigureAwait(false);
        if (loaded is null)
            return null;

        ComponentIntelligenceCatalogue catalogue = await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        var slots = new List<PagePictureSlot>();
        foreach (PageContentSection section in loaded.Sections)
        {
            foreach ((string slot, PageContentPicture picture, IReadOnlyList<PageContentValue> text) in Slots(loaded.Plan, section, catalogue))
            {
                string idea = section.PictureIdeas.GetValueOrDefault(slot, string.Empty);
                IReadOnlyList<string> words = PictureMatch.Words(
                    [idea, .. text.Where(v => v.Kind is PropertyEditorKind.ShortText).Select(v => v.Text), section.Purpose]);
                slots.Add(new PagePictureSlot
                {
                    SectionId = section.SectionId,
                    Slot = slot,
                    Name = picture.Name,
                    Mandatory = picture.Mandatory,
                    PickerDataTypeKey = picture.DataTypeKey,
                    Idea = idea.Length > 0 ? idea : section.Purpose,
                    Size = await _pictures.GetSizeAsync(picture.DataTypeKey).ConfigureAwait(false),
                    TakesAltText = picture.AltText is not null,
                    MaxAltTextLength = MaxAltText(picture),
                    Suggestions = await _pictures.SuggestAsync(user, picture.DataTypeKey, words, cancellationToken).ConfigureAwait(false),
                });
            }
        }

        return slots;
    }

    public async Task<IReadOnlyList<PageLinkSlot>?> GetLinksAsync(
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        Loaded? loaded = await LoadAsync(proposalId, user, cancellationToken).ConfigureAwait(false);
        if (loaded is null)
            return null;

        ComponentIntelligenceCatalogue catalogue = await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        var slots = new List<PageLinkSlot>();
        foreach (PageContentSection section in loaded.Sections)
        {
            foreach ((string slot, PageContentLink link, IReadOnlyList<PageContentValue> text) in LinkSlots(loaded.Plan, section, catalogue))
            {
                string proposed = section.PictureIdeas.GetValueOrDefault(slot, string.Empty);
                IReadOnlyList<string> words = PictureMatch.Words(
                    [proposed, .. text.Where(v => v.Kind is PropertyEditorKind.ShortText).Select(v => v.Text), section.Purpose]);
                slots.Add(new PageLinkSlot
                {
                    SectionId = section.SectionId,
                    Slot = slot,
                    Name = link.Name,
                    Mandatory = link.Mandatory,
                    Kind = link.Kind,
                    Text = proposed,
                    Suggestions = await _links
                        .SuggestAsync(user, link, loaded.Plan.SiteRootKey, loaded.Plan.Culture, words, cancellationToken)
                        .ConfigureAwait(false),
                });
            }
        }

        return slots;
    }

    public async Task<PageContentView> CreateDraftAsync(
        Guid proposalId,
        PageContentCreateDraftRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        Loaded loaded = await LoadAsync(proposalId, user, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningNotFoundException();
        ProposalDto proposal = loaded.Proposal;

        // The page already exists: a repeated click or a lost response gets the same answer.
        if (proposal.State == ProposalStates.Applied)
            return View(loaded, proposal.Revision, proposal.State, []);
        if (!ProposalStates.IsReviewable(proposal.State))
            throw new PagePlanningValidationException($"Written content in state '{proposal.State}' cannot be used.");
        if (proposal.Revision != request.ExpectedRevision)
            throw new PagePlanningConcurrencyException("The written page was updated by someone else. Reload and try again.");
        if (_options.CurrentValue.RequireFourEyes && loaded.Job.RequestedByPrincipalKey == user.Key)
            throw new PagePlanningForbiddenException("Four-eyes review: another person must create the page from this content.");

        PagePlanDocument plan = loaded.Plan;
        Guid parent = loaded.Context.Request.ParentDocumentKey ?? Guid.Empty;
        if (!await _access.CanCreateAsync(user, parent, cancellationToken).ConfigureAwait(false))
            throw new PagePlanningForbiddenException("You do not have permission to create a page here.");

        ScopedComponentIntelligenceCatalogue scoped = await LoadScopedAsync(loaded.Context.Request, user, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(scoped.SchemaFingerprint, proposal.SchemaFingerprint, StringComparison.Ordinal))
            throw new PagePlanningConcurrencyException("The site's content types changed after this page was written. Create a new plan.");
        if (await _proposalAuthorization
                .EvaluateBusinessContextStaleReasonAsync(proposal, loaded.Job, cancellationToken)
                .ConfigureAwait(false) is not null)
        {
            throw new PagePlanningConcurrencyException("The business information changed after this page was written. Write it again.");
        }

        IReadOnlyDictionary<string, PageContentSection> accepted = Accept(plan, loaded.Sections, request.AcceptedSectionIds);
        ComponentIntelligenceCatalogue catalogue = await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<(string SectionId, string Slot), PagePictureValue> pictures =
            await CheckPicturesAsync(plan, accepted, request.Pictures, catalogue, user, cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<(string SectionId, string Slot), PageLinkValue> links =
            await CheckLinksAsync(plan, accepted, request.Links, catalogue, user, cancellationToken).ConfigureAwait(false);

        // Build and check the complete page before anything is recorded or written.
        IReadOnlyList<ContentStudioPropertyValue> values =
            await CompileAsync(plan, accepted, pictures, links, scoped, catalogue, cancellationToken).ConfigureAwait(false);

        foreach (ProposalItemDto item in loaded.Items)
        {
            if (item.ItemState == ProposalItemStates.Unsupported)
                continue;
            item.ItemState = accepted.ContainsKey(item.PropertyAlias) ? ProposalItemStates.Accepted : ProposalItemStates.Rejected;
            item.Decision = item.ItemState;
            item.DecidedBy = user.Key;
            item.DecidedUtc = DateTime.UtcNow;
        }

        // Taking the revision first means only one of two simultaneous requests goes on to create the page.
        if (!await _proposals.TryApplyDecisionsAsync(
                    proposal.Id, proposal.Revision, ProposalStates.PartiallyAccepted, loaded.Items,
                    Audit(loaded.Job, user.Key, ProposalAuditActions.ItemAccepted, $"page-content;accepted={accepted.Count}"),
                    cancellationToken)
                .ConfigureAwait(false))
        {
            throw new PagePlanningConcurrencyException("The written page was updated by someone else. Reload and try again.");
        }

        ContentStudioPageCreateResult created = await _creator.CreateDraftAsync(
                new ContentStudioPageCreateModel
                {
                    Key = proposal.Id,
                    ParentKey = parent,
                    DocumentTypeKey = plan.TargetDocumentTypeKey,
                    Name = PageName(plan),
                    Culture = plan.Culture,
                    Values = values,
                },
                user.Key,
                cancellationToken)
            .ConfigureAwait(false);
        if (!created.Success)
            throw new PagePlanningValidationException(created.FailureMessage ?? "Umbraco did not create the page.");

        foreach (ProposalItemDto item in loaded.Items.Where(i => i.ItemState == ProposalItemStates.Accepted))
            item.ItemState = ProposalItemStates.Applied;

        // The page exists now, so a cancelled request must not stop it from being recorded.
        bool recorded = await _proposals.TryApplyDecisionsAsync(
                proposal.Id, proposal.Revision + 1, ProposalStates.Applied, loaded.Items,
                Audit(loaded.Job, user.Key, ProposalAuditActions.Applied, $"page-content;document={proposal.Id:N};draft-only"),
                CancellationToken.None)
            .ConfigureAwait(false);
        if (!recorded)
            _logger.LogWarning("Draft page {DocumentKey} was created but its proposal could not be marked applied.", proposal.Id);

        loaded = loaded with { Sections = [.. loaded.Sections.Select(s => WithoutFilledGaps(plan, s, pictures.Keys, links.Keys, catalogue))] };
        return View(loaded, proposal.Revision + (recorded ? 2 : 1), ProposalStates.Applied, created.IncompleteFields);
    }

    /// <summary>
    /// Checks the reviewer's pictures against the live schema, the media library and the user's own permissions. Choices
    /// for sections that are not on the page are ignored.
    /// </summary>
    private async Task<IReadOnlyDictionary<(string SectionId, string Slot), PagePictureValue>> CheckPicturesAsync(
        PagePlanDocument plan,
        IReadOnlyDictionary<string, PageContentSection> accepted,
        IReadOnlyList<PageContentPictureChoice> choices,
        ComponentIntelligenceCatalogue catalogue,
        IUser user,
        CancellationToken cancellationToken)
    {
        var pictures = new Dictionary<(string SectionId, string Slot), PagePictureValue>();
        foreach (IGrouping<string, PageContentPictureChoice> group in choices.GroupBy(c => c.SectionId))
        {
            if (!accepted.TryGetValue(group.Key, out PageContentSection? section))
                continue;
            Dictionary<string, PageContentPicture> slots =
                Slots(plan, section, catalogue).ToDictionary(s => s.Slot, s => s.Picture, StringComparer.Ordinal);
            foreach (PageContentPictureChoice choice in group)
            {
                if (!slots.TryGetValue(choice.Slot, out PageContentPicture? picture))
                    throw new PagePlanningValidationException($"'{section.Name}' has no place for a picture named '{choice.Slot}'.");
                string alt = choice.AltText?.Trim().ReplaceLineEndings(" ") ?? string.Empty;
                if (picture.AltText is not null && alt.Length > MaxAltText(picture))
                {
                    throw new PagePlanningValidationException(
                        $"Use at most {MaxAltText(picture)} characters for the alternative text of '{picture.Name}'.");
                }

                string type = await _pictures.ResolveTypeAsync(user, picture.DataTypeKey, choice.MediaKey, cancellationToken).ConfigureAwait(false)
                    ?? throw new PagePlanningValidationException($"The picture chosen for '{picture.Name}' in '{section.Name}' cannot be used there.");
                if (!pictures.TryAdd((section.SectionId, choice.Slot), new PagePictureValue(choice.MediaKey, type, alt)))
                    throw new PagePlanningValidationException($"Choose one picture for '{picture.Name}' in '{section.Name}'.");
            }
        }

        return pictures;
    }

    /// <summary>Checks the reviewer's links against the live schema, the site's pages and the user's own permissions.</summary>
    private async Task<IReadOnlyDictionary<(string SectionId, string Slot), PageLinkValue>> CheckLinksAsync(
        PagePlanDocument plan,
        IReadOnlyDictionary<string, PageContentSection> accepted,
        IReadOnlyList<PageContentLinkChoice> choices,
        ComponentIntelligenceCatalogue catalogue,
        IUser user,
        CancellationToken cancellationToken)
    {
        var links = new Dictionary<(string SectionId, string Slot), PageLinkValue>();
        foreach (IGrouping<string, PageContentLinkChoice> group in choices.GroupBy(c => c.SectionId))
        {
            if (!accepted.TryGetValue(group.Key, out PageContentSection? section))
                continue;
            Dictionary<string, PageContentLink> slots =
                LinkSlots(plan, section, catalogue).ToDictionary(s => s.Slot, s => s.Link, StringComparer.Ordinal);
            foreach (PageContentLinkChoice choice in group)
            {
                if (!slots.TryGetValue(choice.Slot, out PageContentLink? link))
                    throw new PagePlanningValidationException($"'{section.Name}' has no place for a link named '{choice.Slot}'.");
                if (choice.Text?.Trim().Length > PageContentLinkChoice.MaxTextLength)
                {
                    throw new PagePlanningValidationException(
                        $"Use at most {PageContentLinkChoice.MaxTextLength} characters for the words of '{link.Name}'.");
                }

                PageLinkValue value = await _links.ResolveAsync(user, link, choice, plan.Culture, cancellationToken).ConfigureAwait(false)
                    ?? throw new PagePlanningValidationException(
                        $"The link chosen for '{link.Name}' in '{section.Name}' cannot be used. Choose a page, or enter an address such as https://example.com.");
                if (!links.TryAdd((section.SectionId, choice.Slot), value))
                    throw new PagePlanningValidationException($"Choose one link for '{link.Name}' in '{section.Name}'.");
            }
        }

        return links;
    }

    private static int MaxAltText(PageContentPicture picture) =>
        Math.Min(picture.AltText?.MaxChars ?? 0, PageContentPictureChoice.MaxAltTextLength);

    private static IEnumerable<(string Slot, PageContentPicture Picture, IReadOnlyList<PageContentValue> Text)> Slots(
        PagePlanDocument plan,
        PageContentSection section,
        ComponentIntelligenceCatalogue catalogue) =>
        FieldPlan(plan, section, catalogue) is { } fields ? PagePictures.Slots(fields, section.Values) : [];

    private static IEnumerable<(string Slot, PageContentLink Link, IReadOnlyList<PageContentValue> Text)> LinkSlots(
        PagePlanDocument plan,
        PageContentSection section,
        ComponentIntelligenceCatalogue catalogue) =>
        FieldPlan(plan, section, catalogue) is { } fields ? PageLinks.Slots(fields, section.Values) : [];

    private static PageContentFieldPlan? FieldPlan(
        PagePlanDocument plan,
        PageContentSection section,
        ComponentIntelligenceCatalogue catalogue)
    {
        Guid? type = plan.Sections.FirstOrDefault(s => s.ClientTempId == section.SectionId)?.ContentElementTypeKey;
        return section.State != PageSectionStates.Failed && catalogue.ElementTypes.FirstOrDefault(e => e.Key == type) is { } element
            ? PageContentFieldPlanner.Plan(element, catalogue)
            : null;
    }

    /// <summary>A list's gap is one line for all its items, so it goes only when every item has its picture or link.</summary>
    private static PageContentSection WithoutFilledGaps(
        PagePlanDocument plan,
        PageContentSection section,
        IEnumerable<(string SectionId, string Slot)> pictures,
        IEnumerable<(string SectionId, string Slot)> links,
        ComponentIntelligenceCatalogue catalogue)
    {
        HashSet<string> filled =
        [
            .. Filled(Slots(plan, section, catalogue).Select(s => s.Slot), pictures),
            .. Filled(LinkSlots(plan, section, catalogue).Select(s => s.Slot), links),
        ];
        return section with { Gaps = [.. section.Gaps.Where(g => !filled.Contains(g.PropertyAlias))] };

        IEnumerable<string> Filled(IEnumerable<string> slots, IEnumerable<(string SectionId, string Slot)> chosen)
        {
            HashSet<string> done = [.. chosen.Where(c => c.SectionId == section.SectionId).Select(c => c.Slot)];
            return slots.GroupBy(PagePictures.GapAlias).Where(g => g.All(done.Contains)).Select(g => g.Key);
        }
    }

    /// <summary>Accepted, successfully written sections whose parents are accepted too.</summary>
    internal static IReadOnlyDictionary<string, PageContentSection> Accept(
        PagePlanDocument plan,
        IReadOnlyList<PageContentSection> sections,
        IReadOnlyList<string> acceptedIds)
    {
        Dictionary<string, PageContentSection> accepted = sections
            .Where(s => s.State != PageSectionStates.Failed && acceptedIds.Contains(s.SectionId, StringComparer.Ordinal))
            .ToDictionary(s => s.SectionId, StringComparer.Ordinal);

        while (accepted.Values.FirstOrDefault(s => s.ParentSectionId is { } id && !accepted.ContainsKey(id)) is { } orphan)
            accepted.Remove(orphan.SectionId);

        return plan.Sections.Any(s => accepted.ContainsKey(s.ClientTempId))
            ? accepted
            : throw new PagePlanningValidationException("Accept at least one section.");
    }

    private async Task<IReadOnlyList<ContentStudioPropertyValue>> CompileAsync(
        PagePlanDocument plan,
        IReadOnlyDictionary<string, PageContentSection> accepted,
        IReadOnlyDictionary<(string SectionId, string Slot), PagePictureValue> pictures,
        IReadOnlyDictionary<(string SectionId, string Slot), PageLinkValue> links,
        ScopedComponentIntelligenceCatalogue scoped,
        ComponentIntelligenceCatalogue catalogue,
        CancellationToken cancellationToken)
    {
        var compiler = new BlockValueCompiler(
            catalogue,
            _creator.VariesByCulture(plan.TargetDocumentTypeKey) ? plan.Culture : null,
            pictures: pictures,
            links: links);
        var values = new List<ContentStudioPropertyValue>();

        ComponentIntelligenceEntry type = catalogue.DocumentTypes.First(d => d.Key == plan.TargetDocumentTypeKey);
        IReadOnlyList<PageContentField> fields = await PageContentPageFields
            .ResolveAsync(_mappings, type, plan.SiteRootKey, plan.Culture, cancellationToken)
            .ConfigureAwait(false);
        if (accepted.TryGetValue(PageContentSection.PageFieldsId, out PageContentSection? page))
        {
            foreach (PageContentValue value in page.Values)
            {
                PageContentField field = fields.FirstOrDefault(f => f.Key == value.Key)
                    ?? throw new PagePlanningConcurrencyException($"The mapping for '{value.Name}' changed. Write the page again.");
                values.Add(new ContentStudioPropertyValue(field.Alias, field.VariesByCulture, compiler.EditorValue(field, value)));
            }
        }

        // Without a search title of its own, a page is found by its name.
        if (fields.FirstOrDefault(f => f.Role == SemanticRole.SeoTitle) is { Kind: PropertyEditorKind.ShortText } title
            && string.IsNullOrWhiteSpace(page?.Values.FirstOrDefault(v => v.Key == title.Key)?.Text)
            && PageName(plan) is var name
            && name.Length <= title.MaxChars)
        {
            values.RemoveAll(v => v.Alias == title.Alias);
            values.Add(new ContentStudioPropertyValue(title.Alias, title.VariesByCulture, name));
        }

        foreach (IGrouping<Guid, PagePlanSection> group in plan.Sections.GroupBy(s => TargetProperty(plan, s, scoped)))
        {
            DocumentCompositionProperty property = scoped.CompositionProperties.FirstOrDefault(p => p.PropertyTypeKey == group.Key)
                ?? throw new PagePlanningValidationException("A section has no block property to go into. Create a new plan.");
            PagePlanSection[] sections = [.. group];
            if (sections.Any(s => accepted.ContainsKey(s.ClientTempId)))
            {
                values.Add(new ContentStudioPropertyValue(
                    property.PropertyAlias,
                    PageContentFieldPlanner.VariesByCulture(property.Variations),
                    compiler.Compile(property, sections, accepted)));
            }
        }

        return values;
    }

    private static Guid TargetProperty(PagePlanDocument plan, PagePlanSection section, ScopedComponentIntelligenceCatalogue scoped) =>
        section.TargetPropertyTypeKey ?? plan.TargetPropertyTypeKey
        ?? (scoped.CompositionProperties.Count == 1 ? scoped.CompositionProperties[0].PropertyTypeKey : Guid.Empty);

    private async Task<Loaded?> LoadAsync(Guid proposalId, IUser user, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        ProposalDto? proposal = await _proposals.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        GenerationJobDto? job = proposal is null
            ? null
            : await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || job?.JobType != PagePlanJobTypes.PageContent)
            return null;

        // A person who may not see the parent page learns nothing, not even that the content exists.
        if (!await _access.CanBrowseAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false)
            || (job.RequestedByPrincipalKey != user.Key
                && !await _access.CanUpdateAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false))
            || await _proposalAuthorization.ValidateProposalReadAsync(proposal, job, user, cancellationToken).ConfigureAwait(false) is not null)
        {
            return null;
        }

        PagePlanJobContext? context = PagePlanJobContextJson.Deserialize(job.JobContextJson);
        if (context?.ApprovedPlan is not { } plan)
            return null;

        // Loading the scope also checks that the user may work in this website and language.
        try
        {
            await LoadScopedAsync(context.Request, user, cancellationToken).ConfigureAwait(false);
        }
        catch (PagePlanningForbiddenException)
        {
            return null;
        }
        catch (PagePlanningValidationException)
        {
            // The schema moved on. The text stays readable; creating the page repeats this check and refuses.
        }

        IReadOnlyList<ProposalItemDto> items = await _proposals.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        return new Loaded(proposal, job, context, plan, items, PageContentJobExecutor.ReadSections(items));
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

    private static PageContentView View(Loaded loaded, int revision, string state, IReadOnlyList<string> incomplete) =>
        new()
        {
            JobId = loaded.Job.Id,
            ProposalId = loaded.Proposal.Id,
            PlanProposalId = loaded.Context.PlanProposalId,
            ProposalRevision = revision,
            State = state,
            PageName = PageName(loaded.Plan),
            Sections = loaded.Sections,
            Findings = PageQualityChecker.Check(loaded.Sections),
            AcceptedSectionIds = state == ProposalStates.Applied
                ? [.. loaded.Items
                    .Where(i => i.ItemState is ProposalItemStates.Applied or ProposalItemStates.Accepted)
                    .Select(i => i.PropertyAlias)]
                : [],
            CreatedDocumentKey = state == ProposalStates.Applied ? loaded.Proposal.Id : null,
            IncompleteFields = incomplete,
        };

    private static string PageName(PagePlanDocument plan) =>
        Truncate(string.IsNullOrWhiteSpace(plan.PageName) ? plan.PageObjective : plan.PageName, 255) is { Length: > 0 } name
            ? name
            : "New page";

    private static GenerationJobView Replay(GenerationJobDto job, PagePlanJobContext requested, IUser user)
    {
        if (job.RequestedByPrincipalKey != user.Key)
            throw new PagePlanningNotFoundException();
        if (job.JobType != PagePlanJobTypes.PageContent
            || PagePlanJobContextJson.Deserialize(job.JobContextJson) is not { } stored
            || stored.PlanProposalId != requested.PlanProposalId
            || stored.Rewrite != requested.Rewrite)
        {
            throw new PagePlanningValidationException("The idempotency key already belongs to a different request.");
        }

        return GenerationJobService.ToView(job);
    }

    private static string Binding(ApprovedPagePlan approved, PageContentRequest request, IUser user, int estimate) =>
        PagePlanConfirmation.Binding(
            user.Key,
            approved.Context.Request,
            estimate,
            $"{approved.Context.PlanningCatalogueFingerprint}|{request.PlanProposalId:N}|{request.ExpectedPlanRevision}",
            approved.Route,
            approved.Context.Business);

    /// <summary>One call per section plus one for the page's own fields; each repeats the brief and business context.</summary>
    private static int Estimate(ApprovedPagePlan approved) =>
        Math.Min((approved.Plan.Sections.Count + 1) * EstimatePerCall(approved.Context.Request), 500_000);

    private static int EstimatePerCall(PagePlanSubmitRequest request) =>
        1_400 + Math.Min((request.Brief?.Length ?? 0) / 3, 1_400) + (request.IncludeBusinessContext ? 2_400 : 0);

    private static string IdempotencyKey(string? supplied, string fallback)
    {
        supplied = supplied?.Trim();
        if (supplied is { Length: > 128 })
            throw new PagePlanningValidationException("Idempotency key must be 128 characters or fewer.");
        return string.IsNullOrEmpty(supplied)
            ? Hash($"page-content:{fallback}")
            : supplied;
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

    private void EnsureEnabled()
    {
        if (!_options.CurrentValue.Enabled)
            throw new PagePlanningValidationException("Generation jobs are disabled for this deployment.");
    }

    private async Task EnsureKeyRingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException)
        {
            throw new PagePlanningValidationException("The durable Data Protection key ring is unavailable. Repair it before writing pages.");
        }
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant()[..32];

    private static string Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Length <= max ? value : value[..max];

    private sealed record Loaded(
        ProposalDto Proposal,
        GenerationJobDto Job,
        PagePlanJobContext Context,
        PagePlanDocument Plan,
        IReadOnlyList<ProposalItemDto> Items,
        IReadOnlyList<PageContentSection> Sections);
}
