using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using UMBFY.Umbraco.Inqivo.PublicForms;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Web.Common.Filters;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

/// <summary>Guard the full controller inventory against accidentally exposing an unprotected endpoint.</summary>
public sealed class InqivoEndpointSecurityTests
{
    [Fact]
    public void EveryManagementControllerRequiresBackOfficeAuthenticationAndNoStore()
    {
        Type[] controllers = typeof(InqivoModule).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type)
                && type != typeof(InqivoPublicController)).ToArray();
        Assert.NotEmpty(controllers);

        foreach (Type controller in controllers)
        {
            Assert.True(typeof(ManagementApiControllerBase).IsAssignableFrom(controller), controller.FullName);
            Assert.Contains(controller.GetCustomAttributes<AuthorizeAttribute>(inherit: false),
                attribute => attribute.Policy == AuthorizationPolicies.BackOfficeAccess);
            Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));
            ResponseCacheAttribute cache = Assert.IsType<ResponseCacheAttribute>(controller.GetCustomAttribute<ResponseCacheAttribute>(inherit: false));
            Assert.True(cache.NoStore);
            Assert.Equal(ResponseCacheLocation.None, cache.Location);

            MethodInfo[] actions = Actions(controller);
            Assert.NotEmpty(actions);
            foreach (MethodInfo action in actions)
            {
                Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));
                if (action.GetCustomAttribute<ResponseCacheAttribute>(inherit: false) is { } overrideCache)
                {
                    Assert.True(overrideCache.NoStore);
                    Assert.Equal(ResponseCacheLocation.None, overrideCache.Location);
                }
                Assert.NotEmpty(action.GetCustomAttributes<HttpMethodAttribute>(inherit: true));
            }
        }
    }

    [Fact]
    public void TheOnlyPublicActionIsAnAntiforgeryProtectedNativeFormPost()
    {
        Type controller = typeof(InqivoPublicController);
        Assert.NotNull(controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: false));

        MethodInfo action = Assert.Single(Actions(controller));
        Assert.Equal(nameof(InqivoPublicController.Submit), action.Name);
        HttpMethodAttribute verb = Assert.Single(action.GetCustomAttributes<HttpMethodAttribute>(inherit: false));
        Assert.Equal(new[] { "POST" }, verb.HttpMethods);
        Assert.NotNull(action.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>(inherit: false));
        Assert.NotNull(action.GetCustomAttribute<ValidateUmbracoFormRouteStringAttribute>(inherit: false));
        Assert.NotNull(action.GetCustomAttribute<RequestSizeLimitAttribute>(inherit: false));
    }

    private static MethodInfo[] Actions(Type controller) => controller
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(method => !method.IsSpecialName && method.GetCustomAttribute<NonActionAttribute>(inherit: true) is null)
        .ToArray();
}
