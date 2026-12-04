using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Rules;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.HubDiagnostics;
using UMBFY.Umbraco.ContentStudio.HubRegistration;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.Shared.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.ContentStudio.Composers;

public sealed class ContentStudioComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IContentStudioModule, ContentStudioModule>();
        builder.Services.AddUmbfyPackage<ContentStudioUmbfyPackage>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<ContentStudioDiagnosticsProvider>();

        builder.Services.TryAddSingleton<PropertyEditorCapabilityClassifier>();
        builder.Services.TryAddSingleton<BlockEditorIntrospector>();
        builder.Services.TryAddSingleton<SchemaSnapshotCache>();
        builder.Services.TryAddSingleton<ISchemaDiscoveryService, SchemaDiscoveryService>();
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
    }
}
