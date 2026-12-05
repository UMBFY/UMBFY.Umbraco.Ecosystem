using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class BusinessDiscoveryJobExecutor
{
    public const int MaxValidationAttempts = 3;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IAiConnectionService _connections;
    private readonly IBusinessDiscoveryProposalStore _proposals;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<BusinessDiscoveryJobExecutor> _logger;

    public BusinessDiscoveryJobExecutor(
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IContentStudioAiProviderRegistry providers,
        IAiConnectionService connections,
        IBusinessDiscoveryProposalStore proposals,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<BusinessDiscoveryJobExecutor> logger)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GenerationJobExecutionResult> ExecuteAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.CancelRequestedUtc is not null)
            return Fail(GenerationJobFailureKinds.Cancelled, "Cancel observed before execution.");
        if (string.IsNullOrWhiteSpace(job.LeaseOwner))
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Job has no lease owner.");

        BusinessDiscoveryJobContext? context = ParseContext(job.JobContextJson);
        if (context is null)
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Job context is missing or invalid.");

        BusinessProfileDto? profile = await _profiles.GetProfileAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null
            || string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
        {
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, "Business profile is not available.");
        }

        BusinessSiteAssignmentDto? assignment =
            await _profiles.GetAssignmentBySiteAsync(job.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (assignment is null || assignment.ProfileId != context.ProfileId)
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, "Profile is not assigned to the site.");

        if (!await SourcesFreshAsync(context, cancellationToken).ConfigureAwait(false))
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, "Knowledge sources changed since the job was enqueued.");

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

        (IReadOnlyList<KnowledgeSourceDto> sources, IReadOnlyList<KnowledgeItemDto> items, IReadOnlyDictionary<Guid, string> manualNotes) =
            await LoadAuthorizedKnowledgeAsync(context, cancellationToken).ConfigureAwait(false);

        BusinessDocument business = BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson);
        BrandDocument brand = BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson);

        BusinessDiscoveryContextBundle contextBundle = BusinessDiscoveryContextAssembler.Assemble(
            sources,
            items,
            manualNotes,
            business,
            brand,
            context.Scopes,
            context.IncludeCurrentDocuments);

        string instructions = BusinessDiscoveryPromptTemplates.BuildInstructions(context.Scopes);
        IReadOnlyList<AiUntrustedSegment> segments =
            BusinessDiscoveryPromptTemplates.BuildEvidenceSegments(contextBundle.EvidenceBlocks);
        string jsonSchema = BusinessDiscoveryJsonSchemaBuilder.Build();
        IReadOnlySet<string> allowedPaths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes(context.Scopes);
        bool missingScope = context.Scopes.Contains(BusinessDiscoveryScopes.MissingInformation, StringComparer.Ordinal);

        int inputTokens = 0;
        int outputTokens = 0;
        bool usageEstimated = true;
        string? lastFailure = null;

        for (int attempt = 1; attempt <= MaxValidationAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (job.CancelRequestedUtc is not null)
                return Fail(GenerationJobFailureKinds.Cancelled, "Cancel observed during execution.");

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
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "Business discovery structured generation failed for job {JobId} attempt {Attempt}.",
                    job.Id,
                    attempt);
                lastFailure = AiErrorSanitizer.Sanitize(ex.Message);
                if (attempt >= MaxValidationAttempts)
                    return Fail(GenerationJobFailureKinds.ExecutorFailed, lastFailure);
                continue;
            }

            inputTokens += providerResult.Usage.InputTokens ?? 0;
            outputTokens += providerResult.Usage.OutputTokens ?? 0;
            usageEstimated = providerResult.Usage.Estimated;

            BusinessDiscoveryValidationResult validation = BusinessDiscoveryOutputValidator.Validate(
                providerResult.OutputJson,
                allowedPaths,
                context.AuthorizedSourceIds.ToHashSet(),
                context.AuthorizedItemIds.ToHashSet(),
                missingScope);

            if (!validation.Accepted || validation.Suggestions is null)
            {
                lastFailure = AiErrorSanitizer.Sanitize(validation.FailureReason ?? "Validation failed.");
                if (attempt >= MaxValidationAttempts)
                    return Fail(GenerationJobFailureKinds.ValidationFailed, lastFailure);
                continue;
            }

            DateTime now = DateTime.UtcNow;
            Guid proposalId = Guid.NewGuid();
            var proposal = new BusinessDiscoveryProposalDto
            {
                Id = proposalId,
                JobId = job.Id,
                ProfileId = context.ProfileId,
                State = BusinessDiscoveryProposalStates.ReadyForReview,
                Revision = 1,
                SiteRootKey = job.SiteRootKey,
                Culture = job.Culture,
                ScopesJson = job.RequestedRolesJson,
                PromptTemplateVersion = BusinessDiscoveryPromptTemplates.Version,
                ProviderId = job.ProviderId,
                ModelId = string.IsNullOrWhiteSpace(providerResult.ModelUsed) ? job.ModelId : providerResult.ModelUsed!,
                CorrelationId = job.CorrelationId,
                CreatedUtc = now,
                UpdatedUtc = now,
                ExpiresUtc = now.AddDays(_options.CurrentValue.EffectiveRetentionDays),
            };

            var itemRows = new List<BusinessDiscoveryItemDto>();
            int order = 0;
            foreach (BusinessDiscoveryValidatedSuggestion suggestion in validation.Suggestions)
            {
                BusinessDiscoveryFieldCatalog.TryGet(suggestion.FieldPath, out BusinessDiscoveryFieldDefinition? def);
                BusinessDiscoveryFieldPathApplier.TryGetCurrentValue(
                    business,
                    brand,
                    suggestion.FieldPath,
                    out string? currentValue);

                itemRows.Add(new BusinessDiscoveryItemDto
                {
                    Id = Guid.NewGuid(),
                    ProposalId = proposalId,
                    FieldPath = suggestion.FieldPath,
                    DocumentKind = def?.DocumentKind ?? string.Empty,
                    OperationType = suggestion.OperationType,
                    CurrentValue = currentValue,
                    ProposedValue = suggestion.ProposedValue,
                    SourceIdsJson = JsonSerializer.Serialize(suggestion.SourceIds),
                    ItemIdsJson = JsonSerializer.Serialize(suggestion.ItemIds),
                    EvidenceClass = suggestion.EvidenceClass,
                    Reason = Truncate(suggestion.Reason, ContentStudioPersistenceConstants.MaxDiscoveryReasonLength),
                    ValidationStatus = suggestion.ValidationStatus,
                    ReviewStatus = BusinessDiscoveryItemStates.Pending,
                    ItemState = BusinessDiscoveryItemStates.Pending,
                    SortOrder = order++,
                });
            }

            job.ProposalId = proposalId;
            job.ActualTokens = inputTokens + outputTokens;
            job.UsageEstimated = usageEstimated;
            job.CompletedUtc = now;
            job.PromptTemplateVersion = BusinessDiscoveryPromptTemplates.Version;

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
                Detail = $"discoveryProposal={proposalId:N};items={itemRows.Count};tokens={job.ActualTokens}",
            };

            bool persisted = await _proposals.TryCreateReadyForReviewAndCompleteJobAsync(
                    proposal,
                    itemRows,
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
                    "Lease lost before persisting business discovery proposal for job {JobId}.",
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

    private async Task<bool> SourcesFreshAsync(BusinessDiscoveryJobContext context, CancellationToken cancellationToken)
    {
        foreach (Guid sourceId in context.SourceIds)
        {
            KnowledgeSourceDto? source = (await _profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken)
                    .ConfigureAwait(false))
                .FirstOrDefault(s => s.Id == sourceId);
            if (source is null)
                return false;
            string fingerprint = source.ContentFingerprint ?? string.Empty;
            if (context.SourceFingerprints.TryGetValue(sourceId, out string? expected)
                && !string.Equals(fingerprint, expected, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private async Task<(IReadOnlyList<KnowledgeSourceDto>, IReadOnlyList<KnowledgeItemDto>, IReadOnlyDictionary<Guid, string>)>
        LoadAuthorizedKnowledgeAsync(BusinessDiscoveryJobContext context, CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeSourceDto> all =
            await _profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        var selected = all.Where(s => context.SourceIds.Contains(s.Id) || context.ManualSourceIds.Contains(s.Id)).ToArray();
        var items = new List<KnowledgeItemDto>();
        var manual = new Dictionary<Guid, string>();
        foreach (KnowledgeSourceDto source in selected)
        {
            if (string.Equals(source.SourceKind, KnowledgeSourceKind.Manual, StringComparison.Ordinal))
            {
                if (!string.IsNullOrWhiteSpace(source.ManualText))
                    manual[source.Id] = source.ManualText!;
                continue;
            }

            IReadOnlyList<KnowledgeItemDto> sourceItems =
                await _knowledge.ListItemsBySourceAsync(source.Id, cancellationToken).ConfigureAwait(false);
            items.AddRange(sourceItems.Where(i => context.AuthorizedItemIds.Contains(i.Id)));
        }

        return (selected, items, manual);
    }

    private static BusinessDiscoveryJobContext? ParseContext(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<BusinessDiscoveryJobContext>(json, JsonOptions);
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
            ProposalId = Guid.Empty,
            FailureKind = kind,
            FailureMessageScrubbed = Truncate(AiErrorSanitizer.Sanitize(message), 1024),
        };

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}