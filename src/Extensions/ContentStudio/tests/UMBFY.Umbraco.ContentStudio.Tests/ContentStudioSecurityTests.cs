using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using UMBFY.Umbraco.ContentStudio.Api;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Web.Common.Authorization;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>Deny-by-default guards: every endpoint is a back-office endpoint with a Content Studio policy.</summary>
public sealed class ContentStudioSecurityTests
{
    private static readonly Type[] Controllers = typeof(ContentStudioStatusController).Assembly
        .GetTypes()
        .Where(t => !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t))
        .ToArray();

    private static readonly HashSet<Type> MappingControllers =
    [
        typeof(ContentStudioSemanticMappingsController),
        typeof(ContentStudioSemanticGuidanceController),
        typeof(ContentStudioAiMappingController),
    ];

    /// <summary>Reading these settings is part of a read-only controller, so this one only saves.</summary>
    private static readonly HashSet<Type> BlockSettingsControllers =
    [
        typeof(ContentStudioBlockSettingsController),
    ];

    private static readonly HashSet<Type> ConnectionControllers =
    [
        typeof(ContentStudioAiConnectionsController),
        typeof(ContentStudioAiOAuthController),
        typeof(ContentStudioAiConsentController),
        typeof(ContentStudioAiConnectionAuditController),
    ];

    private static readonly HashSet<Type> GenerationJobControllers =
    [
        typeof(ContentStudioGenerationJobsController),
        typeof(ContentStudioGenerationWorkspaceController),
        typeof(ContentStudioPagePlanningController),
        typeof(ContentStudioPageContentController),
        typeof(ContentStudioTranslationController),
        typeof(ContentStudioRequestsController),
    ];

    private static readonly HashSet<Type> ProposalControllers =
    [
        typeof(ContentStudioProposalsController),
    ];

    private static readonly HashSet<Type> ApplyControllers =
    [
        typeof(ContentStudioApplyController),
    ];

    private static readonly HashSet<Type> BusinessIntelligenceControllers =
    [
        typeof(ContentStudioBusinessProfilesController),
        typeof(ContentStudioKnowledgeExtractionController),
        typeof(ContentStudioBusinessDiscoveryController),
    ];

    private static readonly Type[] ReadOnlyControllers = Controllers
        .Where(c => !MappingControllers.Contains(c)
            && !BlockSettingsControllers.Contains(c)
            && c != typeof(ContentStudioAiModelsController)
            && !ConnectionControllers.Contains(c)
            && !GenerationJobControllers.Contains(c)
            && !ProposalControllers.Contains(c)
            && !ApplyControllers.Contains(c)
            && !BusinessIntelligenceControllers.Contains(c))
        .ToArray();

    private static readonly string[] SettingsPolicies =
    [
        ContentStudioAuthorizationPolicies.ManageMappings,
        ContentStudioAuthorizationPolicies.ManageProviders,
        ContentStudioAuthorizationPolicies.ManageConnections,
        ContentStudioAuthorizationPolicies.ManageCredentials,
        ContentStudioAuthorizationPolicies.ManageConsent,
        ContentStudioAuthorizationPolicies.TestConnections,
        ContentStudioAuthorizationPolicies.ViewConnectionAudit,
        ContentStudioAuthorizationPolicies.ManageBusinessProfiles,
        ContentStudioAuthorizationPolicies.ManageBrandGuidelines,
        ContentStudioAuthorizationPolicies.ManageKnowledgeSources,
        ContentStudioAuthorizationPolicies.RunBusinessDiscovery,
    ];

    private static readonly string[] GenerationPolicies =
    [
        ContentStudioAuthorizationPolicies.GenerateContent,
        ContentStudioAuthorizationPolicies.CreateGenerationJobs,
        ContentStudioAuthorizationPolicies.CancelGenerationJobs,
        ContentStudioAuthorizationPolicies.ViewGenerationJobs,
        ContentStudioAuthorizationPolicies.ViewProposals,
        ContentStudioAuthorizationPolicies.ReviewProposals,
        ContentStudioAuthorizationPolicies.ApplyProposals,
        ContentStudioAuthorizationPolicies.RevertProposals,
    ];

    [Fact]
    public void ReadPolicy_IsUmbracosContentSectionPolicy()
    {
        Assert.Equal(AuthorizationPolicies.SectionAccessContent, ContentStudioAuthorizationPolicies.Read);
    }

    [Fact]
    public void ManagePolicies_AreUmbracosSettingsSectionPolicy()
    {
        Assert.All(SettingsPolicies, p => Assert.Equal(AuthorizationPolicies.SectionAccessSettings, p));
    }

    [Fact]
    public void GenerationPolicies_AreUmbracosContentSectionPolicy()
    {
        Assert.All(GenerationPolicies, p => Assert.Equal(AuthorizationPolicies.SectionAccessContent, p));
        Assert.Equal(AuthorizationPolicies.SectionAccessContent, ContentStudioAuthorizationPolicies.ViewBusinessProfiles);
        Assert.Equal(AuthorizationPolicies.SectionAccessContent, ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions);
        Assert.Equal(
            [
                ContentStudioAuthorizationPolicies.Read,
                ContentStudioAuthorizationPolicies.ManageMappings,
                ContentStudioAuthorizationPolicies.ManageProviders,
                ContentStudioAuthorizationPolicies.ManageConnections,
                ContentStudioAuthorizationPolicies.ManageCredentials,
                ContentStudioAuthorizationPolicies.ManageConsent,
                ContentStudioAuthorizationPolicies.TestConnections,
                ContentStudioAuthorizationPolicies.ViewConnectionAudit,
                .. GenerationPolicies,
                ContentStudioAuthorizationPolicies.ViewBusinessProfiles,
                ContentStudioAuthorizationPolicies.ManageBusinessProfiles,
                ContentStudioAuthorizationPolicies.ManageBrandGuidelines,
                ContentStudioAuthorizationPolicies.ManageKnowledgeSources,
                ContentStudioAuthorizationPolicies.RunBusinessDiscovery,
                ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions,
            ],
            ContentStudioAuthorizationPolicies.All);
    }

    [Fact]
    public void BusinessProfilesController_UsesViewAtClassLevel_AndManageOnMutations()
    {
        Type controller = typeof(ContentStudioBusinessProfilesController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ViewBusinessProfiles], Policies(controller));

        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "Create")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "Update")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "Archive")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "AssignSite")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "UnassignSite")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "UpsertCulture")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "DeleteCulture")));

        Assert.Contains(ContentStudioAuthorizationPolicies.ManageBrandGuidelines, Policies(Action(controller, "UpdateBrand")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageKnowledgeSources, Policies(Action(controller, "ListKnowledgeSources")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageKnowledgeSources, Policies(Action(controller, "RegisterKnowledgeSource")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageKnowledgeSources, Policies(Action(controller, "UpdateKnowledgeSource")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageKnowledgeSources, Policies(Action(controller, "DeleteKnowledgeSource")));

        // Read endpoints stay on the class-level View policy only.
        Assert.DoesNotContain(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "List")));
        Assert.DoesNotContain(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "Get")));
        Assert.DoesNotContain(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "GetBySite")));
        Assert.DoesNotContain(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "ListCultures")));
        Assert.DoesNotContain(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "EffectiveBusiness")));
        Assert.DoesNotContain(ContentStudioAuthorizationPolicies.ManageBusinessProfiles, Policies(Action(controller, "EffectiveBrand")));
    }

    [Fact]
    public void KnowledgeExtractionController_RequiresManageKnowledgeSources()
    {
        Type controller = typeof(ContentStudioKnowledgeExtractionController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ManageKnowledgeSources], Policies(controller));
        // Class-level Settings policy covers discover/inventory/jobs (managers only, matching knowledge list).
        Assert.Contains(Action(controller, "Discover"), Actions(controller));
        Assert.Contains(Action(controller, "ListInventory"), Actions(controller));
        Assert.Contains(Action(controller, "StartJob"), Actions(controller));
        Assert.Contains(Action(controller, "CancelJob"), Actions(controller));
        Assert.Contains(Action(controller, "DeleteItems"), Actions(controller));
    }

    [Fact]
    public void EveryController_IsABackOfficeManagementApiController()
    {
        Assert.NotEmpty(Controllers);
        Assert.All(Controllers, c => Assert.True(
            typeof(ManagementApiControllerBase).IsAssignableFrom(c),
            $"{c.Name} is not a ManagementApiControllerBase, so it would not require back-office authentication."));
    }

    [Fact]
    public void EveryController_DeclaresAContentStudioPolicy()
    {
        foreach (Type controller in Controllers)
        {
            string[] policies = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: false)
                .Select(a => a.Policy)
                .OfType<string>()
                .ToArray();

            if (policies.Any(ContentStudioAuthorizationPolicies.All.Contains))
                continue;

            foreach (MethodInfo action in Actions(controller))
            {
                string[] actionPolicies = action.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
                    .Select(a => a.Policy)
                    .OfType<string>()
                    .ToArray();
                Assert.True(
                    actionPolicies.Any(ContentStudioAuthorizationPolicies.All.Contains),
                    $"{controller.Name}.{action.Name} declares no Content Studio policy.");
            }
        }
    }

    [Fact]
    public void MappingControllers_RequireManageMappings()
    {
        foreach (Type controller in MappingControllers)
        {
            string[] policies = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: false)
                .Select(a => a.Policy)
                .OfType<string>()
                .ToArray();
            Assert.Contains(ContentStudioAuthorizationPolicies.ManageMappings, policies);
        }
    }

    [Fact]
    public void BlockSettingsController_OnlySaves_AndRequiresManageMappings()
    {
        Type controller = Assert.Single(BlockSettingsControllers);
        Assert.Equal([ContentStudioAuthorizationPolicies.ManageMappings], Policies(controller));
        Assert.Equal(["PUT"], Verbs(Assert.Single(Actions(controller))));
    }

    [Fact]
    public void AiModelsController_LetsEditorsChoose_AndOnlyAdministratorsChange()
    {
        Type controller = typeof(ContentStudioAiModelsController);
        Assert.Equal([ContentStudioAuthorizationPolicies.GenerateContent], Policies(controller));
        foreach (MethodInfo action in Actions(controller).Where(a => a.Name != "Get"))
            Assert.Contains(ContentStudioAuthorizationPolicies.ManageConnections, Policies(action));
    }

    [Fact]
    public void AiMappingController_StartsAJob_OnlyForSomebodyWhoMayDoThatToo() =>
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(typeof(ContentStudioAiMappingController), "Start")));

    [Fact]
    public void NoControllerOrAction_AllowsAnonymousAccess()
    {
        foreach (Type controller in Controllers)
        {
            Assert.Empty(controller.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true));
            foreach (MethodInfo action in Actions(controller))
            {
                Assert.Empty(action.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true));
            }
        }
    }

    [Fact]
    public void ReadOnlyControllers_AreGetOnly_WithReadPolicy()
    {
        Assert.Contains(typeof(ContentStudioAiProvidersController), ReadOnlyControllers);
        foreach (Type controller in ReadOnlyControllers)
        {
            Assert.Contains(ContentStudioAuthorizationPolicies.Read, Policies(controller));
            foreach (MethodInfo action in Actions(controller))
                Assert.Equal(["GET"], Verbs(action));
        }
    }

    [Fact]
    public void ConnectionsController_RequiresManageConnections_WithStricterCredentialAndTestActions()
    {
        Type controller = typeof(ContentStudioAiConnectionsController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ManageConnections], Policies(controller));

        Assert.Contains(ContentStudioAuthorizationPolicies.ManageCredentials, Policies(Action(controller, "ReplaceCredential")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ManageCredentials, Policies(Action(controller, "DeleteCredential")));
        Assert.Contains(ContentStudioAuthorizationPolicies.TestConnections, Policies(Action(controller, "Test")));
        Assert.Contains(ContentStudioAuthorizationPolicies.TestConnections, Policies(Action(controller, "DiscoverModels")));

        string[] credentialVerbs = ["PUT", "DELETE"];
        foreach (MethodInfo action in Actions(controller))
        {
            bool credentialRoute = action.GetCustomAttributes<HttpMethodAttribute>(inherit: true)
                .Any(a => a.Template?.EndsWith("/credential", StringComparison.Ordinal) == true);
            if (credentialRoute)
            {
                Assert.Contains(ContentStudioAuthorizationPolicies.ManageCredentials, Policies(action));
                Assert.Subset(credentialVerbs.ToHashSet(), Verbs(action).ToHashSet());
            }
        }
    }

    [Fact]
    public void PageContentController_SeparatesWriting_Reading_AndCreatingThePage()
    {
        Type controller = typeof(ContentStudioPageContentController);
        Assert.Contains(ContentStudioAuthorizationPolicies.ViewGenerationJobs, Policies(controller));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Estimate")));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Start")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ViewProposals, Policies(Action(controller, "Get")));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Rewrite")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ApplyProposals, Policies(Action(controller, "CreateDraft")));
    }

    [Fact]
    public void RequestsController_SeparatesAsking_AndLooking()
    {
        Type controller = typeof(ContentStudioRequestsController);
        Assert.Contains(ContentStudioAuthorizationPolicies.ViewGenerationJobs, Policies(controller));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Preview")));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Start")));
    }

    [Fact]
    public void TranslationController_SeparatesTranslating_Reading_AndSaving()
    {
        Type controller = typeof(ContentStudioTranslationController);
        Assert.Contains(ContentStudioAuthorizationPolicies.ViewGenerationJobs, Policies(controller));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Preview")));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Start")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ViewProposals, Policies(Action(controller, "Get")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ApplyProposals, Policies(Action(controller, "Apply")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ReviewProposals, Policies(Action(controller, "Reject")));
    }

    [Fact]
    public void ConsentController_RequiresManageConsent()
    {
        Assert.Equal([ContentStudioAuthorizationPolicies.ManageConsent], Policies(typeof(ContentStudioAiConsentController)));
    }

    [Fact]
    public void ConnectionAuditController_IsGetOnly_WithViewConnectionAudit()
    {
        Type controller = typeof(ContentStudioAiConnectionAuditController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ViewConnectionAudit], Policies(controller));
        foreach (MethodInfo action in Actions(controller))
            Assert.Equal(["GET"], Verbs(action));
    }

    [Fact]
    public void GenerationJobsController_RequiresViewJobs_WithCreateCancelAndGenerateActions()
    {
        Type controller = typeof(ContentStudioGenerationJobsController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ViewGenerationJobs], Policies(controller));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Submit")));
        Assert.Contains(ContentStudioAuthorizationPolicies.GenerateContent, Policies(Action(controller, "Estimate")));
        Assert.Contains(ContentStudioAuthorizationPolicies.CancelGenerationJobs, Policies(Action(controller, "Cancel")));
    }

    [Fact]
    public void ProposalsController_RequiresViewProposals_WithReviewDecisionActions()
    {
        Type controller = typeof(ContentStudioProposalsController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ViewProposals], Policies(controller));

        Assert.Equal(["GET"], Verbs(Action(controller, "List")));
        Assert.Equal(["GET"], Verbs(Action(controller, "Get")));

        foreach (string name in new[] { "AcceptItem", "RejectItem", "ClearItem", "AcceptAll", "RejectProposal", "RefreshStale" })
        {
            MethodInfo action = Action(controller, name);
            Assert.Contains(ContentStudioAuthorizationPolicies.ReviewProposals, Policies(action));
            Assert.Contains("POST", Verbs(action));
            Assert.DoesNotContain("GET", Verbs(action));
        }
    }

    [Fact]
    public void GenerationWorkspaceController_RequiresViewJobs_WithGenerateOnPlan()
    {
        Type controller = typeof(ContentStudioGenerationWorkspaceController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ViewGenerationJobs], Policies(controller));
        Assert.Equal(["GET"], Verbs(Action(controller, "Readiness")));
        Assert.Contains(ContentStudioAuthorizationPolicies.GenerateContent, Policies(Action(controller, "PlanGet")));
        Assert.Contains(ContentStudioAuthorizationPolicies.GenerateContent, Policies(Action(controller, "PlanPost")));
        Assert.Contains("POST", Verbs(Action(controller, "PlanPost")));
    }

    [Fact]
    public void PagePlanningController_RequiresViewJobs_WithCreateReviewActions()
    {
        Type controller = typeof(ContentStudioPagePlanningController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ViewGenerationJobs], Policies(controller));
        Assert.Contains(ContentStudioAuthorizationPolicies.CreateGenerationJobs, Policies(Action(controller, "Start")));
        Assert.Contains(ContentStudioAuthorizationPolicies.CancelGenerationJobs, Policies(Action(controller, "CancelJob")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ViewProposals, Policies(Action(controller, "GetPlan")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ReviewProposals, Policies(Action(controller, "ValidateEdit")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ReviewProposals, Policies(Action(controller, "Approve")));
    }

    [Fact]
    public void ApplyController_RequiresViewProposals_WithApplyAndRevertPolicies()
    {
        Type controller = typeof(ContentStudioApplyController);
        Assert.Equal([ContentStudioAuthorizationPolicies.ViewProposals], Policies(controller));

        Assert.Equal(["GET"], Verbs(Action(controller, "History")));
        Assert.Equal(["GET"], Verbs(Action(controller, "Get")));
        Assert.Equal(["GET"], Verbs(Action(controller, "RevertAvailability")));

        Assert.Contains(ContentStudioAuthorizationPolicies.ApplyProposals, Policies(Action(controller, "ApplyPreflight")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ApplyProposals, Policies(Action(controller, "Apply")));
        Assert.Contains("POST", Verbs(Action(controller, "Apply")));
        Assert.Contains(ContentStudioAuthorizationPolicies.ApplyProposals, Policies(Action(controller, "ReconcileBookkeeping")));
        Assert.Contains("POST", Verbs(Action(controller, "ReconcileBookkeeping")));

        Assert.Contains(ContentStudioAuthorizationPolicies.RevertProposals, Policies(Action(controller, "RevertPreflight")));
        Assert.Contains(ContentStudioAuthorizationPolicies.RevertProposals, Policies(Action(controller, "Revert")));
        Assert.Contains("POST", Verbs(Action(controller, "Revert")));
    }

    [Fact]
    public void ConnectionEndpoints_NeverAcceptOrReturnCredentialMaterialInResponses()
    {
        foreach (Type controller in ConnectionControllers)
        {
            foreach (MethodInfo action in Actions(controller))
            {
                foreach (ProducesResponseTypeAttribute produces in action.GetCustomAttributes<ProducesResponseTypeAttribute>())
                {
                    if (produces.Type is null || produces.Type == typeof(void))
                        continue;
                    Assert.DoesNotContain(
                        SecretLeakageTests.PublicPropertyNames(produces.Type),
                        name => SecretLeakageTests.LooksSecret(name));
                }
            }
        }
    }

    [Fact]
    public void MappingControllers_AllowMutatingVerbs_OnlyWithManageMappings()
    {
        foreach (Type controller in MappingControllers)
        {
            Assert.Contains(
                ContentStudioAuthorizationPolicies.ManageMappings,
                controller.GetCustomAttributes<AuthorizeAttribute>(inherit: false)
                    .Select(a => a.Policy)
                    .OfType<string>());

            string[] verbs = Actions(controller)
                .SelectMany(a => a.GetCustomAttributes<HttpMethodAttribute>(inherit: true))
                .SelectMany(a => a.HttpMethods)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => v)
                .ToArray();

            Assert.Contains("GET", verbs);
            Assert.True(
                verbs.Any(v => v is "POST" or "PUT" or "DELETE"),
                $"{controller.Name} should expose mutating verbs for mapping management.");
        }
    }

    private static string[] Policies(MemberInfo member) => member.GetCustomAttributes<AuthorizeAttribute>(inherit: false)
        .Select(a => a.Policy)
        .OfType<string>()
        .ToArray();

    private static string[] Verbs(MethodInfo action) => action.GetCustomAttributes<HttpMethodAttribute>(inherit: true)
        .SelectMany(a => a.HttpMethods)
        .ToArray();

    private static MethodInfo Action(Type controller, string name) =>
        Actions(controller).Single(m => m.Name == name);

    private static IEnumerable<MethodInfo> Actions(Type controller) => controller
        .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
        .Where(m => !m.IsSpecialName);
}
