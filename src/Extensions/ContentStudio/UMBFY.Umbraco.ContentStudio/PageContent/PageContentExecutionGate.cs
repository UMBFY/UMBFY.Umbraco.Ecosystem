using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>A guard stopped the job. <see cref="FailureKind"/> is a <see cref="GenerationJobFailureKinds"/> value.</summary>
public sealed class PageContentGateException(string failureKind, string message) : Exception(message)
{
    public string FailureKind { get; } = failureKind;
}

/// <summary>
/// Every check that must hold before content leaves the site, and again before a proposal is stored: permission,
/// unchanged schema, transmission consent and fresh business knowledge. Fails closed.
/// </summary>
public sealed class PageContentExecutionGate
{
    private readonly IComponentIntelligenceService _components;
    private readonly IContentStudioAccessService _access;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IGenerationContentReader _contentReader;
    private readonly IAiConnectionService _connections;

    public PageContentExecutionGate(
        IComponentIntelligenceService components,
        IContentStudioAccessService access,
        BusinessDiscoveryAuthorizationGuard authorization,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IGenerationContentReader contentReader,
        IAiConnectionService connections)
    {
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
    }

    public async Task<ScopedComponentIntelligenceCatalogue> EnsureAllowedAsync(
        GenerationJobDto job,
        PagePlanJobContext envelope,
        IUser requester,
        CancellationToken cancellationToken)
    {
        PagePlanSubmitRequest request = envelope.Request;
        Guid parent = request.ParentDocumentKey ?? Guid.Empty;
        if (parent == Guid.Empty
            || !await _access.CanBrowseAsync(requester, parent, cancellationToken).ConfigureAwait(false)
            || !await _access.CanUpdateAsync(requester, parent, cancellationToken).ConfigureAwait(false))
        {
            throw new PageContentGateException(
                GenerationJobFailureKinds.PermissionLost,
                "Browse/Update permission was revoked for the parent page.");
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
            throw new PageContentGateException(GenerationJobFailureKinds.PermissionLost, ex.Message);
        }
        catch (ComponentIntelligenceValidationException ex)
        {
            throw new PageContentGateException(GenerationJobFailureKinds.ValidationFailed, ex.Message);
        }

        string? changed = PagePlanningJobExecutor.CompareLiveFingerprints(request, job, envelope, scoped, out _, out _);
        if (changed is not null)
            throw new PageContentGateException(GenerationJobFailureKinds.SchemaChanged, changed);

        string? denied = await _authorization
            .ValidateTransmissionConsentAsync(
                job,
                includeBusinessKnowledge: false,
                includeBrief: PagePlanApplyIsolation.RequiresBriefTransmissionCategory(request, job),
                cancellationToken)
            .ConfigureAwait(false);
        if (denied is null && request.IncludeBusinessContext)
        {
            denied = envelope.Business is not { IncludeBusinessContext: true } business
                ? BusinessDiscoveryFailureCodes.KnowledgeStale
                : await _authorization
                    .ValidateContextIntelligenceExecutionAsync(job, business, requester, cancellationToken)
                    .ConfigureAwait(false)
                ?? (await ContextIntelligenceFreshness
                        .IsFreshAsync(business, _profiles, _knowledge, _contentReader, cancellationToken)
                        .ConfigureAwait(false)
                    ? null
                    : BusinessDiscoveryFailureCodes.KnowledgeStale);
        }

        if (denied is not null)
        {
            throw new PageContentGateException(
                GenerationJobFailureKinds.BlockedByPolicy,
                BusinessDiscoveryFailureCodes.UserMessage(denied));
        }

        return scoped;
    }

    /// <summary>Resolves credentials, and refuses a connection that is no longer the one the user confirmed.</summary>
    public async Task<AiResolvedConnection> ResolveConnectionAsync(
        GenerationJobDto job,
        string confirmedConnectionFingerprint,
        CancellationToken cancellationToken)
    {
        bool picture = job.JobType == PagePlanJobTypes.Picture;
        AiResolvedConnection connection;
        try
        {
            connection = await _connections.ResolveForOutboundAsync(
                    job.ProviderConnectionId,
                    AiOutboundPurpose.ContentTransmission,
                    job.SiteRootKey,
                    job.RequestedByPrincipalKey == Guid.Empty ? null : job.RequestedByPrincipalKey,
                    new AiModelUse(job.ModelId, picture),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AiConnectionPolicyException ex)
        {
            throw new PageContentGateException(GenerationJobFailureKinds.BlockedByPolicy, AiErrorSanitizer.Sanitize(ex.Message));
        }

        if (!PagePlanConnectionFence.Matches(GenerationJobRoute.Fingerprint(job, confirmedConnectionFingerprint), connection)
            || !string.Equals(job.ProviderId, connection.ProviderId, StringComparison.Ordinal)
            || !picture && !string.Equals(job.ModelId ?? string.Empty, connection.ModelId ?? string.Empty, StringComparison.Ordinal))
        {
            throw new PageContentGateException(
                GenerationJobFailureKinds.BlockedByPolicy,
                "The confirmed AI connection changed. Start again.");
        }

        return connection;
    }
}
