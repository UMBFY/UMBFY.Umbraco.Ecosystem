using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// M4.2 executor: scoped Component Intelligence → strict structured page plan → deterministic validation →
/// ReadyForReview proposal. Never writes Umbraco content.
/// </summary>
public sealed class PagePlanningJobExecutor : IGenerationJobExecutor
{
    public const int MaxValidationAttempts = 3;
    public const string PlanItemRole = "page-plan";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly IComponentIntelligenceService _components;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IAiConnectionService _connections;
    private readonly IProposalStore _proposals;
    private readonly IKnowledgeExtractionUserResolver _users;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<PagePlanningJobExecutor> _logger;

    public PagePlanningJobExecutor(
        IComponentIntelligenceService components,
        IContentStudioAiProviderRegistry providers,
        IAiConnectionService connections,
        IProposalStore proposals,
        IKnowledgeExtractionUserResolver users,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<PagePlanningJobExecutor> logger)
    {
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GenerationJobExecutionResult> ExecuteAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        if (job.CancelRequestedUtc is not null)
        {
            return Fail(GenerationJobFailureKinds.Cancelled, "Cancel observed before execution.");
        }

        if (string.IsNullOrWhiteSpace(job.LeaseOwner))
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Job has no lease owner.");

        PagePlanSubmitRequest? request = DeserializeRequest(job.JobContextJson);
        if (request is null)
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Page-plan job context is missing or invalid.");

        IUser? requester = await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken)
            .ConfigureAwait(false);
        if (requester is null)
            return Fail(GenerationJobFailureKinds.PermissionLost, "Requesting user is no longer available.");

        ScopedComponentIntelligenceCatalogue scoped;
        try
        {
            scoped = await _components.GetScopedCatalogueAsync(
                    requester,
                    new ScopedComponentIntelligenceRequest
                    {
                        SiteRootKey = request.SiteRootKey,
                        Culture = string.IsNullOrWhiteSpace(request.Culture) ? job.Culture : request.Culture.Trim(),
                        ParentDocumentKey = request.ParentDocumentKey,
                        TargetDocumentTypeKey = request.TargetDocumentTypeKey,
                        TargetPropertyTypeKey = request.TargetPropertyTypeKey,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ComponentIntelligenceForbiddenException ex)
        {
            return Fail(GenerationJobFailureKinds.PermissionLost, Truncate(ex.Message, 512));
        }
        catch (ComponentIntelligenceValidationException ex)
        {
            return Fail(GenerationJobFailureKinds.ValidationFailed, Truncate(ex.Message, 512));
        }

        if (!string.IsNullOrWhiteSpace(request.SchemaFingerprint)
            && !string.Equals(request.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal))
        {
            return Fail(GenerationJobFailureKinds.SchemaChanged, "Schema fingerprint changed before page planning.");
        }

        if (scoped.AllowedComponents.Count == 0 || scoped.CompositionProperties.Count == 0)
        {
            return Fail(
                GenerationJobFailureKinds.ValidationFailed,
                "No allowed components or composition properties are available for the selected scope.");
        }

        IContentStudioAiProvider? provider = _providers.FindProvider(job.ProviderId);
        if (provider is null)
            return Fail(GenerationJobFailureKinds.CredentialRemoved, "AI provider package is not installed.");
        if (provider is not IAiStructuredGenerator structured)
        {
            return Fail(
                GenerationJobFailureKinds.ProviderConfiguration,
                "Selected provider does not support structured output required for page planning.");
        }

        AiResolvedConnection connection;
        try
        {
            connection = await _connections.ResolveForOutboundAsync(
                    job.ProviderConnectionId,
                    AiOutboundPurpose.ContentTransmission,
                    job.SiteRootKey,
                    job.RequestedByPrincipalKey == Guid.Empty ? null : job.RequestedByPrincipalKey,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AiConnectionPolicyException ex)
        {
            _logger.LogWarning(ex, "Failed to resolve AI connection for page-plan job {JobId}.", job.Id);
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, AiErrorSanitizer.Sanitize(ex.Message));
        }

        string schema;
        try
        {
            schema = PagePlanJsonSchemaBuilder.Build();
        }
        catch (InvalidOperationException ex)
        {
            return Fail(GenerationJobFailureKinds.ProviderConfiguration, Truncate(ex.Message, 512));
        }

        string instructions = PagePlanPromptTemplates.BuildInstructions(request, scoped);
        IReadOnlyList<AiUntrustedSegment> segments = PagePlanPromptTemplates.BuildUntrustedSegments(request, scoped);

        string? lastFailure = null;
        for (int attempt = 1; attempt <= MaxValidationAttempts; attempt++)
        {
            if (job.CancelRequestedUtc is not null)
                return Fail(GenerationJobFailureKinds.Cancelled, "Cancel observed during page planning.");

            AiStructuredGenerationResult providerResult;
            try
            {
                providerResult = await structured.GenerateStructuredAsync(
                        connection,
                        new AiStructuredGenerationRequest(
                            job.CorrelationId.ToString("D"),
                            string.IsNullOrWhiteSpace(job.ModelId) ? connection.ModelId ?? string.Empty : job.ModelId,
                            instructions,
                            segments,
                            schema,
                            MaxOutputTokens: Math.Clamp(_options.CurrentValue.RequestTimeoutSeconds * 40, 256, 8192),
                            Timeout: _options.CurrentValue.RequestTimeout),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Provider call failed for page-plan job {JobId} attempt {Attempt}.", job.Id, attempt);
                lastFailure = "Provider call failed for page planning.";
                if (attempt >= MaxValidationAttempts)
                    return Fail(GenerationJobFailureKinds.ExecutorFailed, lastFailure);
                continue;
            }

            PagePlanValidationResult validation = PagePlanValidator.ValidateProviderOutput(
                providerResult.OutputJson,
                request,
                scoped);

            if (!validation.Accepted || validation.Plan is null)
            {
                lastFailure = validation.Errors.Count > 0
                    ? string.Join(' ', validation.Errors.Take(3))
                    : "Page plan failed deterministic validation.";
                if (!validation.Retryable || attempt >= MaxValidationAttempts)
                {
                    return Fail(
                        validation.Retryable
                            ? GenerationJobFailureKinds.ValidationFailed
                            : GenerationJobFailureKinds.ProviderConfiguration,
                        Truncate(lastFailure, 512));
                }

                continue;
            }

            DateTime now = DateTime.UtcNow;
            Guid proposalId = Guid.NewGuid();
            string planJson = JsonSerializer.Serialize(validation.Plan, JsonOptions);
            var proposal = new ProposalDto
            {
                Id = proposalId,
                JobId = job.Id,
                State = ProposalStates.ReadyForReview,
                Revision = 1,
                SiteRootKey = job.SiteRootKey,
                ContentKey = request.ExistingDocumentKey ?? Guid.Empty,
                Culture = job.Culture,
                Segment = job.Segment,
                ContentVersionId = job.ContentVersionId,
                ContentUpdateUtc = job.ContentUpdateUtc,
                SchemaFingerprint = scoped.SchemaFingerprint,
                MappingRevision = job.MappingRevision,
                PromptTemplateVersion = PagePlanPromptTemplates.Version,
                ProviderId = job.ProviderId,
                ModelId = string.IsNullOrWhiteSpace(providerResult.ModelUsed) ? job.ModelId : providerResult.ModelUsed!,
                SupersedesProposalId = Guid.Empty,
                CorrelationId = job.CorrelationId,
                CreatedUtc = now,
                UpdatedUtc = now,
                ExpiresUtc = now.AddDays(_options.CurrentValue.EffectiveRetentionDays),
            };

            var items = new List<ProposalItemDto>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    ProposalId = proposalId,
                    Role = PlanItemRole,
                    PropertyTypeKey = request.TargetPropertyTypeKey ?? Guid.Empty,
                    PropertyAlias = "pagePlan",
                    Culture = job.Culture,
                    EditorKind = "PagePlan",
                    BindingFingerprint = scoped.SchemaFingerprint,
                    BeforeValueHash = GenerationOutputValidator.HashValue(null),
                    BeforeValue = string.Empty,
                    ProposedValue = Truncate(validation.Plan.PageObjective, ContentStudioPersistenceConstants.MaxProposedValueLength),
                    ConstraintsJson = planJson,
                    Rationale = Truncate(validation.Plan.SeoIntent, 512),
                    ItemState = ProposalItemStates.Pending,
                    UnsupportedReason = string.Empty,
                    Decision = string.Empty,
                    DecidedBy = Guid.Empty,
                    SortOrder = 0,
                },
            };

            job.ProposalId = proposalId;
            job.ActualTokens = (providerResult.Usage.InputTokens ?? 0) + (providerResult.Usage.OutputTokens ?? 0);
            job.UsageEstimated = providerResult.Usage.Estimated;
            job.CompletedUtc = now;
            job.PromptTemplateVersion = PagePlanPromptTemplates.Version;
            job.SchemaFingerprint = scoped.SchemaFingerprint;

            var usage = new GenerationUsageDto
            {
                Id = Guid.NewGuid(),
                JobId = job.Id,
                AttemptNumber = job.AttemptCount,
                SiteRootKey = job.SiteRootKey,
                PrincipalKey = job.RequestedByPrincipalKey,
                DayUtc = now.Date,
                ProviderId = job.ProviderId,
                ModelId = proposal.ModelId,
                InputTokens = providerResult.Usage.InputTokens ?? 0,
                OutputTokens = providerResult.Usage.OutputTokens ?? 0,
                Estimated = providerResult.Usage.Estimated,
                CreatedUtc = now,
            };

            var audit = new GenerationJobAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = now,
                ActorKey = Guid.Empty,
                Action = GenerationJobAuditActions.JobCompleted,
                JobId = job.Id,
                CorrelationId = job.CorrelationId,
                Detail = $"pagePlanProposal={proposalId:N};sections={validation.Plan.Sections.Count};executable={validation.Plan.ExecutableComposition}",
            };

            bool persisted = await _proposals.TryCreateReadyForReviewAndCompleteJobAsync(
                    proposal,
                    items,
                    job,
                    job.LeaseOwner,
                    job.Revision,
                    audit,
                    usage,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!persisted)
                return Fail(GenerationJobFailureKinds.WorkerShutdown, "Lease lost before page-plan proposal persistence.");

            return new GenerationJobExecutionResult
            {
                Succeeded = true,
                ProposalId = proposalId,
                AlreadyCompleted = true,
                InputTokens = providerResult.Usage.InputTokens ?? 0,
                OutputTokens = providerResult.Usage.OutputTokens ?? 0,
                UsageEstimated = providerResult.Usage.Estimated,
            };
        }

        return Fail(
            GenerationJobFailureKinds.ValidationFailed,
            Truncate(lastFailure ?? "Page plan validation exhausted retries.", 512));
    }

    internal static PagePlanSubmitRequest? DeserializeRequest(string? jobContextJson)
    {
        if (string.IsNullOrWhiteSpace(jobContextJson))
            return null;
        try
        {
            return JsonSerializer.Deserialize<PagePlanSubmitRequest>(jobContextJson, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static GenerationJobExecutionResult Fail(string kind, string message) =>
        new()
        {
            Succeeded = false,
            FailureKind = kind,
            FailureMessageScrubbed = message,
            ProposalId = Guid.Empty,
        };

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
