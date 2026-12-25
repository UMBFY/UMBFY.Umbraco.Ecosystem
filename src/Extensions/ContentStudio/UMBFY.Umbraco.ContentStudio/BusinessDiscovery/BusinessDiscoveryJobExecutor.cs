using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class BusinessDiscoveryJobExecutor
{
    public const int MaxValidationAttempts = 3;

    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IAiConnectionService _connections;
    private readonly IBusinessDiscoveryProposalStore _proposals;
    private readonly IKnowledgeExtractionUserResolver _users;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<BusinessDiscoveryJobExecutor> _logger;

    public BusinessDiscoveryJobExecutor(
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IContentStudioAiProviderRegistry providers,
        IAiConnectionService connections,
        IBusinessDiscoveryProposalStore proposals,
        IKnowledgeExtractionUserResolver users,
        BusinessDiscoveryAuthorizationGuard authorization,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<BusinessDiscoveryJobExecutor> logger)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<GenerationJobExecutionResult> ExecuteAsync(
        GenerationJobDto job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.CancelRequestedUtc is not null)
            return Fail(GenerationJobFailureKinds.Cancelled, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.Cancelled));
        if (string.IsNullOrWhiteSpace(job.LeaseOwner))
            return Fail(GenerationJobFailureKinds.ExecutorFailed, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.AuthorizationUnavailable));

        BusinessDiscoveryJobContext? context = BusinessDiscoveryJobContextJson.Deserialize(job.JobContextJson);
        if (context is null)
            return Fail(GenerationJobFailureKinds.ExecutorFailed, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.JobContextInvalid));

        IUser? requester = await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken).ConfigureAwait(false);
        if (requester is null)
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.RequesterUnavailable));

        string? authFailure = await _authorization.ValidateExecutionAsync(job, context, requester, cancellationToken)
            .ConfigureAwait(false);
        if (authFailure is not null)
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(authFailure));

        if (!await BusinessDiscoveryFreshness.IsFreshAsync(context, _profiles, _knowledge, cancellationToken).ConfigureAwait(false))
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));

        IContentStudioAiProvider? provider = _providers.FindProvider(job.ProviderId);
        if (provider is null)
            return Fail(GenerationJobFailureKinds.CredentialRemoved, "AI provider package is not installed.");
        if (provider is not IAiStructuredGenerator structured)
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, "Provider does not support structured generation.");

        (IReadOnlyList<KnowledgeSourceDto> sources, IReadOnlyList<KnowledgeItemDto> items, IReadOnlyDictionary<Guid, string> manualNotes) =
            await LoadAuthorizedKnowledgeAsync(context, cancellationToken).ConfigureAwait(false);

        BusinessProfileDto profile = await _profiles.GetProfileAsync(context.ProfileId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Profile missing after authorization.");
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

        IReadOnlySet<string> allowedPaths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes(context.Scopes);
        bool missingScope = context.Scopes.Contains(BusinessDiscoveryScopes.MissingInformation, StringComparer.Ordinal);
        string? culture = string.Equals(job.Culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal)
            ? null
            : job.Culture;
        string instructions = BusinessDiscoveryPromptTemplates.BuildInstructions(allowedPaths, culture, missingScope);
        IReadOnlyList<AiUntrustedSegment> segments =
            BusinessDiscoveryPromptTemplates.BuildEvidenceSegments(contextBundle.EvidenceBlocks);
        string jsonSchema = BusinessDiscoveryJsonSchemaBuilder.Build(allowedPaths);

        int inputTokens = 0;
        int outputTokens = 0;
        bool usageEstimated = true;
        string? lastFailure = null;
        string? retryFeedback = null;

        for (int attempt = 1; attempt <= MaxValidationAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (job.CancelRequestedUtc is not null)
                return Fail(GenerationJobFailureKinds.Cancelled, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.Cancelled));

            authFailure = await _authorization.ValidateExecutionAsync(job, context, requester, cancellationToken)
                .ConfigureAwait(false);
            if (authFailure is not null)
                return Fail(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(authFailure));

            if (!await BusinessDiscoveryFreshness.IsFreshAsync(context, _profiles, _knowledge, cancellationToken).ConfigureAwait(false))
                return Fail(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));

            AiResolvedConnection connection;
            try
            {
                connection = await _connections.ResolveForOutboundAsync(
                        job.ProviderConnectionId,
                        AiOutboundPurpose.ContentTransmission,
                        job.SiteRootKey,
                        job.RequestedByPrincipalKey == Guid.Empty ? null : job.RequestedByPrincipalKey,
                        new AiModelUse(job.ModelId),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (AiConnectionPolicyException ex)
            {
                return Fail(GenerationJobFailureKinds.BlockedByPolicy, AiErrorSanitizer.Sanitize(ex.Message));
            }

            AiStructuredGenerationResult providerResult;
            try
            {
                providerResult = await StructuredGenerationCall.InvokeAsync(
                        structured,
                        connection,
                        new AiStructuredGenerationRequest(
                            job.CorrelationId.ToString("N"),
                            job.ModelId,
                            instructions,
                            segments,
                            jsonSchema,
                            MaxOutputTokens: _options.CurrentValue.EffectiveMaxOutputTokens,
                            Timeout: _options.CurrentValue.RequestTimeout),
                        retryFeedback,
                        GenerationJobRoute.CanSwitch(job),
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
                    "Business discovery structured generation failed non-retryably for job {JobId} attempt {Attempt} (kind {Kind}, {Code}).",
                    job.Id,
                    attempt,
                    ex.Error.Kind,
                    BusinessDiscoveryFailureCodes.ProviderFailed);
                string kind = GenerationJobFailureKinds.From(ex.Error.Kind);
                return Fail(kind, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.ProviderFailed));
            }
            catch (Exception)
            {
                _logger.LogWarning(
                    "Business discovery structured generation failed for job {JobId} attempt {Attempt} ({Code}).",
                    job.Id,
                    attempt,
                    BusinessDiscoveryFailureCodes.ProviderFailed);
                lastFailure = BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.ProviderFailed);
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
                contextBundle.TransmittedSourceIds,
                contextBundle.TransmittedItemIds,
                contextBundle.ItemToSourceMap,
                missingScope);

            if (!validation.Accepted || validation.Suggestions is null)
            {
                lastFailure = BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.ValidationFailed);
                retryFeedback = AiErrorSanitizer.Sanitize(validation.FailureReason ?? lastFailure);
                if (attempt >= MaxValidationAttempts)
                    return Fail(GenerationJobFailureKinds.ValidationFailed, lastFailure);
                continue;
            }

            authFailure = await _authorization.ValidateExecutionAsync(job, context, requester, cancellationToken)
                .ConfigureAwait(false);
            if (authFailure is not null)
                return Fail(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(authFailure));

            if (!await BusinessDiscoveryFreshness.IsFreshAsync(context, _profiles, _knowledge, cancellationToken).ConfigureAwait(false))
                return Fail(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));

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
                string proposedValue = BusinessDiscoveryFieldPathApplier.WhatIsNew(
                    business, brand, suggestion.FieldPath, suggestion.OperationType, suggestion.ProposedValue);
                if (proposedValue.Length == 0 && suggestion.ProposedValue.Length > 0)
                    continue;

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
                    ProposedValue = proposedValue,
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

            if (itemRows.Count == 0)
                return Fail(GenerationJobFailureKinds.ValidationFailed, BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.NothingNew));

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

        return Fail(GenerationJobFailureKinds.ValidationFailed, lastFailure ?? BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.ValidationFailed));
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