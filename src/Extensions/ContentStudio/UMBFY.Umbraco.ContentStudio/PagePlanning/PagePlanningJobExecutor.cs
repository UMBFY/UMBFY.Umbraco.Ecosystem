using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// M4.2 executor: scoped Component Intelligence → business-context freshness →
/// strict structured page plan → deterministic validation → ReadyForReview proposal.
/// Never writes Umbraco content.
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
    private readonly IContextIntelligenceAssembler _contextIntelligence;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IGenerationContentReader _contentReader;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _options;
    private readonly ILogger<PagePlanningJobExecutor> _logger;

    public PagePlanningJobExecutor(
        IComponentIntelligenceService components,
        IContentStudioAiProviderRegistry providers,
        IAiConnectionService connections,
        IProposalStore proposals,
        IKnowledgeExtractionUserResolver users,
        IContextIntelligenceAssembler contextIntelligence,
        BusinessDiscoveryAuthorizationGuard authorization,
        IContentStudioAccessService access,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IGenerationContentReader contentReader,
        IOptionsMonitor<ContentStudioAiJobsOptions> options,
        ILogger<PagePlanningJobExecutor> logger)
    {
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _contextIntelligence = contextIntelligence ?? throw new ArgumentNullException(nameof(contextIntelligence));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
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
            return Fail(GenerationJobFailureKinds.Cancelled, "Cancel observed before execution.");

        if (string.IsNullOrWhiteSpace(job.LeaseOwner))
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Job has no lease owner.");

        PagePlanJobContext? deserialized = PagePlanJobContextJson.Deserialize(job.JobContextJson);
        PagePlanSubmitRequest? request = deserialized?.Request;
        if (deserialized is null || request is null)
            return Fail(GenerationJobFailureKinds.ExecutorFailed, "Page-plan job context is missing or invalid.");
        PagePlanJobContext envelope = deserialized;
        if (string.IsNullOrWhiteSpace(envelope.OutboundConnectionFingerprint))
            return Fail(GenerationJobFailureKinds.BlockedByPolicy, "Page-plan connection identity was not frozen. Request a new plan.");

        if (string.Equals(request.IntentKind, PagePlanIntentKinds.ImproveExisting, StringComparison.Ordinal)
            && !PagePlanImproveExistingPolicy.Enabled)
        {
            return Fail(GenerationJobFailureKinds.ValidationFailed, PagePlanImproveExistingPolicy.Message);
        }

        IUser? requester = await _users.ResolveAsync(job.RequestedByPrincipalKey, cancellationToken)
            .ConfigureAwait(false);
        if (requester is null)
            return Fail(GenerationJobFailureKinds.PermissionLost, "Requesting user is no longer available.");

        // Recheck Browse/Update on the authority document before provider work.
        Guid authority = job.ContentKey != Guid.Empty
            ? job.ContentKey
            : request.ExistingDocumentKey ?? request.ParentDocumentKey ?? Guid.Empty;
        if (authority == Guid.Empty
            || !await CanBrowseAndUpdateAsync(requester, authority, cancellationToken).ConfigureAwait(false))
        {
            return Fail(GenerationJobFailureKinds.PermissionLost, "Browse/Update permission was revoked for the planning target.");
        }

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

        if (scoped.AllowedComponents.Count == 0 || scoped.CompositionProperties.Count == 0)
        {
            return Fail(
                GenerationJobFailureKinds.ValidationFailed,
                "No allowed components or composition properties are available for the selected scope.");
        }

        string catalogueJson;
        string catalogueFingerprint;
        string? initialFingerprintFailure = CompareLiveFingerprints(
            request,
            job,
            envelope,
            scoped,
            out catalogueJson,
            out catalogueFingerprint);
        if (initialFingerprintFailure is not null)
            return Fail(GenerationJobFailureKinds.SchemaChanged, initialFingerprintFailure);

        ContextIntelligenceBundle? businessBundle = null;
        ContextIntelligenceJobContext? business = envelope.Business;
        if (request.IncludeBusinessContext)
        {
            if (business is null || !business.IncludeBusinessContext)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    "Business context was requested but no frozen context manifest is available.");
            }

            string? authFailure = await _authorization
                .ValidateContextIntelligenceExecutionAsync(job, business, requester, cancellationToken)
                .ConfigureAwait(false);
            if (authFailure is not null)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(authFailure));
            }

            // CI guard keys brief consent off job.BriefText only; page plans also transmit objective/audience/name.
            string? editorialConsent = await _authorization
                .ValidateTransmissionConsentAsync(
                    job,
                    includeBusinessKnowledge: false,
                    includeBrief: PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job),
                    cancellationToken)
                .ConfigureAwait(false);
            if (editorialConsent is not null)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(editorialConsent));
            }

            if (!await ContextIntelligenceFreshness
                    .IsFreshAsync(business, _profiles, _knowledge, _contentReader, cancellationToken)
                    .ConfigureAwait(false))
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
            }

            GenerationPlan stubPlan = BuildStubPlan(request, scoped, business);
            businessBundle = await _contextIntelligence
                .AssembleFromJobContextAsync(business, stubPlan, requester, cancellationToken)
                .ConfigureAwait(false);
            if (businessBundle is null || !businessBundle.Included)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
            }
        }
        else
        {
            string? consentFailure = await _authorization
                .ValidateTransmissionConsentAsync(
                    job,
                    includeBusinessKnowledge: false,
                    includeBrief: PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job),
                    cancellationToken)
                .ConfigureAwait(false);
            if (consentFailure is not null)
            {
                return Fail(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    BusinessDiscoveryFailureCodes.UserMessage(consentFailure));
            }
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

        string schema;
        try
        {
            schema = PagePlanJsonSchemaBuilder.Build();
        }
        catch (InvalidOperationException ex)
        {
            return Fail(GenerationJobFailureKinds.ProviderConfiguration, Truncate(ex.Message, 512));
        }

        string instructions = PagePlanPromptTemplates.BuildInstructions(
            request,
            scoped,
            businessBundle?.Included == true);
        IReadOnlyList<AiUntrustedSegment> segments = PagePlanPromptTemplates.BuildUntrustedSegments(
            request,
            catalogueJson,
            businessBundle);

        string? lastFailure = null;
        int totalInputTokens = 0;
        int totalOutputTokens = 0;
        bool usageEstimated = true;
        HashSet<string> seenInvalidSchemas = new(StringComparer.Ordinal);

        for (int attempt = 1; attempt <= MaxValidationAttempts; attempt++)
        {
            if (job.CancelRequestedUtc is not null)
                return FailWithUsage(GenerationJobFailureKinds.Cancelled, "Cancel observed during page planning.",
                    totalInputTokens, totalOutputTokens, usageEstimated);

            if (!await CanBrowseAndUpdateAsync(requester, authority, cancellationToken).ConfigureAwait(false))
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.PermissionLost,
                    "Browse/Update permission was revoked during page planning.",
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            // Reload the live authorized scoped catalogue before every provider attempt.
            ScopedComponentIntelligenceCatalogue liveScoped;
            try
            {
                liveScoped = await ReloadScopedCatalogueAsync(requester, request, job, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (ComponentIntelligenceForbiddenException ex)
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.PermissionLost,
                    Truncate(ex.Message, 512),
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }
            catch (ComponentIntelligenceValidationException ex)
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.ValidationFailed,
                    Truncate(ex.Message, 512),
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            string? liveFingerprintFailure = CompareLiveFingerprints(
                request,
                job,
                envelope,
                liveScoped,
                out string liveCatalogueJson,
                out string liveCatalogueFingerprint);
            if (liveFingerprintFailure is not null)
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.SchemaChanged,
                    liveFingerprintFailure,
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            scoped = liveScoped;
            catalogueJson = liveCatalogueJson;
            catalogueFingerprint = liveCatalogueFingerprint;
            instructions = PagePlanPromptTemplates.BuildInstructions(
                request,
                scoped,
                businessBundle?.Included == true);
            segments = PagePlanPromptTemplates.BuildUntrustedSegments(
                request,
                catalogueJson,
                businessBundle);

            if (business is not null)
            {
                string? authFailure = await _authorization
                    .ValidateContextIntelligenceExecutionAsync(job, business, requester, cancellationToken)
                    .ConfigureAwait(false);
                if (authFailure is not null)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(authFailure),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }

                string? editorialConsent = await _authorization
                    .ValidateTransmissionConsentAsync(
                        job,
                        includeBusinessKnowledge: false,
                        includeBrief: PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (editorialConsent is not null)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(editorialConsent),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }

                if (!await ContextIntelligenceFreshness
                        .IsFreshAsync(business, _profiles, _knowledge, _contentReader, cancellationToken)
                        .ConfigureAwait(false))
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }
            }
            else
            {
                // Non-BI plans still require transmission consent for briefs / mapped text categories.
                string? consentFailure = await _authorization
                    .ValidateTransmissionConsentAsync(
                        job,
                        includeBusinessKnowledge: false,
                        includeBrief: PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (consentFailure is not null)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(consentFailure),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }
            }

            // Resolve current connection identity and credentials before every provider attempt.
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
                _logger.LogWarning(ex, "Failed to resolve AI connection for page-plan job {JobId} attempt {Attempt}.", job.Id, attempt);
                return FailWithUsage(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    AiErrorSanitizer.Sanitize(ex.Message),
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            // Compare the configuration of the actual resolved connection, not a separate
            // earlier store read. Credential refresh is allowed; changed destinations/models/settings are not.
            if (!PagePlanConnectionFence.Matches(envelope.OutboundConnectionFingerprint, connection)
                || !string.Equals(job.ProviderId, connection.ProviderId, StringComparison.Ordinal)
                || !string.Equals(job.ModelId ?? string.Empty, connection.ModelId ?? string.Empty, StringComparison.Ordinal))
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.BlockedByPolicy,
                    "The confirmed AI connection configuration changed. Request a new page plan.",
                    totalInputTokens, totalOutputTokens, usageEstimated);
            }

            AiStructuredGenerationResult providerResult;
            try
            {
                providerResult = await StructuredGenerationCall.InvokeAsync(
                        structured,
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
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (AiProviderException ex) when (!ex.Error.Retryable)
            {
                _logger.LogWarning(
                    ex,
                    "Non-retryable provider failure for page-plan job {JobId} attempt {Attempt} kind={Kind}.",
                    job.Id,
                    attempt,
                    ex.Error.Kind);
                string kind = ex.Error.Kind is AiProviderErrorKind.Configuration or AiProviderErrorKind.InvalidRequest
                    ? GenerationJobFailureKinds.ProviderConfiguration
                    : GenerationJobFailureKinds.ExecutorFailed;
                return FailWithUsage(
                    kind,
                    Truncate(AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage), 512),
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }
            catch (AiProviderException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Retryable provider failure for page-plan job {JobId} attempt {Attempt}.",
                    job.Id,
                    attempt);
                lastFailure = Truncate(AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage), 512);
                if (attempt >= MaxValidationAttempts)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.ExecutorFailed,
                        lastFailure,
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }

                continue;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Provider call failed for page-plan job {JobId} attempt {Attempt}.", job.Id, attempt);
                lastFailure = "Provider call failed for page planning.";
                if (attempt >= MaxValidationAttempts)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.ExecutorFailed,
                        lastFailure,
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }

                continue;
            }

            totalInputTokens += providerResult.Usage.InputTokens ?? 0;
            totalOutputTokens += providerResult.Usage.OutputTokens ?? 0;
            usageEstimated = usageEstimated && providerResult.Usage.Estimated;

            string outputFingerprint = Convert.ToHexString(
                    System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(providerResult.OutputJson ?? string.Empty)))
                .ToLowerInvariant();
            if (!seenInvalidSchemas.Add(outputFingerprint) && attempt > 1)
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.ProviderConfiguration,
                    "AI returned the same unusable plan twice. Try again, or describe the page in other words.",
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            PagePlanValidationResult validation = PagePlanValidator.ValidateProviderOutput(
                providerResult.OutputJson ?? string.Empty,
                request,
                scoped);

            if (!validation.Accepted || validation.Plan is null)
            {
                lastFailure = validation.Errors.Count > 0
                    ? string.Join(' ', validation.Errors.Take(3))
                    : "Page plan failed deterministic validation.";
                if (!validation.Retryable || attempt >= MaxValidationAttempts)
                {
                    return FailWithUsage(
                        validation.Retryable
                            ? GenerationJobFailureKinds.ValidationFailed
                            : GenerationJobFailureKinds.ProviderConfiguration,
                        Truncate(lastFailure, 512),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }

                continue;
            }

            // Reload live catalogue again immediately before proposal persistence.
            ScopedComponentIntelligenceCatalogue persistScoped;
            try
            {
                persistScoped = await ReloadScopedCatalogueAsync(requester, request, job, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (ComponentIntelligenceForbiddenException ex)
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.PermissionLost,
                    Truncate(ex.Message, 512),
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }
            catch (ComponentIntelligenceValidationException ex)
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.ValidationFailed,
                    Truncate(ex.Message, 512),
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            string? persistFingerprintFailure = CompareLiveFingerprints(
                request,
                job,
                envelope,
                persistScoped,
                out _,
                out _);
            if (persistFingerprintFailure is not null)
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.SchemaChanged,
                    persistFingerprintFailure,
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            scoped = persistScoped;

            // Freshness + auth gate immediately before proposal persistence.
            if (business is not null)
            {
                string? authBeforePersist = await _authorization
                    .ValidateContextIntelligenceExecutionAsync(job, business, requester, cancellationToken)
                    .ConfigureAwait(false);
                if (authBeforePersist is not null)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(authBeforePersist),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }

                string? editorialBeforePersist = await _authorization
                    .ValidateTransmissionConsentAsync(
                        job,
                        includeBusinessKnowledge: false,
                        includeBrief: PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (editorialBeforePersist is not null)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(editorialBeforePersist),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }

                if (!await ContextIntelligenceFreshness
                        .IsFreshAsync(business, _profiles, _knowledge, _contentReader, cancellationToken)
                        .ConfigureAwait(false))
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }
            }
            else
            {
                string? consentBeforePersist = await _authorization
                    .ValidateTransmissionConsentAsync(
                        job,
                        includeBusinessKnowledge: false,
                        includeBrief: PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (consentBeforePersist is not null)
                {
                    return FailWithUsage(
                        GenerationJobFailureKinds.BlockedByPolicy,
                        BusinessDiscoveryFailureCodes.UserMessage(consentBeforePersist),
                        totalInputTokens,
                        totalOutputTokens,
                        usageEstimated);
                }
            }

            if (!await CanBrowseAndUpdateAsync(requester, authority, cancellationToken).ConfigureAwait(false))
            {
                return FailWithUsage(
                    GenerationJobFailureKinds.PermissionLost,
                    "Browse/Update permission was revoked before proposal persistence.",
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            DateTime now = DateTime.UtcNow;
            Guid proposalId = Guid.NewGuid();
            string planJson = JsonSerializer.Serialize(validation.Plan, JsonOptions);
            // Persist the same non-null model identity for the proposal and usage record.
            string effectiveModelId = string.IsNullOrWhiteSpace(providerResult.ModelUsed)
                ? job.ModelId ?? string.Empty
                : providerResult.ModelUsed;
            var proposal = new ProposalDto
            {
                Id = proposalId,
                JobId = job.Id,
                State = ProposalStates.ReadyForReview,
                Revision = 1,
                SiteRootKey = job.SiteRootKey,
                ContentKey = authority,
                Culture = job.Culture,
                Segment = job.Segment,
                ContentVersionId = job.ContentVersionId,
                ContentUpdateUtc = job.ContentUpdateUtc,
                SchemaFingerprint = scoped.SchemaFingerprint,
                MappingRevision = job.MappingRevision,
                PromptTemplateVersion = PagePlanPromptTemplates.Version,
                ProviderId = job.ProviderId,
                ModelId = effectiveModelId,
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
            job.ActualTokens = totalInputTokens + totalOutputTokens;
            job.UsageEstimated = usageEstimated;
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
                ModelId = effectiveModelId,
                InputTokens = totalInputTokens,
                OutputTokens = totalOutputTokens,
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
                Detail =
                    $"pagePlanProposal={proposalId:N};sections={validation.Plan.Sections.Count};executable={validation.Plan.ExecutableComposition};attempts={attempt}",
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
                return FailWithUsage(
                    GenerationJobFailureKinds.WorkerShutdown,
                    "Lease lost before page-plan proposal persistence.",
                    totalInputTokens,
                    totalOutputTokens,
                    usageEstimated);
            }

            return new GenerationJobExecutionResult
            {
                Succeeded = true,
                ProposalId = proposalId,
                AlreadyCompleted = true,
                InputTokens = totalInputTokens,
                OutputTokens = totalOutputTokens,
                UsageEstimated = usageEstimated,
            };
        }

        return FailWithUsage(
            GenerationJobFailureKinds.ValidationFailed,
            Truncate(lastFailure ?? "Page plan validation exhausted retries.", 512),
            totalInputTokens,
            totalOutputTokens,
            usageEstimated);
    }

    /// <summary>Legacy helper retained for callers that still deserialize bare submit requests.</summary>
    internal static PagePlanSubmitRequest? DeserializeRequest(string? jobContextJson) =>
        PagePlanJobContextJson.Deserialize(jobContextJson)?.Request;

    private async Task<bool> CanBrowseAndUpdateAsync(IUser user, Guid contentKey, CancellationToken cancellationToken)
    {
        if (!await _access.CanBrowseAsync(user, contentKey, cancellationToken).ConfigureAwait(false))
            return false;
        return await _access.CanUpdateAsync(user, contentKey, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ScopedComponentIntelligenceCatalogue> ReloadScopedCatalogueAsync(
        IUser requester,
        PagePlanSubmitRequest request,
        GenerationJobDto job,
        CancellationToken cancellationToken) =>
        await _components.GetScopedCatalogueAsync(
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

    /// <summary>
    /// Compares live schema + planning-catalogue fingerprints against the frozen job context.
    /// Always rebuilds the catalogue from the freshly loaded scoped catalogue.
    /// </summary>
    internal static string? CompareLiveFingerprints(
        PagePlanSubmitRequest request,
        GenerationJobDto job,
        PagePlanJobContext envelope,
        ScopedComponentIntelligenceCatalogue liveScoped,
        out string catalogueJson,
        out string catalogueFingerprint)
    {
        (catalogueJson, catalogueFingerprint) = PagePlanPlanningCatalogue.Build(liveScoped, request);

        if (!string.IsNullOrWhiteSpace(request.SchemaFingerprint)
            && !string.Equals(request.SchemaFingerprint, liveScoped.SchemaFingerprint, StringComparison.Ordinal))
        {
            return "Schema fingerprint changed against the live authorized catalogue.";
        }

        if (!string.IsNullOrWhiteSpace(job.SchemaFingerprint)
            && !string.Equals(job.SchemaFingerprint, liveScoped.SchemaFingerprint, StringComparison.Ordinal))
        {
            return "Stored schema fingerprint no longer matches the live schema.";
        }

        if (!string.IsNullOrWhiteSpace(envelope.PlanningCatalogueFingerprint)
            && !string.Equals(envelope.PlanningCatalogueFingerprint, catalogueFingerprint, StringComparison.Ordinal))
        {
            return "The blocks or their settings changed since this was requested. Create the plan again.";
        }

        return null;
    }

    internal static GenerationPlan BuildStubPlan(
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped,
        ContextIntelligenceJobContext business) =>
        new()
        {
            ContentKey = request.ExistingDocumentKey ?? request.ParentDocumentKey ?? Guid.Empty,
            ContentTypeKey = business.ContentTypeKey != Guid.Empty
                ? business.ContentTypeKey
                : request.TargetDocumentTypeKey,
            ContentTypeAlias = string.Empty,
            Culture = request.Culture?.Trim() ?? scoped.Culture,
            ContentVersionId = string.Empty,
            SchemaFingerprint = string.IsNullOrWhiteSpace(business.SchemaFingerprint)
                ? scoped.SchemaFingerprint
                : business.SchemaFingerprint,
            MappingRevision = business.MappingRevision,
            Items = [],
            Unsupported = [],
        };

    private static GenerationJobExecutionResult Fail(string kind, string message) =>
        new()
        {
            Succeeded = false,
            FailureKind = kind,
            FailureMessageScrubbed = message,
            ProposalId = Guid.Empty,
        };

    private static GenerationJobExecutionResult FailWithUsage(
        string kind,
        string message,
        int inputTokens,
        int outputTokens,
        bool usageEstimated) =>
        new()
        {
            Succeeded = false,
            FailureKind = kind,
            FailureMessageScrubbed = message,
            ProposalId = Guid.Empty,
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            UsageEstimated = usageEstimated,
        };

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
