using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.Ai.OAuth;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Rules;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.HubDiagnostics;
using UMBFY.Umbraco.ContentStudio.HubRegistration;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Requests;
using UMBFY.Umbraco.ContentStudio.Translation;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Pictures;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.Shared.DependencyInjection;
using UMBFY.Umbraco.Internal.Persistence;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.ContentStudio.Composers;

public sealed class ContentStudioComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Protect ordinary Umbraco saves on SQLite as well as Content Studio's own writer scopes.
        SqliteWriterFirstRelations.Register(builder.Services);

        builder.Services.TryAddSingleton<IContentStudioModule, ContentStudioModule>();
        builder.Services.AddUmbfyPackage<ContentStudioUmbfyPackage>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<ContentStudioDiagnosticsProvider>();

        // Dedicated backoffice section (M3.10.1): grant Administrators once so the Studio shell is visible.
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentStudioSectionAccessHandler>();

        builder.Services.TryAddSingleton<PropertyEditorCapabilityClassifier>();
        builder.Services.TryAddSingleton<BlockEditorIntrospector>();
        builder.Services.TryAddSingleton<SchemaSnapshotCache>();
        builder.Services.TryAddSingleton<ISchemaDiscoveryService, SchemaDiscoveryService>();
        builder.Services.TryAddSingleton<ComponentIntelligenceCatalogueCache>();
        builder.Services.TryAddSingleton<IBlockSettingsStore, NPocoBlockSettingsStore>();
        builder.Services.TryAddSingleton<IComponentIntelligenceService, ComponentIntelligenceService>();
        builder.Services.TryAddSingleton<IBlockSettingsService, BlockSettingsService>();
        builder.Services.TryAddSingleton<IContentStudioAccessService, ContentStudioAccessService>();
        builder.Services.TryAddSingleton<ContentPublicationState>();
        builder.Services.TryAddSingleton<IContentInventoryService, ContentInventoryService>();

        // PackageMigrationPlan subclasses are discovered by Umbraco conventionally (same as MediaOrder).
        builder.Services.TryAddSingleton<ISemanticMappingStore, NPocoSemanticMappingStore>();
        builder.Services.TryAddSingleton<SemanticPropertyResolver>(sp =>
            new SemanticPropertyResolver(sp.GetRequiredService<ISemanticMappingStore>()));
        builder.Services.TryAddSingleton<ISemanticMappingService, SemanticMappingService>();

        builder.Services.TryAddSingleton<ContentHealthRuleCatalog>();
        builder.Services.TryAddSingleton<IContentHealthAssessmentService, ContentHealthAssessmentService>();

        // AI provider discovery (optional packages). No credentials or outbound calls here.
        builder.Services.TryAddSingleton<IContentStudioAiProviderRegistry, ContentStudioAiProviderRegistry>();

        // AI connections (M3.2.2B): encrypted credentials, consent, connection audit and the guarded egress client.
        // Options bind lazily from UMBFY:ContentStudio:Ai; nothing here contacts a provider.
        builder.Services.AddOptions<ContentStudioAiOptions>().BindConfiguration(ContentStudioAiOptions.SectionName);
        builder.Services.TryAddSingleton<IAiConnectionStore, NPocoAiConnectionStore>();
        builder.Services.TryAddSingleton<IAiRoutingStore, NPocoAiRoutingStore>();
        builder.Services.TryAddSingleton<IAiRoutingService, AiRoutingService>();
        builder.Services.TryAddSingleton<IAiCredentialProtector, DataProtectionAiCredentialProtector>();
        builder.Services.TryAddSingleton<IAiKeyRingHealthService, AiKeyRingHealthService>();
        builder.Services.TryAddSingleton<IAiTransmissionConsentService, AiTransmissionConsentService>();
        builder.Services.TryAddSingleton<IAiConnectionService, AiConnectionService>();
        builder.Services.TryAddSingleton<IAiConnectionAuditService, AiConnectionAuditService>();
        builder.Services.TryAddSingleton<IAiOidcConfigurationManager, AiOidcConfigurationManager>();
        builder.Services.TryAddSingleton<IAiOidcTokenValidator, AiOidcTokenValidator>();
        builder.Services.TryAddSingleton<AiOAuthRegistrationResolver>();
        builder.Services.TryAddSingleton<IAiOAuthTokenClient, AiOAuthFormTokenClient>();
        builder.Services.TryAddSingleton<IAiOAuthAuthorizationService, AiOAuthAuthorizationService>();
        builder.Services.AddContentStudioAiEgress();

        // Durable generation jobs (M3.3) + schema-driven generation / proposals (M3.4) + draft apply/revert (M3.6).
        // No concrete OpenAI package reference; no production fake executor; never publish/schedule/unpublish.
        builder.Services.AddOptions<ContentStudioAiJobsOptions>().BindConfiguration(ContentStudioAiJobsOptions.SectionName);
        builder.Services.AddHttpContextAccessor();
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<IPlanUseStore, NPocoPlanUseStore>();
        builder.Services.TryAddSingleton<IContentStudioPlan, ContentStudioPlan>();
        builder.Services.AddHostedService<PlanUseSettler>();
        builder.Services.TryAddSingleton<NPocoGenerationJobStore>();
        // The only way to store a job, so no kind of AI work can skip the plan.
        builder.Services.TryAddSingleton<IGenerationJobStore>(s =>
            new PlanCheckedJobStore(s.GetRequiredService<NPocoGenerationJobStore>(), s.GetRequiredService<IContentStudioPlan>()));
        builder.Services.TryAddSingleton<IGenerationJobService, GenerationJobService>();
        builder.Services.TryAddSingleton<IProposalStore, NPocoProposalStore>();
        builder.Services.TryAddSingleton<IBusinessAwareProposalAuthorization, BusinessAwareProposalAuthorization>();
        builder.Services.TryAddSingleton<IProposalService, ProposalService>();
        builder.Services.TryAddSingleton<IApplyStore, NPocoApplyStore>();
        builder.Services.TryAddSingleton<IContentStudioDraftWriter, UmbracoContentStudioDraftWriter>();
        builder.Services.TryAddSingleton<IProposalApplyService, ProposalApplyService>();
        builder.Services.TryAddSingleton<IProposalRevertService, ProposalRevertService>();
        builder.Services.TryAddSingleton<IGenerationExclusionPolicy, NullGenerationExclusionPolicy>();
        builder.Services.TryAddSingleton<IGenerationContentReader, UmbracoGenerationContentReader>();
        builder.Services.TryAddSingleton<IGenerationPlanBuilder, GenerationPlanBuilder>();
        builder.Services.TryAddSingleton<IGenerationContextAssembler, GenerationContextAssembler>();
        builder.Services.TryAddSingleton<IContextIntelligenceAssembler, ContextIntelligenceAssembler>();
        builder.Services.TryAddSingleton<IGenerationWorkspaceService, GenerationWorkspaceService>();
        builder.Services.TryAddSingleton<SchemaDrivenGenerationJobExecutor>();
        builder.Services.TryAddSingleton<BusinessDiscoveryJobExecutor>();
        builder.Services.TryAddSingleton<PagePlanningJobExecutor>();
        builder.Services.TryAddSingleton<IPagePlanningService, PagePlanningService>();
        builder.Services.TryAddSingleton<PageContentExecutionGate>();
        builder.Services.TryAddSingleton<PageContentJobExecutor>();
        builder.Services.TryAddSingleton<IPictureLibrary, UmbracoPictureLibrary>();
        builder.Services.TryAddSingleton<IPageLinkLibrary, UmbracoPageLinkLibrary>();
        builder.Services.TryAddSingleton<IContentStudioPageCreator, UmbracoContentStudioPageCreator>();
        builder.Services.TryAddSingleton<IPageContentService, PageContentService>();
        builder.Services.TryAddSingleton<ITranslationContent, UmbracoTranslationContent>();
        builder.Services.TryAddSingleton<TranslationSource>();
        builder.Services.TryAddSingleton<PageTextBusinessContext>();
        builder.Services.TryAddSingleton<TranslationJobExecutor>();
        builder.Services.TryAddSingleton<ITranslationService, TranslationService>();
        builder.Services.TryAddSingleton<IContentRequestPages, UmbracoContentRequestPages>();
        builder.Services.TryAddSingleton<IContentRequestService, ContentRequestService>();
        builder.Services.TryAddSingleton<IGeneratedPictureStore, NPocoGeneratedPictureStore>();
        builder.Services.TryAddSingleton<PictureJobExecutor>();
        builder.Services.TryAddSingleton<IGeneratedPictureService, GeneratedPictureService>();
        builder.Services.TryAddSingleton<AiMappingGaps>();
        builder.Services.TryAddSingleton<AiMappingJobExecutor>();
        builder.Services.TryAddSingleton<IAiMappingService, AiMappingService>();
        builder.Services.TryAddSingleton<IGenerationJobExecutor, DispatchingGenerationJobExecutor>();
        builder.Services.AddHostedService<GenerationJobWorker>();

        // Business & brand intelligence (M3.9.1+): profiles, knowledge sources, discovery, generation context (M3.9.5).
        builder.Services.TryAddSingleton<IBusinessProfileStore, NPocoBusinessProfileStore>();
        builder.Services.TryAddSingleton<IBusinessWebsiteRootValidator, UmbracoBusinessWebsiteRootValidator>();
        builder.Services.TryAddSingleton<IBusinessCultureCatalog, UmbracoBusinessCultureCatalog>();
        builder.Services.TryAddSingleton<IBusinessBrandMediaValidator, UmbracoBusinessBrandMediaValidator>();
        builder.Services.TryAddSingleton<IBusinessKnowledgeContentValidator, UmbracoBusinessKnowledgeContentValidator>();
        builder.Services.TryAddSingleton<IBusinessProfileService, BusinessProfileService>();

        // Deterministic website knowledge extraction (M3.9.3): no AI, no crawl, plain-text items only.
        builder.Services.AddOptions<ContentStudioKnowledgeExtractionOptions>()
            .BindConfiguration(ContentStudioKnowledgeExtractionOptions.SectionName);
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgePropertyExtractor, ShortTextKnowledgePropertyExtractor>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgePropertyExtractor, LongTextKnowledgePropertyExtractor>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgePropertyExtractor, RichTextKnowledgePropertyExtractor>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgePropertyExtractor, MultiUrlPickerKnowledgePropertyExtractor>());
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IKnowledgePropertyExtractor, BlockKnowledgePropertyExtractor>());
        builder.Services.TryAddSingleton<IKnowledgePropertyExtractionRouter, KnowledgePropertyExtractionRouter>();
        builder.Services.TryAddSingleton<IKnowledgeExtractionUserResolver, UmbracoKnowledgeExtractionUserResolver>();
        builder.Services.TryAddSingleton<IKnowledgeExtractionStore, NPocoKnowledgeExtractionStore>();
        builder.Services.TryAddSingleton<IKnowledgeExtractionService, KnowledgeExtractionService>();
        builder.Services.AddHostedService<KnowledgeExtractionJobWorker>();

        // AI-assisted business discovery (M3.9.4): separate proposal tables + generation jobs with jobContextJson.
        builder.Services.TryAddSingleton<BusinessDiscoveryAuthorizationGuard>();
        builder.Services.TryAddSingleton<IBusinessDiscoveryProposalStore, NPocoBusinessDiscoveryProposalStore>();
        builder.Services.TryAddSingleton<IBusinessDiscoveryApplyStore, NPocoBusinessDiscoveryApplyStore>();
        builder.Services.TryAddSingleton<IBusinessDiscoveryApplyService, BusinessDiscoveryApplyService>();
        builder.Services.TryAddSingleton<IBusinessDiscoveryService, BusinessDiscoveryService>();
    }
}
