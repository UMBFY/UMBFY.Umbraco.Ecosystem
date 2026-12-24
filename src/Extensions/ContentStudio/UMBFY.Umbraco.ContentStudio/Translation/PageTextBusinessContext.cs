using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Translation;

/// <summary>
/// The brand profile and knowledge for improving a page. Chosen when the work is asked for, and checked again each time
/// before it is sent.
/// </summary>
public sealed class PageTextBusinessContext
{
    private readonly IContextIntelligenceAssembler _assembler;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;
    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IGenerationContentReader _contentReader;

    public PageTextBusinessContext(
        IContextIntelligenceAssembler assembler,
        BusinessDiscoveryAuthorizationGuard authorization,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IGenerationContentReader contentReader)
    {
        _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
    }

    /// <summary>Null when the website has no active profile, or when this person or connection may not use it.</summary>
    internal async Task<ContextIntelligenceJobContext?> FreezeAsync(
        TranslationRequest request, TranslationSnapshot page, IUser user, CancellationToken cancellationToken)
    {
        string objective = GenerationWorkspaceOperations.ToGenerationObjective(request.Improvement!.Operation);
        ContextIntelligenceBundle bundle = await _assembler
            .AssembleAsync(
                new ContextIntelligenceRequest
                {
                    SiteRootKey = request.SiteRootKey,
                    ContentTypeKey = page.Page.Type.Key,
                    Culture = request.SourceCulture,
                    SchemaFingerprint = page.SchemaFingerprint,
                    SemanticMappingFingerprint = BindingFingerprint.ForMappingFence(page.Page.Type.Key, 0),
                    MappingRevision = 0,
                    RequestedRoles = [],
                    GenerationObjective = objective,
                    ProviderConnectionId = request.ProviderConnectionId,
                },
                includeBusinessContext: true,
                user,
                cancellationToken)
            .ConfigureAwait(false);
        if (!bundle.Included)
            return null;

        ContextIntelligenceJobContext context = ContextIntelligenceJobContext.FromBundle(bundle, 0, []);
        string? refused = await _authorization
            .ValidateContextIntelligenceSubmitAsync(
                new GenerationJobSubmitRequest
                {
                    SiteRootKey = request.SiteRootKey,
                    ContentKey = request.ContentKey,
                    Culture = request.SourceCulture,
                    ProviderConnectionId = request.ProviderConnectionId,
                    Brief = request.Improvement.Instructions,
                    IncludeBusinessContext = true,
                    GenerationObjective = objective,
                    SchemaFingerprint = page.SchemaFingerprint,
                },
                context,
                user,
                cancellationToken)
            .ConfigureAwait(false);
        return refused is null ? context : null;
    }

    /// <summary>Refuses when permission, consent or the knowledge itself changed since the work was asked for.</summary>
    internal async Task EnsureAllowedAsync(
        GenerationJobDto job, ContextIntelligenceJobContext context, IUser user, CancellationToken cancellationToken)
    {
        string? refused = await _authorization.ValidateContextIntelligenceExecutionAsync(job, context, user, cancellationToken).ConfigureAwait(false)
            ?? await ContextIntelligenceFreshness.GetStaleReasonAsync(context, _profiles, _knowledge, _contentReader, cancellationToken).ConfigureAwait(false);
        if (refused is not null)
            throw new PageContentGateException(GenerationJobFailureKinds.BlockedByPolicy, BusinessDiscoveryFailureCodes.UserMessage(refused));
    }

    internal async Task<IReadOnlyList<AiUntrustedSegment>> SegmentsAsync(
        GenerationJobDto job, ContextIntelligenceJobContext context, IUser user, CancellationToken cancellationToken)
    {
        await EnsureAllowedAsync(job, context, user, cancellationToken).ConfigureAwait(false);
        ContextIntelligenceBundle? bundle = await _assembler
            .AssembleFromJobContextAsync(
                context,
                new GenerationPlan
                {
                    ContentKey = job.ContentKey,
                    ContentTypeKey = context.ContentTypeKey,
                    ContentTypeAlias = string.Empty,
                    Culture = context.Culture,
                    ContentVersionId = string.Empty,
                    SchemaFingerprint = context.SchemaFingerprint,
                    MappingRevision = context.MappingRevision,
                    Items = [],
                    Unsupported = [],
                },
                user,
                cancellationToken)
            .ConfigureAwait(false);
        return bundle is { Included: true }
            ? PagePlanPromptTemplates.BusinessSegments(bundle)
            : throw new PageContentGateException(
                GenerationJobFailureKinds.BlockedByPolicy,
                BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.KnowledgeStale));
    }
}
