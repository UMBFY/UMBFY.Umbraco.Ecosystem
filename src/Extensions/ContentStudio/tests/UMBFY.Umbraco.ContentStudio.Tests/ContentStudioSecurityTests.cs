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
    ];

    [Fact]
    public void ReadPolicy_IsUmbracosContentSectionPolicy()
    {
        Assert.Equal(AuthorizationPolicies.SectionAccessContent, ContentStudioAuthorizationPolicies.Read);
    }

    [Fact]
    public void ManageMappingsPolicy_IsUmbracosSettingsSectionPolicy()
    {
        Assert.Equal(AuthorizationPolicies.SectionAccessSettings, ContentStudioAuthorizationPolicies.ManageMappings);
        Assert.Equal(
            [ContentStudioAuthorizationPolicies.Read, ContentStudioAuthorizationPolicies.ManageMappings],
            ContentStudioAuthorizationPolicies.All);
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

            Assert.True(
                policies.Any(ContentStudioAuthorizationPolicies.All.Contains),
                $"{controller.Name} declares no Content Studio policy.");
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
    public void InventoryAndHealthEndpoints_AreGetOnly_WithReadPolicy()
    {
        Type[] readOnlyControllers = Controllers
            .Where(c => !MappingControllers.Contains(c))
            .ToArray();

        foreach (Type controller in readOnlyControllers)
        {
            string[] policies = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: false)
                .Select(a => a.Policy)
                .OfType<string>()
                .ToArray();
            Assert.Contains(ContentStudioAuthorizationPolicies.Read, policies);

            foreach (MethodInfo action in Actions(controller))
            {
                string[] verbs = action.GetCustomAttributes<HttpMethodAttribute>(inherit: true)
                    .SelectMany(a => a.HttpMethods)
                    .ToArray();
                Assert.Equal(["GET"], verbs);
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

    private static IEnumerable<MethodInfo> Actions(Type controller) => controller
        .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
        .Where(m => !m.IsSpecialName);
}
