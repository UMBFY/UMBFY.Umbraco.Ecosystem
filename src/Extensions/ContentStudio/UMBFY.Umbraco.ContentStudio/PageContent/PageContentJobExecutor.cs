using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>
/// Writes an approved page plan one section at a time and stores the result as a proposal. A section that fails is
/// reported and does not lose the others. Never writes Umbraco content.
/// </summary>
public sealed class PageContentJobExecutor : IGenerationJobExecutor
{
    public const int MaxSectionAttempts = 3;
    public const string SectionItemRole = "page-section";
    public const string SectionEditorKind = "PageSection";

    /// <summary>Kept back from the job's time limit for the final checks and the save.</summary>
    private static readonly TimeSpan SaveReserve = TimeSpan.FromSeconds(10);

    internal static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private readonly IComponentIntelligenceService _components;
    private readonly ISemanticMappingService _mappings;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IProposalStore _proposals;
    private readonly IKnowledgeExtractionUserResolver _users;
    private readonly IContextIntelligenceAssembler _contextIntelligence;
    private readonly PageContentExecutionGate _gate;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<PageContentJobExecutor> _logger;

    public PageContentJobExecutor(
        IComponentIntelligenceService components,
        ISemanticMappingService mappings,
        IContentStudioAiProviderRegistry providers,
        IProposalStore proposals,
        IKnowledgeExtractionUserResolver users,
        IContextIntelligenceAssembler contextIntelligence,
        PageContentExecutionGate gate,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<PageContentJobExecutor> logger)
    {
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _contextIntelligence = contextIntelligence ?? throw new ArgumentNullException(nameof(contextIntelligence));
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GenerationJobExecutionResult> ExecuteAsync(GenerationJobDto job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        var usage = new Usage();
        try
        {
            return await WriteAsync(job, usage, cancellationToken).ConfigureAwait(false);
        }
        catch (PageContentGateException ex)
        {
            return Fail(ex.FailureKind, ex.Message, usage);
        }
    }

    private async Task<GenerationJobExecutionResult> WriteAsync(GenerationJobDto job, Usage usage, CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();
        if (job.CancelRequestedUtc is not null)
            return Fail(GenerationJobFailureKinds.Cancelled, "Cancel observed before execution.", usage);
        if (string.IsNullOrWhiteSpace(job.LeaseOwner))
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Job has no lease owner.", usage);

        PagePlanJobContext? envelope = PagePlanJobContextJson.Deserialize(job.JobContextJson);
        if (envelope?.ApprovedPlan is not { } plan || string.IsNullOrWhiteSpace(envelope.OutboundConnectionFingerprint))
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "The approved plan is missing from the job.", usage);

        IUser? requester = await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken).ConfigureAwait(false);
        if (requester is null)
            return Fail(GenerationJobFailureKinds.PermissionLost, "Requesting user is no longer available.", usage);

        ScopedComponentIntelligenceCatalogue scoped =
            await _gate.EnsureAllowedAsync(job, envelope, requester, cancellationToken).ConfigureAwait(false);

        IContentStudioAiProvider? provider = _providers.FindProvider(job.ProviderId);
        if (provider is null)
            return Fail(GenerationJobFailureKinds.CredentialRemoved, "AI provider package is not installed.", usage);
        if (provider is not IAiStructuredGenerator generator)
            return Fail(GenerationJobFailureKinds.ProviderConfiguration, "The selected provider cannot return structured output.", usage);

        ContextIntelligenceBundle? business = null;
        if (envelope.Business is { IncludeBusinessContext: true } frozen)
        {
            business = await _contextIntelligence
                .AssembleFromJobContextAsync(
                    frozen,
                    PagePlanningJobExecutor.BuildStubPlan(envelope.Request, scoped, frozen),
                    requester,
                    cancellationToken)
                .ConfigureAwait(false);
            if (business is not { Included: true })
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale),
                    usage);
            }
        }

        ComponentIntelligenceCatalogue catalogue = await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        ComponentIntelligenceEntry? documentType =
            catalogue.DocumentTypes.FirstOrDefault(d => d.Key == plan.TargetDocumentTypeKey);
        if (documentType is null)
            return Fail(GenerationJobFailureKinds.SchemaChanged, "The page's document type no longer exists.", usage);

        var work = new List<(PagePlanSection? Section, PageContentFieldPlan Fields)>();
        IReadOnlyList<PageContentField> pageFields = await PageContentPageFields
            .ResolveAsync(_mappings, documentType, job.SiteRootKey, plan.Culture, cancellationToken)
            .ConfigureAwait(false);
        if (pageFields.Count > 0)
            work.Add((null, new PageContentFieldPlan(pageFields, [])));
        foreach (PagePlanSection section in plan.Sections.OrderBy(s => s.SortOrder))
        {
            ComponentIntelligenceEntry? element =
                catalogue.ElementTypes.FirstOrDefault(e => e.Key == section.ContentElementTypeKey);
            if (element is null)
                return Fail(GenerationJobFailureKinds.SchemaChanged, "A planned block type no longer exists.", usage);
            work.Add((section, PageContentFieldPlanner.Plan(element, catalogue)));
        }

        ContentStudioAiJobsOptions options = _options.CurrentValue;
        var written = new List<PageContentSection>();
        PageContentSection[] stored = [];
        if (envelope.Rewrite is { } rewrite)
        {
            ProposalDto? source = await _proposals.GetAsync(rewrite.SourceProposalId, cancellationToken).ConfigureAwait(false);
            if (source?.State != ProposalStates.ReadyForReview)
                return Fail(GenerationJobFailureKinds.ValidationFailed, "This version of the page can no longer be changed.", usage);
            stored = ReadSections(await _proposals.ListItemsAsync(source.Id, cancellationToken).ConfigureAwait(false));
            work.RemoveAll(w => SectionId(w.Section) != rewrite.SectionId);
            if (work.Count != 1 || stored.All(s => s.SectionId != rewrite.SectionId))
                return Fail(GenerationJobFailureKinds.ValidationFailed, "The section to rewrite no longer exists.", usage);
            written.AddRange(stored.Where(s => s.SectionId != rewrite.SectionId));
        }

        foreach ((PagePlanSection? section, PageContentFieldPlan fields) in work)
        {
            PageContentSection result = new()
            {
                SectionId = SectionId(section),
                Name = section?.ContentElementTypeName ?? documentType.Name,
                Purpose = section?.Purpose ?? string.Empty,
                ParentSectionId = string.IsNullOrEmpty(section?.ParentClientTempId) ? null : section.ParentClientTempId,
                State = PageSectionStates.NoText,
                Gaps = fields.Gaps,
            };

            if (fields.Fields.Count > 0)
            {
                // Stop early and keep what is written, instead of losing the whole page to the job's time limit.
                bool outOfTime = Stopwatch.GetElapsedTime(started) + options.RequestTimeout + SaveReserve > options.JobTimeout
                                 && envelope.Rewrite is null
                                 && written.Any(s => s.State == PageSectionStates.Written);
                result = outOfTime
                    ? result with { State = PageSectionStates.Failed, FailureMessage = "The job ran out of time before this section." }
                    : await WriteSectionAsync(
                            job, envelope, plan, section, fields.Fields, result, written, stored, business, generator, requester, usage, cancellationToken)
                        .ConfigureAwait(false);
            }

            written.Add(result);
        }

        if (envelope.Rewrite is { } replaced)
        {
            // A failed rewrite leaves the existing version untouched.
            PageContentSection result = written[^1];
            if (result.State != PageSectionStates.Written)
                return Fail(GenerationJobFailureKinds.ValidationFailed, result.FailureMessage ?? "This section has no text to rewrite.", usage);
            written = [.. stored.Select(s => s.SectionId == replaced.SectionId ? result : s)];
        }

        if (written.All(s => s.State != PageSectionStates.Written))
        {
            string? reason = written.FirstOrDefault(s => s.FailureMessage is not null)?.FailureMessage;
            return Fail(
                GenerationJobFailureKinds.ValidationFailed,
                reason ?? "None of the planned blocks has a text field that can be written.",
                usage);
        }

        scoped = await _gate.EnsureAllowedAsync(job, envelope, requester, cancellationToken).ConfigureAwait(false);
        return await SaveAsync(job, envelope, scoped.SchemaFingerprint, written, usage, options, cancellationToken).ConfigureAwait(false);
    }

    private async Task<PageContentSection> WriteSectionAsync(
        GenerationJobDto job,
        PagePlanJobContext envelope,
        PagePlanDocument plan,
        PagePlanSection? section,
        IReadOnlyList<PageContentField> fields,
        PageContentSection result,
        IReadOnlyList<PageContentSection> writtenSoFar,
        IReadOnlyList<PageContentSection> storedVersion,
        ContextIntelligenceBundle? business,
        IAiStructuredGenerator generator,
        IUser requester,
        Usage usage,
        CancellationToken cancellationToken)
    {
        string schema = PageContentOutputContract.BuildSchema(fields);
        string instructions = PageContentPrompt.BuildInstructions(fields, plan.Culture, business is not null, envelope.Rewrite is not null);
        IReadOnlyList<AiUntrustedSegment> sources = PageContentPrompt.BuildSources(envelope.Request, plan, section, envelope.Rewrite, business);
        IReadOnlyList<AiUntrustedSegment> segments =
            [.. sources, .. PageContentPrompt.BuildWorkingSegments(result.SectionId, fields, writtenSoFar, storedVersion)];

        string? lastFailure = null;
        for (int attempt = 1; attempt <= MaxSectionAttempts; attempt++)
        {
            await _gate.EnsureAllowedAsync(job, envelope, requester, cancellationToken).ConfigureAwait(false);
            AiResolvedConnection connection =
                await _gate.ResolveConnectionAsync(job, envelope, cancellationToken).ConfigureAwait(false);
            try
            {
                AiStructuredGenerationResult answer = await StructuredGenerationCall.InvokeAsync(
                        generator,
                        connection,
                        new AiStructuredGenerationRequest(
                            job.CorrelationId.ToString("D"),
                            string.IsNullOrWhiteSpace(job.ModelId) ? connection.ModelId ?? string.Empty : job.ModelId,
                            instructions,
                            segments,
                            schema,
                            MaxOutputTokens: _options.CurrentValue.EffectiveMaxOutputTokens,
                            Timeout: _options.CurrentValue.RequestTimeout),
                        lastFailure,
                        cancellationToken)
                    .ConfigureAwait(false);
                usage.Add(answer);

                PageContentOutputResult output = PageContentOutputContract.Validate(fields, answer.OutputJson);
                if (output.Values is not null)
                {
                    return result with
                    {
                        State = PageSectionStates.Written,
                        Values = output.Values,
                        UnverifiedFacts = PageQualityChecker.UnverifiedFacts(output.Values, sources.Select(s => s.Text)),
                    };
                }

                lastFailure = output.FailureReason;
            }
            catch (AiProviderException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Provider failure while writing section {SectionId} of job {JobId}, attempt {Attempt}, kind {Kind}.",
                    result.SectionId, job.Id, attempt, ex.Error.Kind);
                lastFailure = AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage);

                // A bad key or model fails every section the same way, so stop paying for more calls.
                if (!ex.Error.Retryable)
                {
                    throw new PageContentGateException(
                        ex.Error.Kind is AiProviderErrorKind.Configuration or AiProviderErrorKind.InvalidRequest
                            ? GenerationJobFailureKinds.ProviderConfiguration
                            : GenerationJobFailureKinds.ExecutorFailed,
                        lastFailure);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Writing section {SectionId} of job {JobId} failed, attempt {Attempt}.", result.SectionId, job.Id, attempt);
                lastFailure = "The AI provider call failed.";
            }
        }

        return result with { State = PageSectionStates.Failed, FailureMessage = Truncate(lastFailure ?? "No valid answer.", 512) };
    }

    private async Task<GenerationJobExecutionResult> SaveAsync(
        GenerationJobDto job,
        PagePlanJobContext envelope,
        string schemaFingerprint,
        IReadOnlyList<PageContentSection> sections,
        Usage usage,
        ContentStudioAiJobsOptions options,
        CancellationToken cancellationToken)
    {
        DateTime now = DateTime.UtcNow;
        Guid proposalId = Guid.NewGuid();
        string modelId = string.IsNullOrWhiteSpace(usage.ModelUsed) ? job.ModelId ?? string.Empty : usage.ModelUsed;
        var proposal = new ProposalDto
        {
            Id = proposalId,
            JobId = job.Id,
            State = ProposalStates.ReadyForReview,
            Revision = 1,
            SiteRootKey = job.SiteRootKey,
            ContentKey = job.ContentKey,
            Culture = job.Culture,
            Segment = job.Segment,
            ContentVersionId = job.ContentVersionId,
            ContentUpdateUtc = job.ContentUpdateUtc,
            SchemaFingerprint = schemaFingerprint,
            MappingRevision = job.MappingRevision,
            PromptTemplateVersion = PagePlanPromptTemplates.PageContentVersion,
            ProviderId = job.ProviderId,
            ModelId = modelId,
            SupersedesProposalId = envelope.Rewrite?.SourceProposalId ?? Guid.Empty,
            CorrelationId = job.CorrelationId,
            CreatedUtc = now,
            UpdatedUtc = now,
            ExpiresUtc = now.AddDays(options.EffectiveRetentionDays),
        };

        ProposalItemDto[] items = [.. sections.Select((section, index) => new ProposalItemDto
        {
            Id = Guid.NewGuid(),
            ProposalId = proposalId,
            Role = SectionItemRole,
            PropertyTypeKey = envelope.Request.TargetPropertyTypeKey ?? Guid.Empty,
            PropertyAlias = Truncate(section.SectionId, 255),
            Culture = job.Culture,
            EditorKind = SectionEditorKind,
            BindingFingerprint = schemaFingerprint,
            BeforeValueHash = GenerationOutputValidator.HashValue(null),
            BeforeValue = string.Empty,
            ProposedValue = Truncate(section.Name, 255),
            ConstraintsJson = JsonSerializer.Serialize(section, Json),
            Rationale = Truncate(section.Purpose, 512),
            ItemState = section.State == PageSectionStates.Failed ? ProposalItemStates.Unsupported : ProposalItemStates.Pending,
            UnsupportedReason = section.FailureMessage ?? string.Empty,
            SortOrder = index,
        })];

        job.ProposalId = proposalId;
        job.ActualTokens = usage.Input + usage.Output;
        job.UsageEstimated = usage.Estimated;
        job.CompletedUtc = now;
        job.PromptTemplateVersion = PagePlanPromptTemplates.PageContentVersion;
        job.SchemaFingerprint = schemaFingerprint;

        bool persisted = await _proposals.TryCreateReadyForReviewAndCompleteJobAsync(
                proposal,
                items,
                job,
                job.LeaseOwner,
                job.Revision,
                new GenerationJobAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = Guid.Empty,
                    Action = GenerationJobAuditActions.JobCompleted,
                    JobId = job.Id,
                    CorrelationId = job.CorrelationId,
                    Detail = $"pageContentProposal={proposalId:N};written={sections.Count(s => s.State == PageSectionStates.Written)}"
                             + $";failed={sections.Count(s => s.State == PageSectionStates.Failed)};calls={usage.Calls}",
                },
                new GenerationUsageDto
                {
                    Id = Guid.NewGuid(),
                    JobId = job.Id,
                    AttemptNumber = job.AttemptCount,
                    SiteRootKey = job.SiteRootKey,
                    PrincipalKey = job.RequestedByPrincipalKey,
                    DayUtc = now.Date,
                    ProviderId = job.ProviderId,
                    ModelId = modelId,
                    InputTokens = usage.Input,
                    OutputTokens = usage.Output,
                    Estimated = usage.Estimated,
                    CreatedUtc = now,
                },
                cancellationToken)
            .ConfigureAwait(false);
        if (!persisted)
            return Fail(GenerationJobFailureKinds.WorkerShutdown, "The job lost its lease, or the page was changed, before the text was stored.", usage);

        return new GenerationJobExecutionResult
        {
            Succeeded = true,
            ProposalId = proposalId,
            AlreadyCompleted = true,
            InputTokens = usage.Input,
            OutputTokens = usage.Output,
            UsageEstimated = usage.Estimated,
        };
    }

    private static GenerationJobExecutionResult Fail(string kind, string message, Usage usage) =>
        new()
        {
            Succeeded = false,
            FailureKind = kind,
            FailureMessageScrubbed = Truncate(message, 512),
            ProposalId = Guid.Empty,
            InputTokens = usage.Input,
            OutputTokens = usage.Output,
            UsageEstimated = usage.Estimated,
        };

    private static string SectionId(PagePlanSection? section) => section?.ClientTempId ?? PageContentSection.PageFieldsId;

    internal static PageContentSection[] ReadSections(IReadOnlyList<ProposalItemDto> items) =>
    [
        .. items.OrderBy(i => i.SortOrder).Select(i =>
            JsonSerializer.Deserialize<PageContentSection>(i.ConstraintsJson, Json)
            ?? throw new PagePlanningValidationException("The stored content could not be read.")),
    ];

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private sealed class Usage
    {
        public int Input { get; private set; }
        public int Output { get; private set; }
        public int Calls { get; private set; }
        public bool Estimated { get; private set; }
        public string? ModelUsed { get; private set; }

        public void Add(AiStructuredGenerationResult answer)
        {
            Input += answer.Usage.InputTokens ?? 0;
            Output += answer.Usage.OutputTokens ?? 0;
            Estimated |= answer.Usage.Estimated;
            ModelUsed = answer.ModelUsed;
            Calls++;
        }
    }
}
