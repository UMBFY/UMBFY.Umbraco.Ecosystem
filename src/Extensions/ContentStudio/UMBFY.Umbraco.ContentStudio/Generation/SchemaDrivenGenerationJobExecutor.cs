using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Production M3.4 executor: plan → context → structured provider call → whole-output validation → atomic
/// ReadyForReview proposal + job Complete. Never writes Umbraco content. Core stays provider-independent.
/// </summary>
public sealed class SchemaDrivenGenerationJobExecutor : IGenerationJobExecutor
{
    public const int MaxValidationAttempts = 3;

    private static readonly JsonSerializerOptions ConstraintsJson = new() { WriteIndented = false };

    private readonly IGenerationContentReader _contentReader;
    private readonly IGenerationPlanBuilder _planBuilder;
    private readonly IGenerationContextAssembler _contextAssembler;
    private readonly IContextIntelligenceAssembler _contextIntelligence;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IKnowledgeExtractionUserResolver _users;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IAiConnectionService _connections;
    private readonly IProposalStore _proposals;
    private readonly IBusinessCultureCatalog? _cultures;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<SchemaDrivenGenerationJobExecutor> _logger;

    public SchemaDrivenGenerationJobExecutor(
        IGenerationContentReader contentReader,
        IGenerationPlanBuilder planBuilder,
        IGenerationContextAssembler contextAssembler,
        IContextIntelligenceAssembler contextIntelligence,
        BusinessDiscoveryAuthorizationGuard authorization,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IKnowledgeExtractionUserResolver users,
        IContentStudioAiProviderRegistry providers,
        IAiConnectionService connections,
        IProposalStore proposals,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<SchemaDrivenGenerationJobExecutor> logger,
        IBusinessCultureCatalog? cultures = null)
    {
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _planBuilder = planBuilder ?? throw new ArgumentNullException(nameof(planBuilder));
        _contextAssembler = contextAssembler ?? throw new ArgumentNullException(nameof(contextAssembler));
        _contextIntelligence = contextIntelligence ?? throw new ArgumentNullException(nameof(contextIntelligence));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cultures = cultures;
    }

    public async Task<GenerationJobExecutionResult> ExecuteAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        if (job.CancelRequestedUtc is not null)
        {
            return new GenerationJobExecutionResult
            {
                Succeeded = false,
                FailureKind = GenerationJobFailureKinds.Cancelled,
                FailureMessageScrubbed = "Cancel observed before execution.",
            };
        }

        if (string.IsNullOrWhiteSpace(job.LeaseOwner))
        {
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Job has no lease owner.");
        }

        GenerationContentSnapshot? content = await _contentReader
            .GetAsync(job.ContentKey, NullIfEmpty(job.Culture), cancellationToken)
            .ConfigureAwait(false);
        if (content is null)
            return Fail(GenerationJobFailureKinds.PermissionLost, "Target content was not found.");

        if (content.IsExcluded)
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, content.ExclusionReason ?? "Content type is excluded.");

        IReadOnlyList<string> roles = ParseRoles(job.RequestedRolesJson);
        GenerationPlan plan = await _planBuilder.BuildAsync(
                content,
                job.SiteRootKey,
                NullIfEmpty(job.Culture),
                roles,
                job.SchemaFingerprint,
                job.MappingRevision,
                cancellationToken)
            .ConfigureAwait(false);

        if (plan.Items.Count == 0)
        {
            return Fail(
                GenerationJobFailureKinds.BlockedByPolicy,
                "No Valid text mappings were available for the requested roles.");
        }

        // Current-language authorization for every job (including non-BI). Document Update alone is insufficient.
        if (_cultures is not null)
        {
            IUser? languagePrincipal = await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken)
                .ConfigureAwait(false);
            if (languagePrincipal is null)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.RequesterUnavailable));
            }

            string cultureKey = string.IsNullOrWhiteSpace(job.Culture)
                ? ContentStudioPersistenceConstants.AllCulturesSentinel
                : job.Culture.Trim();
            try
            {
                await _cultures.EnsureUserMayAccessCultureAsync(languagePrincipal, cultureKey, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (BusinessProfileForbiddenException ex)
            {
                return Fail(GenerationJobFailureKinds.BlockedByPolicy, ex.Message);
            }
            catch (BusinessProfileValidationException ex)
            {
                return Fail(GenerationJobFailureKinds.BlockedByPolicy, ex.Message);
            }
        }

        // Fail closed for all jobs (including non-BI): content/schema/mapping must still match submit fences.
        if (!string.IsNullOrWhiteSpace(job.ContentVersionId)
            && !string.Equals(job.ContentVersionId.Trim(), content.ContentVersionId, StringComparison.Ordinal))
        {
            return Fail(
                GenerationJobFailureKinds.SchemaChanged,
                "Content version changed since the generation job was submitted.");
        }

        if (!string.IsNullOrWhiteSpace(job.SchemaFingerprint)
            && !string.Equals(job.SchemaFingerprint.Trim(), plan.SchemaFingerprint, StringComparison.Ordinal))
        {
            return Fail(
                GenerationJobFailureKinds.SchemaChanged,
                "Schema fingerprint changed since the generation job was submitted.");
        }

        // Always compare (including MappingRevision == 0). A zero stamp with a non-empty plan is
        // never a valid fingerprint match — fail closed rather than skipping drift detection.
        if (job.MappingRevision != plan.MappingRevision)
        {
            return Fail(
                GenerationJobFailureKinds.SchemaChanged,
                "Semantic mappings changed since the generation job was submitted. Refresh the plan and regenerate.");
        }

        IContentStudioAiProvider? provider = _providers.FindProvider(job.ProviderId);
        if (provider is null)
            return Fail(GenerationJobFailureKinds.CredentialRemoved, "AI provider package is not installed.");

        if (provider is not IAiStructuredGenerator structured)
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, "Provider does not support structured generation.");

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
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, AiErrorSanitizer.Sanitize(ex.Message));
        }

        bool expectsBusinessContext = ContextIntelligenceJobContext.JobExpectsBusinessContext(job);
        ContextIntelligenceJobContext? intelligenceContext =
            ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson);
        if (expectsBusinessContext)
        {
            if (intelligenceContext is null || !intelligenceContext.IncludeBusinessContext)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
            }
        }

        IUser? requester = intelligenceContext is not null
            ? await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken).ConfigureAwait(false)
            : null;
        if (intelligenceContext is not null)
        {
            if (requester is null)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.RequesterUnavailable));
            }

            string? authFailure = await _authorization
                .ValidateContextIntelligenceExecutionAsync(job, intelligenceContext, requester, cancellationToken)
                .ConfigureAwait(false);
            if (authFailure is not null)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(authFailure));
            }

            if (!await ContextIntelligenceFreshness
                    .IsFreshAsync(intelligenceContext, _profiles, _knowledge, _contentReader, cancellationToken)
                    .ConfigureAwait(false))
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
            }

            if (!string.IsNullOrWhiteSpace(intelligenceContext.SchemaFingerprint)
                && !string.Equals(
                    plan.SchemaFingerprint,
                    intelligenceContext.SchemaFingerprint,
                    StringComparison.Ordinal))
            {
                return Fail(GenerationJobFailureKinds.SchemaChanged, "Schema fingerprint changed since job submit.");
            }

            string expectedMappingFence = BindingFingerprint.ForMappingFence(plan.ContentTypeKey, plan.MappingRevision);
            if (!string.Equals(
                    expectedMappingFence,
                    intelligenceContext.SemanticMappingFingerprint,
                    StringComparison.Ordinal)
                || plan.MappingRevision != intelligenceContext.MappingRevision)
            {
                return Fail(GenerationJobFailureKinds.SchemaChanged, "Semantic mappings changed since job submit.");
            }
        }

        GenerationContextBundle context = await _contextAssembler
            .AssembleAsync(plan, content, job.BriefText, job.SiteRootKey, cancellationToken)
            .ConfigureAwait(false);

        if (intelligenceContext is not null && requester is not null)
        {
            ContextIntelligenceBundle? businessBundle = await _contextIntelligence
                .AssembleFromJobContextAsync(intelligenceContext, plan, requester, cancellationToken)
                .ConfigureAwait(false);
            if (businessBundle is null || !businessBundle.Included)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
            }

            context = context.WithBusinessContext(businessBundle.Segments, intelligenceContext.GenerationObjective);
        }

        bool businessAware = context.UsesBusinessContext;
        string promptVersion = GenerationPromptTemplates.ResolveTemplateVersion(businessAware);
        string instructions = GenerationPromptTemplates.BuildInstructions(
            plan,
            businessAware,
            context.GenerationObjective);
        IReadOnlyList<AiUntrustedSegment> segments = GenerationPromptTemplates.BuildUntrustedSegments(plan, context);
        HashSet<Guid> allowedEvidenceItemIds = intelligenceContext?.TransmittedKnowledgeItems
            .Select(i => i.ItemId)
            .ToHashSet() ?? [];
        string jsonSchema = GenerationJsonSchemaBuilder.Build(plan, businessAware);

        int inputTokens = 0;
        int outputTokens = 0;
        bool usageEstimated = true;
        string? lastFailure = null;

        for (int attempt = 1; attempt <= MaxValidationAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (job.CancelRequestedUtc is not null)
            {
                return new GenerationJobExecutionResult
                {
                    Succeeded = false,
                    FailureKind = GenerationJobFailureKinds.Cancelled,
                    FailureMessageScrubbed = "Cancel observed during execution.",
                };
            }

            if (intelligenceContext is not null && requester is not null)
            {
                string? authFailure = await _authorization
                    .ValidateContextIntelligenceExecutionAsync(job, intelligenceContext, requester, cancellationToken)
                    .ConfigureAwait(false);
                if (authFailure is not null)
                {
                    return Fail(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(authFailure));
                }

                if (!await ContextIntelligenceFreshness
                        .IsFreshAsync(intelligenceContext, _profiles, _knowledge, _contentReader, cancellationToken)
                        .ConfigureAwait(false))
                {
                    return Fail(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
                }
            }

            AiStructuredGenerationResult providerResult;
            try
            {
                providerResult = await structured.GenerateStructuredAsync(
                        connection,
                        new AiStructuredGenerationRequest(
                            job.CorrelationId.ToString("N"),
                            job.ModelId,
                            instructions,
                            segments,
                            jsonSchema,
                            MaxOutputTokens: Math.Clamp(_options.CurrentValue.RequestTimeoutSeconds * 40, 256, 8192),
                            Timeout: _options.CurrentValue.RequestTimeout),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (AiProviderException ex) when (!ex.Error.Retryable)
            {
                _logger.LogWarning(
                    "Structured generation failed non-retryably for job {JobId} attempt {Attempt} (correlation {CorrelationId}, kind {Kind}).",
                    job.Id,
                    attempt,
                    job.CorrelationId,
                    ex.Error.Kind);
                string kind = ex.Error.Kind is AiProviderErrorKind.Configuration or AiProviderErrorKind.InvalidRequest
                    ? GenerationJobFailureKinds.ProviderConfiguration
                    : GenerationJobFailureKinds.ExecutorFailed;
                return Fail(kind, AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "Structured generation failed for job {JobId} attempt {Attempt} (correlation {CorrelationId}).",
                    job.Id,
                    attempt,
                    job.CorrelationId);
                lastFailure = AiErrorSanitizer.Sanitize(ex.Message);
                if (attempt >= MaxValidationAttempts)
                    return Fail(GenerationJobFailureKinds.ExecutorFailed, lastFailure);
                continue;
            }

            inputTokens += providerResult.Usage.InputTokens ?? 0;
            outputTokens += providerResult.Usage.OutputTokens ?? 0;
            usageEstimated = providerResult.Usage.Estimated;

            GenerationValidationResult validation = GenerationOutputValidator.Validate(
                plan,
                providerResult.OutputJson,
                businessAware,
                businessAware ? allowedEvidenceItemIds : null);
            if (!validation.Accepted || validation.Values is null)
            {
                lastFailure = AiErrorSanitizer.Sanitize(validation.FailureReason ?? "Validation failed.");
                if (attempt >= MaxValidationAttempts)
                    return Fail(GenerationJobFailureKinds.ValidationFailed, lastFailure);
                continue;
            }

            if (intelligenceContext is not null && requester is not null)
            {
                string? authBeforePersist = await _authorization
                    .ValidateContextIntelligenceExecutionAsync(job, intelligenceContext, requester, cancellationToken)
                    .ConfigureAwait(false);
                if (authBeforePersist is not null)
                {
                    return Fail(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(authBeforePersist));
                }

                if (!await ContextIntelligenceFreshness
                        .IsFreshAsync(intelligenceContext, _profiles, _knowledge, _contentReader, cancellationToken)
                        .ConfigureAwait(false))
                {
                    return Fail(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
                }
            }

            Guid proposalId = Guid.NewGuid();
            DateTime now = DateTime.UtcNow;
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
                // Stamp execute-time live fences — never prefer a possibly-stale job copy.
                ContentVersionId = plan.ContentVersionId,
                ContentUpdateUtc = plan.ContentUpdateUtc ?? job.ContentUpdateUtc,
                SchemaFingerprint = plan.SchemaFingerprint,
                MappingRevision = plan.MappingRevision,
                PromptTemplateVersion = promptVersion,
                ProviderId = job.ProviderId,
                ModelId = string.IsNullOrWhiteSpace(providerResult.ModelUsed) ? job.ModelId : providerResult.ModelUsed!,
                SupersedesProposalId = Guid.Empty,
                CorrelationId = job.CorrelationId,
                CreatedUtc = now,
                UpdatedUtc = now,
                ExpiresUtc = now.AddDays(_options.CurrentValue.EffectiveRetentionDays),
            };

            List<ProposalItemDto> items = [];
            int order = 0;
            foreach (GenerationPlanItem planItem in plan.Items)
            {
                string proposed = validation.Values[planItem.Role];
                items.Add(new ProposalItemDto
                {
                    Id = Guid.NewGuid(),
                    ProposalId = proposalId,
                    Role = planItem.Role,
                    PropertyTypeKey = planItem.PropertyTypeKey,
                    PropertyAlias = planItem.PropertyAlias,
                    Culture = plan.Culture,
                    EditorKind = planItem.EditorKind,
                    BindingFingerprint = planItem.BindingFingerprint,
                    BeforeValueHash = GenerationOutputValidator.HashValue(planItem.CurrentValue),
                    BeforeValue = TruncateStored(planItem.CurrentValue),
                    ProposedValue = TruncateStored(proposed),
                    ConstraintsJson = JsonSerializer.Serialize(new
                    {
                        planItem.Mandatory,
                        planItem.MaxChars,
                        planItem.ValidationRegExp,
                        planItem.EditorKind,
                    }, ConstraintsJson),
                    Rationale = string.Empty,
                    ItemState = ProposalItemStates.Pending,
                    UnsupportedReason = string.Empty,
                    Decision = string.Empty,
                    DecidedBy = Guid.Empty,
                    SortOrder = order++,
                });
            }

            foreach (GenerationUnsupportedTarget unsupported in plan.Unsupported)
            {
                items.Add(new ProposalItemDto
                {
                    Id = Guid.NewGuid(),
                    ProposalId = proposalId,
                    Role = unsupported.Role,
                    PropertyTypeKey = Guid.Empty,
                    PropertyAlias = unsupported.PropertyAlias ?? string.Empty,
                    Culture = plan.Culture,
                    EditorKind = string.Empty,
                    BindingFingerprint = string.Empty,
                    BeforeValueHash = GenerationOutputValidator.HashValue(null),
                    ItemState = ProposalItemStates.Unsupported,
                    UnsupportedReason = Truncate(unsupported.Reason, 512),
                    Decision = string.Empty,
                    DecidedBy = Guid.Empty,
                    ConstraintsJson = "{}",
                    SortOrder = order++,
                });
            }

            job.ProposalId = proposalId;
            job.ActualTokens = inputTokens + outputTokens;
            job.UsageEstimated = usageEstimated;
            job.CompletedUtc = now;
            job.PromptTemplateVersion = promptVersion;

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
                InputTokens = inputTokens,
                OutputTokens = outputTokens,
                Estimated = usageEstimated,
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
                Detail = $"proposal={proposalId:N};items={plan.Items.Count};unsupported={plan.Unsupported.Count};tokens={job.ActualTokens}",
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
            {
                _logger.LogInformation(
                    "Lease lost before persisting proposal for job {JobId}; discarding validated output.",
                    job.Id);
                return Fail(GenerationJobFailureKinds.WorkerShutdown, "Lease lost before proposal persistence.");
            }

            return new GenerationJobExecutionResult
            {
                Succeeded = true,
                ProposalId = proposalId,
                AlreadyCompleted = true,
                InputTokens = inputTokens,
                OutputTokens = outputTokens,
                UsageEstimated = usageEstimated,
            };
        }

        return Fail(GenerationJobFailureKinds.ValidationFailed, lastFailure ?? "Validation failed.");
    }

    private static GenerationJobExecutionResult Fail(string kind, string message) =>
        new()
        {
            Succeeded = false,
            ProposalId = Guid.Empty,
            FailureKind = kind,
            FailureMessageScrubbed = Truncate(AiErrorSanitizer.Sanitize(message), 1024),
        };

    private static IReadOnlyList<string> ParseRoles(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return GenerationSupportedRoles.TextRoles;
        try
        {
            string[]? roles = JsonSerializer.Deserialize<string[]>(json);
            return roles is { Length: > 0 } ? roles : GenerationSupportedRoles.TextRoles;
        }
        catch (JsonException)
        {
            return GenerationSupportedRoles.TextRoles;
        }
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? TruncateStored(string? value)
    {
        if (value is null)
            return null;
        return value.Length <= ContentStudioPersistenceConstants.MaxProposedValueLength
            ? value
            : value[..ContentStudioPersistenceConstants.MaxProposedValueLength];
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
