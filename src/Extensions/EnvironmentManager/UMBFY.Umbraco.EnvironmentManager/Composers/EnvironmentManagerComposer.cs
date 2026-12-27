using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.HubConfiguration;
using UMBFY.Umbraco.EnvironmentManager.HubDiagnostics;
using UMBFY.Umbraco.EnvironmentManager.HubRegistration;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Remote;
using UMBFY.Umbraco.EnvironmentManager.Safety;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Services;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.EnvironmentManager.Mutations;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.EnvironmentManager.Composers;

public sealed class EnvironmentManagerComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<EnvironmentManagerOptions>()
            .Bind(builder.Config.GetSection(EnvironmentManagerOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<EnvironmentManagerOptions>, EnvironmentManagerOptionsValidator>();

        // Backoffice-owned settings layer. Precedence: configuration > database > package default,
        // and a save invalidates the options monitor so changes apply without an app restart.
        builder.Services.AddSingleton<EnvironmentManagerConfiguredKeys>();
        builder.Services.AddSingleton<LocalSettingsOverlay>();
        builder.Services.AddSingleton<IConfigureOptions<EnvironmentManagerOptions>, LocalSettingsOptionsConfigurer>();
        builder.Services.AddSingleton<IOptionsChangeTokenSource<EnvironmentManagerOptions>, LocalSettingsChangeTokenSource>();
        builder.Services.AddSingleton<ILocalSettingsStore, NPocoLocalSettingsStore>();
        builder.Services.AddSingleton<ILocalSettingsService, LocalSettingsService>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<EnvironmentManagerOptions>>();
        builder.Services.AddSingleton<IConfigureOptions<EnvironmentManagerOptions>, EnvironmentManagerOptionsOverrideConfigurer>();

        builder.Services.AddSingleton<IEnvironmentManagerModule, EnvironmentManagerModule>();
        builder.Services.AddUmbfyPackage<EnvironmentManagerUmbfyPackage>();
        builder.Services.AddUmbfyPackageConfigurationProvider<EnvironmentManagerConfigurationProvider>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<EnvironmentManagerDiagnosticsProvider>();

        builder.Services.AddSingleton<IEnvironmentRegistry, NPocoEnvironmentRegistry>();
        builder.Services.AddSingleton<IEnvironmentCredentialStore, DataProtectionCredentialStore>();
        builder.Services.AddSingleton<ICredentialAuditStore, NPocoCredentialAuditStore>();
        builder.Services.AddSingleton<IPromotionRouteStore, NPocoPromotionRouteStore>();
        builder.Services.AddSingleton<ISetupStateStore, NPocoSetupStateStore>();
        builder.Services.AddSingleton<IComparisonStore, NPocoComparisonStore>();
        builder.Services.AddSingleton<IDriftStore, NPocoDriftStore>();
        builder.Services.AddSingleton<IDependencyStore, NPocoDependencyStore>();
        builder.Services.AddSingleton<IImpactStore, NPocoImpactStore>();
        builder.Services.AddSingleton<IPromotionPlanStore, NPocoPromotionPlanStore>();
        builder.Services.AddSingleton<IApprovalRequestStore, NPocoApprovalRequestStore>();
        builder.Services.AddSingleton<IDeploymentStore, NPocoDeploymentStore>();
        builder.Services.AddSingleton<IClusterNodeStore, NPocoClusterNodeStore>();
        builder.Services.AddSingleton<ILocalNodeIdentity, LocalNodeIdentity>();
        builder.Services.AddSingleton<IDistributedExecutionCoordinator, DistributedExecutionCoordinator>();
        builder.Services.AddSingleton<IEnvironmentClusterProvider, LocalUmbracoClusterProvider>();
        builder.Services.AddSingleton<IVerificationStore, NPocoVerificationStore>();
        builder.Services.AddSingleton<IRecoveryAssessmentStore, NPocoRecoveryAssessmentStore>();
        builder.Services.AddSingleton<IRecoveryPlanStore, NPocoRecoveryPlanStore>();
        builder.Services.AddSingleton<IRecoveryExecutionStore, NPocoRecoveryExecutionStore>();
        builder.Services.AddSingleton<IRecoveryApprovalStore, NPocoRecoveryApprovalStore>();
        builder.Services.AddSingleton<ISnapshotStore, NPocoSnapshotStore>();
        builder.Services.AddSingleton<EnvironmentCapabilityCatalog>();
        builder.Services.AddSingleton<IEnvironmentCapabilityCatalog>(sp => sp.GetRequiredService<EnvironmentCapabilityCatalog>());
        // Generic remote mutation remains denied. Approved remote plans use the narrow mutation/step contract.
        builder.Services.AddSingleton<IRemoteMutationGateway, DenyRemoteMutationGateway>();
        builder.Services.AddSingleton<IRemoteMutationStepClient, HttpRemoteMutationStepClient>();
        builder.Services.AddSingleton<ISchemaMutationAdapter, LocalUmbracoSchemaMutationAdapter>();
        builder.Services.AddSingleton<TargetStepApplier>();
        builder.Services.AddSingleton<LocalSchemaMutations>();
        builder.Services.AddSingleton<LocalContentMutations>();
        builder.Services.AddSingleton<ContentSnapshotReader>();
        builder.Services.AddSingleton<ContentFileStore>();
        builder.Services.AddSingleton<ContentScopeAccess>();
        builder.Services.AddSingleton<IContentFileTransfer, ContentFileTransfer>();
        builder.Services.AddSingleton<RemoteEndpointValidator>();
        builder.Services.AddSingleton<ISensitiveConfigurationFilter, SensitiveConfigurationFilter>();
        builder.Services.AddSingleton<SnapshotIntegrityValidator>();
        builder.Services.AddSingleton<EnvironmentRegistryService>();
        builder.Services.AddSingleton<EnvironmentConnectionService>();
        builder.Services.AddSingleton<IEnvironmentProbe>(sp => sp.GetRequiredService<EnvironmentConnectionService>());
        builder.Services.AddSingleton<IEnvironmentDeployService, EnvironmentDeployService>();
        builder.Services.AddSingleton<LocalEnvironmentHealthService>();
        builder.Services.AddSingleton<SnapshotComparisonEngine>();
        builder.Services.AddSingleton<IEnvironmentComparisonService, EnvironmentComparisonService>();
        builder.Services.AddSingleton<IDriftSeverityEvaluator, RuleBasedDriftSeverityEvaluator>();
        builder.Services.AddSingleton<DriftEvaluator>();
        builder.Services.AddSingleton<IEnvironmentDriftService, EnvironmentDriftService>();
        builder.Services.AddSingleton<IDependencyExtractor, DocumentTypeDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, ElementTypeDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, CompositionDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, DataTypeDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, TemplateDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, DictionaryDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, LanguageDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, DomainDependencyExtractor>();
        builder.Services.AddSingleton<IDependencyExtractor, ContentDependencyExtractor>();
        builder.Services.AddSingleton<DependencyAnalysisEngine>();
        builder.Services.AddSingleton<IEnvironmentDependencyService, EnvironmentDependencyService>();
        builder.Services.AddSingleton<IImpactRule, ChangeNatureRiskRule>();
        builder.Services.AddSingleton<IImpactRule, DestructiveFieldRiskRule>();
        builder.Services.AddSingleton<IImpactRule, BlastRadiusRiskRule>();
        builder.Services.AddSingleton<IImpactRule, MissingRequiredDependencyRiskRule>();
        builder.Services.AddSingleton<IImpactRule, DependencyResolutionRiskRule>();
        builder.Services.AddSingleton<IImpactRule, DriftContextRiskRule>();
        builder.Services.AddSingleton<ImpactAnalysisEngine>();
        builder.Services.AddSingleton<IEnvironmentImpactService, EnvironmentImpactService>();
        builder.Services.AddSingleton<PromotionPlanEngine>();
        builder.Services.AddSingleton<IEnvironmentPromotionPlanService, EnvironmentPromotionPlanService>();
        // Built from configuration rather than taking the evaluator's default. Nothing used to supply
        // a policy, so the default stood and its "you may not approve your own plan" rule could not be
        // changed — which left a single-operator site unable to approve anything it requested.
        builder.Services.AddSingleton(sp =>
        {
            IOptionsMonitor<EnvironmentManagerOptions> options =
                sp.GetRequiredService<IOptionsMonitor<EnvironmentManagerOptions>>();
            return new ApprovalPolicyEvaluator(() => options.CurrentValue.Approval.ToPolicy());
        });
        builder.Services.AddSingleton<IDeploymentRuleResolver, DeploymentRuleResolver>();
        builder.Services.AddSingleton<ApprovalRequestFactory>();
        builder.Services.AddSingleton<GovernanceEvaluator>();
        builder.Services.AddSingleton<IEnvironmentApprovalService, EnvironmentApprovalService>();
        builder.Services.AddSingleton<ExecutionPolicy>(_ => ExecutionPolicy.Default);
        builder.Services.AddSingleton<ExecutionRevalidator>();
        builder.Services.AddSingleton<DeploymentFactory>();
        builder.Services.AddSingleton<IPromotionExecutionGate, PromotionExecutionGate>();
        builder.Services.AddSingleton<IEnvironmentPromotionExecutionService, EnvironmentPromotionExecutionService>();
        builder.Services.AddSingleton<DeploymentVerificationEngine>();
        builder.Services.AddSingleton<IPromotionVerificationGate, PromotionVerificationGate>();
        builder.Services.AddSingleton<IEnvironmentDeploymentVerificationService, EnvironmentDeploymentVerificationService>();
        builder.Services.AddSingleton<RecoveryAssessmentEngine>();
        builder.Services.AddSingleton<RecoveryPlanEngine>();
        builder.Services.AddSingleton<RecoveryVerificationEngine>();
        builder.Services.AddSingleton<IPromotionRecoveryGate, PromotionRecoveryGate>();
        builder.Services.AddSingleton<IEnvironmentRecoveryService, EnvironmentRecoveryService>();
        builder.Services.AddSingleton<IPromotionRouteService, PromotionRouteService>();
        builder.Services.AddSingleton<ISetupStateService, SetupStateService>();
        builder.Services.AddSingleton<ICredentialAdministrationService, CredentialAdministrationService>();
        builder.Services.AddSingleton<InboundAccessResolver>();
        builder.Services.AddSingleton<IEnvironmentDashboardService, EnvironmentDashboardService>();
        builder.Services.AddSingleton<IEnvironmentDiagnosticsService, EnvironmentDiagnosticsService>();
        builder.Services.AddSingleton<IEnvironmentBootstrapService, EnvironmentBootstrapService>();
        builder.Services.AddSingleton<IEnvironmentPairingService, EnvironmentPairingService>();
        builder.Services.AddSingleton<IEnvironmentReadinessService, EnvironmentReadinessService>();

        // ENV-14 commercial licensing (shared SDK + signed offline licenses). Hub context preferred.
        builder.Services.TryAddSingleton<IUmbfyLicenseContext, FallbackUmbfyLicenseContext>();
        builder.Services.AddSingleton<IEnvironmentManagerLicenseStore, FileEnvironmentManagerLicenseStore>();
        builder.Services.AddSingleton<ISignedLicenseValidator>(sp =>
        {
            EnvironmentManagerOptions options =
                sp.GetRequiredService<IOptionsMonitor<EnvironmentManagerOptions>>().CurrentValue;
            var includeTestKey = EnvironmentManagerTrustedKeys.ShouldTrustTestKey(
                sp.GetRequiredService<IHostEnvironment>(),
                options.TrustTestLicenseKey);

            IReadOnlyList<TrustedPublicKey> trusted =
                EnvironmentManagerTrustedKeys.Load(includeTestKey, options.LicenseSigningKeys);

            // An empty trust set means no licence can ever verify. Say so: the failure is
            // otherwise indistinguishable from a customer mistyping their licence.
            if (trusted.Count == 0)
            {
                sp.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(typeof(EnvironmentManagerTrustedKeys))
                    .LogError("{Message}", EnvironmentManagerTrustedKeys.DescribeEmpty(includeTestKey));
            }

            return new RsaSignedLicenseValidator(trusted);
        });
        builder.Services.AddSingleton<EnvironmentManagerDevelopmentHost>();
        builder.Services.AddSingleton<EnvironmentManagerEntitlementService>();
        builder.Services.AddSingleton<IUmbfyEntitlementService>(sp => sp.GetRequiredService<EnvironmentManagerEntitlementService>());
        builder.Services.AddSingleton<IEnvironmentManagerTargetEntitlements, EnvironmentManagerTargetEntitlements>();
        builder.Services.AddSingleton<IEnvironmentManagerLicenseService, EnvironmentManagerLicenseService>();

        builder.Services.AddTransient<SameHostRedirectHandler>();
        builder.Services.AddSingleton<IRemoteEnvironmentClient, HttpRemoteEnvironmentClient>();

        builder.Services.AddSingleton<ISnapshotCollector, DocumentTypeSnapshotCollector>();
        builder.Services.AddSingleton<ISnapshotCollector, ElementTypeSnapshotCollector>();
        builder.Services.AddSingleton<ISnapshotCollector, DataTypeSnapshotCollector>();
        builder.Services.AddSingleton<ISnapshotCollector, TemplateSnapshotCollector>();
        builder.Services.AddSingleton<ISnapshotCollector, DictionarySnapshotCollector>();
        builder.Services.AddSingleton<ISnapshotCollector, LanguageSnapshotCollector>();
        builder.Services.AddSingleton<ISnapshotCollector, DomainSnapshotCollector>();
        builder.Services.AddSingleton<ISnapshotCaptureService, SnapshotCaptureService>();
        builder.Services.AddSingleton<IEnvironmentManagerLiveValidationService, EnvironmentManagerLiveValidationService>();

        // A section manifest declares the section; a user only sees it once their group is allowed it.
        // Without this the section is registered and served but invisible to everyone, including the administrator.
        builder.AddNotificationAsyncHandler<
            UmbracoApplicationStartedNotification,
            EnvironmentManagerSectionAccessHandler>();

        // The local environment has no endpoint to probe, so without this its Umbraco version and
        // last-checked time render as "—" on every screen that lists environments.
        builder.AddNotificationAsyncHandler<
            UmbracoApplicationStartedNotification,
            LocalEnvironmentDescriptionHandler>();

        builder.Services
            .AddHttpClient(HttpRemoteEnvironmentClient.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                // Do not disable TLS validation. Development certificates rely on the normal trust store.
                CheckCertificateRevocationList = false,
            })
            .AddHttpMessageHandler<SameHostRedirectHandler>();
    }
}
